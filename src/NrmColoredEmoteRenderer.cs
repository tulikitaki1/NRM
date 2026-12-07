using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Celeste.Mod;
using Celeste.Mod.CelesteNet;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Components;
using Celeste.Mod.CelesteNet.Client.Entities;
using Celeste.Mod.CelesteNet.DataTypes;
using Microsoft.Xna.Framework;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Colorea los GhostEmote de texto en pantalla (tanto locales como recibidos desde otros usuarios con NRM).
    /// </summary>
    public static class NrmColoredEmoteRenderer
    {
        private const string LogTag = "NRM";
        private const double ColorEntryTtlSeconds = 6.0;
        private const float MaxLazyMatchAgeSeconds = 0.6f;

        private sealed class EmoteColorBox
        {
            public readonly Color Color;

            public EmoteColorBox(Color color)
            {
                Color = color;
            }
        }

        private readonly struct RecentEmoteColorEntry
        {
            public readonly Color Color;
            public readonly DateTime ExpiresUtc;

            public RecentEmoteColorEntry(Color color, DateTime expiresUtc)
            {
                Color = color;
                ExpiresUtc = expiresUtc;
            }
        }

        private delegate void OrigEmoteHandle(CelesteNetEmoteComponent self, CelesteNetConnection con, DataEmote emoteData);
        private delegate void OrigGhostEmoteRender(GhostEmote self);
        private delegate void OrigFontDrawOutline(
            string text,
            Vector2 position,
            Vector2 justify,
            Vector2 scale,
            Color color,
            float edgeDepth,
            Color edgeColor);
        private delegate void OrigFontDraw(
            string text,
            Vector2 position,
            Vector2 justify,
            Vector2 scale,
            Color color,
            float edgeDepth,
            Color edgeColor,
            float stroke,
            Color strokeColor);

        private static readonly MethodInfo MiEmoteHandle =
            typeof(CelesteNetEmoteComponent).GetMethod(
                nameof(CelesteNetEmoteComponent.Handle),
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { typeof(CelesteNetConnection), typeof(DataEmote) },
                null);

        private static readonly MethodInfo MiGhostEmoteRender =
            typeof(GhostEmote).GetMethod(
                nameof(GhostEmote.Render),
                BindingFlags.Instance | BindingFlags.Public);

        private static readonly MethodInfo MiFontDrawOutline =
            typeof(CelesteNetClientFont).GetMethod(
                nameof(CelesteNetClientFont.DrawOutline),
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(string),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Color),
                    typeof(float),
                    typeof(Color)
                },
                null);

        private static readonly MethodInfo MiFontDraw =
            typeof(CelesteNetClientFont).GetMethod(
                nameof(CelesteNetClientFont.Draw),
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(string),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Vector2),
                    typeof(Color),
                    typeof(float),
                    typeof(Color),
                    typeof(float),
                    typeof(Color)
                },
                null);

        private static readonly ConcurrentDictionary<string, RecentEmoteColorEntry> RecentColors =
            new ConcurrentDictionary<string, RecentEmoteColorEntry>(StringComparer.Ordinal);

        private static readonly ConditionalWeakTable<GhostEmote, EmoteColorBox> EmoteColors =
            new ConditionalWeakTable<GhostEmote, EmoteColorBox>();

        [ThreadStatic]
        private static Color? _activeRenderColorOverride;

        private static Hook _emoteHandleHook;
        private static ILHook _ghostEmoteRenderIlHook;
        private static Hook _ghostEmoteRenderHook;
        private static Hook _fontDrawOutlineHook;
        private static Hook _fontDrawHook;
        private static bool _hooksInstalled;

        internal static uint TestLocalPlayerIdOverride { get; set; }

        public static bool IsIlPatchApplied { get; private set; }
        public static bool IsHookActive =>
            IsIlPatchApplied || (_ghostEmoteRenderHook != null && _fontDrawOutlineHook != null);

        public static void Load()
        {
            if (_hooksInstalled)
            {
                return;
            }

            if (MiEmoteHandle != null && _emoteHandleHook == null)
            {
                _emoteHandleHook = new Hook(MiEmoteHandle, HookEmoteHandle);
            }

            IsIlPatchApplied = false;
            if (MiGhostEmoteRender != null && _ghostEmoteRenderIlHook == null)
            {
                _ghostEmoteRenderIlHook = new ILHook(MiGhostEmoteRender, ILGhostEmoteRender);
            }

            // Respaldo por si una futura versión de CelesteNet cambia el IL de GhostEmote.Render.
            if (!IsIlPatchApplied)
            {
                Celeste.Mod.Logger.Log(Celeste.Mod.LogLevel.Warn, LogTag, "ILHook sobre GhostEmote.Render no encontró el patrón esperado; usando hooks de respaldo.");
                if (MiGhostEmoteRender != null && _ghostEmoteRenderHook == null)
                {
                    _ghostEmoteRenderHook = new Hook(MiGhostEmoteRender, HookGhostEmoteRender);
                }

                if (MiFontDrawOutline != null && _fontDrawOutlineHook == null)
                {
                    _fontDrawOutlineHook = new Hook(MiFontDrawOutline, HookFontDrawOutline);
                }

                if (MiFontDraw != null && _fontDrawHook == null)
                {
                    _fontDrawHook = new Hook(MiFontDraw, HookFontDraw);
                }
            }

            _hooksInstalled = true;
        }

        public static void Unload()
        {
            if (!_hooksInstalled)
            {
                return;
            }

            _emoteHandleHook?.Dispose();
            _emoteHandleHook = null;

            _ghostEmoteRenderIlHook?.Dispose();
            _ghostEmoteRenderIlHook = null;
            IsIlPatchApplied = false;

            _ghostEmoteRenderHook?.Dispose();
            _ghostEmoteRenderHook = null;

            _fontDrawOutlineHook?.Dispose();
            _fontDrawOutlineHook = null;

            _fontDrawHook?.Dispose();
            _fontDrawHook = null;

            RecentColors.Clear();
            _activeRenderColorOverride = null;
            _hooksInstalled = false;
        }

        public static void RecordRecentColor(uint playerId, string plainText, Color color)
        {
            string trimmed = NrmEmoteConfig.StripTextColorPrefix(plainText);
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            PruneExpiredEntries(now);

            string key = BuildKey(playerId, trimmed);
            RecentColors[key] = new RecentEmoteColorEntry(color, now.AddSeconds(ColorEntryTtlSeconds));

            // Si el DataNrmEmoteColor llega justo después de DataEmote, aplica el color al GhostEmote activo.
            if (Engine.Instance != null)
            {
                _ = Celeste.Mod.MainThreadHelper.Schedule(() => TagMatchingActiveGhostEmotes(playerId, trimmed, color));
            }
        }

        public static bool TryLookupRecentColor(uint playerId, string plainText, out Color color)
        {
            color = Color.White;
            string trimmed = NrmEmoteConfig.StripTextColorPrefix(plainText);
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return false;
            }

            if (!RecentColors.TryGetValue(BuildKey(playerId, trimmed), out RecentEmoteColorEntry entry))
            {
                return false;
            }

            if (DateTime.UtcNow > entry.ExpiresUtc)
            {
                return false;
            }

            color = entry.Color;
            return true;
        }

        public static bool ClearRecentColor(uint playerId, string plainText)
        {
            string trimmed = NrmEmoteConfig.StripTextColorPrefix(plainText);
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return false;
            }

            return RecentColors.TryRemove(BuildKey(playerId, trimmed), out _);
        }

        public static void TagGhostEmote(GhostEmote emote, Color color)
        {
            if (emote == null)
            {
                return;
            }

            EmoteColors.Remove(emote);
            EmoteColors.Add(emote, new EmoteColorBox(color));
        }

        public static Color ResolveRenderColor(Color defaultColor, GhostEmote self)
        {
            if (self == null || GhostEmote.IsIcon(self.Value))
            {
                return defaultColor;
            }

            if (EmoteColors.TryGetValue(self, out EmoteColorBox box))
            {
                return box.Color;
            }

            if (self.Time <= MaxLazyMatchAgeSeconds &&
                TryResolveTrackingPlayerId(self.Tracking, out uint ownerId) &&
                TryLookupRecentColor(ownerId, self.Value, out Color resolved))
            {
                EmoteColors.Add(self, new EmoteColorBox(resolved));
                return resolved;
            }

            if (self.Time > MaxLazyMatchAgeSeconds)
            {
                // Fija blanco definitivo para emotes antiguos sin color y evita teñirlos retroactivamente.
                EmoteColors.Add(self, new EmoteColorBox(defaultColor));
            }

            return defaultColor;
        }

        private static string BuildKey(uint playerId, string plainText)
        {
            return $"{playerId}:{plainText}";
        }

        private static void PruneExpiredEntries(DateTime now)
        {
            if (RecentColors.Count < 32)
            {
                return;
            }

            foreach (KeyValuePair<string, RecentEmoteColorEntry> kv in RecentColors)
            {
                if (now > kv.Value.ExpiresUtc)
                {
                    RecentColors.TryRemove(kv.Key, out _);
                }
            }
        }

        private static void ILGhostEmoteRender(ILContext il)
        {
            ILCursor cursor = new ILCursor(il);
            if (cursor.TryGotoNext(
                    MoveType.Before,
                    i => i.MatchCall(typeof(CelesteNetClientFont), nameof(CelesteNetClientFont.DrawOutline))) &&
                cursor.TryGotoPrev(
                    MoveType.After,
                    i => i.MatchCall(typeof(Color), "get_White")))
            {
                cursor.Emit(OpCodes.Ldarg_0);
                cursor.EmitDelegate<Func<Color, GhostEmote, Color>>(ResolveRenderColor);
                IsIlPatchApplied = true;
            }
        }

        private static void HookEmoteHandle(
            OrigEmoteHandle orig,
            CelesteNetEmoteComponent self,
            CelesteNetConnection con,
            DataEmote emoteData)
        {
            orig(self, con, emoteData);

            if (emoteData?.Player == null || string.IsNullOrWhiteSpace(emoteData.Text))
            {
                return;
            }

            if (TryLookupRecentColor(emoteData.Player.ID, emoteData.Text, out Color color))
            {
                if (Engine.Instance != null)
                {
                    string textCopy = emoteData.Text.Trim();
                    uint pidCopy = emoteData.Player.ID;
                    _ = Celeste.Mod.MainThreadHelper.Schedule(() => TagMatchingActiveGhostEmotes(pidCopy, textCopy, color));
                }
            }
        }

        private static void TagMatchingActiveGhostEmotes(uint playerId, string plainText, Color color)
        {
            Scene scene = Engine.Scene;
            if (scene?.Entities == null)
            {
                return;
            }

            CelesteNetClientContext ctx = CelesteNetClientModule.Instance?.Context ?? CelesteNetClientModule.Instance?.AnyContext;
            uint localId = TestLocalPlayerIdOverride != 0u
                ? TestLocalPlayerIdOverride
                : (ctx?.Client?.PlayerInfo?.ID ?? 0u);
            Entity expectedTracking = null;

            if (localId != 0u && playerId == localId)
            {
                expectedTracking = scene.Tracker?.GetEntity<Celeste.Player>();
            }
            else if (ctx?.Main?.Ghosts != null && ctx.Main.Ghosts.TryGetValue(playerId, out Ghost ghost))
            {
                expectedTracking = ghost;
            }

            foreach (Entity entity in scene.Entities)
            {
                if (entity is not GhostEmote ge)
                {
                    continue;
                }

                if (EmoteColors.TryGetValue(ge, out _))
                {
                    continue;
                }

                if (!string.Equals(ge.Value?.Trim(), plainText, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ge.Time > 1.5f)
                {
                    continue;
                }

                if (expectedTracking == null || ReferenceEquals(ge.Tracking, expectedTracking))
                {
                    TagGhostEmote(ge, color);
                }
            }
        }

        private static void HookGhostEmoteRender(OrigGhostEmoteRender orig, GhostEmote self)
        {
            Color resolved = ResolveRenderColor(Color.White, self);
            if (resolved == Color.White)
            {
                orig(self);
                return;
            }

            Color? prev = _activeRenderColorOverride;
            _activeRenderColorOverride = resolved;
            try
            {
                orig(self);
            }
            finally
            {
                _activeRenderColorOverride = prev;
            }
        }

        private static bool TryResolveTrackingPlayerId(Entity tracking, out uint playerId)
        {
            playerId = 0u;
            if (tracking == null)
            {
                return false;
            }

            CelesteNetClientContext ctx = CelesteNetClientModule.Instance?.Context ?? CelesteNetClientModule.Instance?.AnyContext;

            if (tracking is Celeste.Player)
            {
                playerId = TestLocalPlayerIdOverride != 0u
                    ? TestLocalPlayerIdOverride
                    : (ctx?.Client?.PlayerInfo?.ID ?? 0u);
                return playerId != 0u;
            }

            if (tracking is Ghost ghost)
            {
                if (ghost.PlayerInfo != null && ghost.PlayerInfo.ID != 0u)
                {
                    playerId = ghost.PlayerInfo.ID;
                    return true;
                }

                if (ctx?.Main?.Ghosts != null)
                {
                    foreach (KeyValuePair<uint, Ghost> kv in ctx.Main.Ghosts)
                    {
                        if (ReferenceEquals(kv.Value, ghost))
                        {
                            playerId = kv.Key;
                            return playerId != 0u;
                        }
                    }
                }
            }

            return false;
        }

        private static void HookFontDrawOutline(
            OrigFontDrawOutline orig,
            string text,
            Vector2 position,
            Vector2 justify,
            Vector2 scale,
            Color color,
            float edgeDepth,
            Color edgeColor)
        {
            if (_activeRenderColorOverride.HasValue)
            {
                float alphaFactor = color.A / 255f;
                color = _activeRenderColorOverride.Value * alphaFactor;
            }

            orig(text, position, justify, scale, color, edgeDepth, edgeColor);
        }

        private static void HookFontDraw(
            OrigFontDraw orig,
            string text,
            Vector2 position,
            Vector2 justify,
            Vector2 scale,
            Color color,
            float edgeDepth,
            Color edgeColor,
            float stroke,
            Color strokeColor)
        {
            if (_activeRenderColorOverride.HasValue)
            {
                float alphaFactor = color.A / 255f;
                color = _activeRenderColorOverride.Value * alphaFactor;
            }

            orig(text, position, justify, scale, color, edgeDepth, edgeColor, stroke, strokeColor);
        }
    }
}
