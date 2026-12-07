using System;
using System.Collections.Generic;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Entities;
using Microsoft.Xna.Framework;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Entidad visual de la rueda de emotes adaptada de GhostEmoteWheel de CelesteNet para control con teclado.
    /// </summary>
    public sealed class NrmEmoteWheel : Entity
    {
        private sealed class NrmFreezeOverlay : Overlay
        {
            private readonly List<GhostEmote> _emoteBuffer = new List<GhostEmote>();

            public override void Update()
            {
                Level level = Engine.Scene as Level;
                if (level?.Entities == null)
                {
                    return;
                }

                _emoteBuffer.Clear();
                foreach (Entity entity in level.Entities)
                {
                    if (entity is GhostEmote emote && emote.Scene == level)
                    {
                        _emoteBuffer.Add(emote);
                    }
                }

                for (int i = 0; i < _emoteBuffer.Count; i++)
                {
                    GhostEmote emote = _emoteBuffer[i];
                    if (emote.Scene != level)
                    {
                        continue;
                    }

                    try
                    {
                        emote.Update();
                    }
                    catch
                    {
                        // Ignora errores transitorios al animar emotes durante pausa congelada.
                    }
                }

                _emoteBuffer.Clear();
            }

            public override void Render()
            {
            }
        }

        internal static NrmEmoteWheel ActiveInstance { get; set; }

        public Entity Tracking;
        public float Alpha = 1f;
        private float time;

        public bool Shown;
        public bool FreezeMode;
        private bool popupShown;
        private float popupTime = 100f;

        private bool timeRateSet;
        private bool _isFreezingScene;
        private bool _sceneWasPaused;
        private Level _frozenLevel;
        private readonly NrmFreezeOverlay _freezeOverlay = new NrmFreezeOverlay();
        public readonly HashSet<string> TimeRateSkip = new HashSet<string>();
        public float TimeSkipForcedDelay = -1f;
        public bool ForceSetTimeRate;

        public bool IsFreezingScene => _isFreezingScene;
        public bool IsOwnOverlay(Overlay overlay) => overlay != null && ReferenceEquals(overlay, _freezeOverlay);

        public float Angle;
        public int Selected = -1;
        private int prevSelected = -1;
        private float selectedTime;

        public int PageIndex;
        public int TotalPages = 1;
        public IReadOnlyList<string> Emotes = Array.Empty<string>();

        public readonly MTexture BG;
        public readonly MTexture Line;
        public readonly MTexture Indicator;

        public Color TextSelectColorA = Calc.HexToColor("84FF54");
        public Color TextSelectColorB = Calc.HexToColor("FCFF59");

        public NrmEmoteWheel(Entity tracking)
            : base(Vector2.Zero)
        {
            Tracking = tracking;
            Tag = TagsExt.SubHUD | Tags.PauseUpdate;
            Depth = -1;

            BG = GFX.Gui.Has("celestenet/iconwheel/bg") ? GFX.Gui["celestenet/iconwheel/bg"] : null;
            Line = GFX.Gui.Has("celestenet/iconwheel/line") ? GFX.Gui["celestenet/iconwheel/line"] : null;
            Indicator = GFX.Gui.Has("celestenet/iconwheel/indicator") ? GFX.Gui["celestenet/iconwheel/indicator"] : null;
        }

        public override void Update()
        {
            bool enabled = NrmModule.Instance != null && (NrmModule.Settings?.Enabled ?? true);
            if (!ReferenceEquals(this, ActiveInstance) || !enabled)
            {
                ForceHideAndRemove();
                return;
            }

            if (TimeRateSkip.Contains("EmptySpaceHeart") && TimeSkipForcedDelay <= 0f)
            {
                Level level = Engine.Scene as Level;
                if (level != null && !level.InCutscene)
                {
                    TimeRateSkip.Remove("EmptySpaceHeart");
                }
            }

            if (TimeSkipForcedDelay >= 0f)
            {
                TimeSkipForcedDelay -= Engine.RawDeltaTime;
            }

            SyncFreezeAndTimeRate(Engine.Scene as Level);

            base.Update();

            if (Tracking == null || Tracking.Scene != Scene)
            {
                ForceHideAndRemove();
            }
        }

        public void ForceHideImmediately()
        {
            Shown = false;
            popupShown = false;
            popupTime = 100f;
            Selected = -1;
            prevSelected = -1;
            RestoreTimeRate();
        }

        public void ForceHideAndRemove()
        {
            ForceHideImmediately();
            if (ReferenceEquals(ActiveInstance, this))
            {
                ActiveInstance = null;
            }
            RemoveSelf();
        }

        public void SyncFreezeAndTimeRate(Level level)
        {
            if (!Shown)
            {
                RestoreTimeRate();
                return;
            }

            if (FreezeMode)
            {
                RestoreSlowMotionOnly();
                if (!_isFreezingScene && level != null && level.Overlay == null)
                {
                    _sceneWasPaused = level.Paused;
                    level.Paused = true;
                    level.Overlay = _freezeOverlay;
                    _frozenLevel = level;
                    _isFreezingScene = true;
                }
                return;
            }

            RestoreFreeze();

#pragma warning disable CS0618 // Mismo comportamiento de ralentización que GhostEmoteWheel de CelesteNet
            if (Engine.TimeRate > 0.05f && (TimeRateSkip.Count == 0 || ForceSetTimeRate))
            {
                if (!timeRateSet)
                {
                    Engine.TimeRate = 0.25f;
                    timeRateSet = true;
                }
            }
#pragma warning restore CS0618
        }

        public override void Removed(Scene scene)
        {
            ForceHideImmediately();
            if (ReferenceEquals(ActiveInstance, this))
            {
                ActiveInstance = null;
            }
            base.Removed(scene);
        }

        public override void SceneEnd(Scene scene)
        {
            ForceHideImmediately();
            if (ReferenceEquals(ActiveInstance, this))
            {
                ActiveInstance = null;
            }
            base.SceneEnd(scene);
        }

        public void RestoreTimeRate()
        {
            RestoreFreeze();
            RestoreSlowMotionOnly();
        }

        private void RestoreSlowMotionOnly()
        {
            if (timeRateSet)
            {
#pragma warning disable CS0618
                Engine.TimeRate = 1f;
#pragma warning restore CS0618
                timeRateSet = false;
            }
        }

        private void RestoreFreeze()
        {
            if (!_isFreezingScene)
            {
                return;
            }

            Level target = _frozenLevel ?? (Engine.Scene as Level);
            if (target != null)
            {
                target.Paused = _sceneWasPaused;
                if (ReferenceEquals(target.Overlay, _freezeOverlay))
                {
                    target.Overlay = null;
                }
            }

            _frozenLevel = null;
            _isFreezingScene = false;
        }

        public override void Render()
        {
            bool enabled = NrmModule.Instance != null && (NrmModule.Settings?.Enabled ?? true);
            if (!ReferenceEquals(this, ActiveInstance) || !enabled)
            {
                ForceHideAndRemove();
                return;
            }

            base.Render();

            IReadOnlyList<string> emotes = Emotes ?? Array.Empty<string>();
            if (BG == null || (emotes.Count == 0 && TotalPages <= 1))
            {
                return;
            }

            time += Engine.RawDeltaTime;

            if (!Shown)
            {
                Selected = -1;
            }

            selectedTime += Engine.RawDeltaTime;
            if (prevSelected != Selected)
            {
                selectedTime = 0f;
                prevSelected = Selected;
            }

            popupTime += Engine.RawDeltaTime;
            if (Shown && !popupShown)
            {
                popupTime = 0f;
            }
            else if ((Shown && popupTime > 1f) || (!Shown && popupTime < 1f))
            {
                popupTime = 1f;
            }

            popupShown = Shown;

            float popupAlpha;
            float popupScale;
            if (popupTime < 0.1f)
            {
                float t = popupTime / 0.1f;
                popupAlpha = Ease.CubeOut(t);
                popupScale = Ease.ElasticOut(t);
            }
            else if (popupTime < 1f)
            {
                popupAlpha = 1f;
                popupScale = 1f;
            }
            else
            {
                float t = (popupTime - 1f) / 0.2f;
                popupAlpha = 1f - Ease.CubeIn(t);
                popupScale = 1f - 0.2f * Ease.CubeIn(t);
            }

            float alpha = Alpha * popupAlpha;
            if (alpha <= 0f)
            {
                return;
            }

            if (Tracking == null)
            {
                return;
            }

            Level level = SceneAs<Level>();
            if (level == null)
            {
                return;
            }

            int count = emotes.Count;
            float wheelSizeMult = count <= 8 ? 1.0f : (count <= 12 ? 1.24f : 1.44f);
            float ringFactor = count <= 8 ? 0.75f : (count <= 12 ? 0.78f : 0.80f);
            float iconFactor = count <= 8 ? 0.24f : (count <= 12 ? 0.19f : 0.155f);

            float scale = popupScale * wheelSizeMult * CelesteNetClientUtils.GetScreenScale(level);
            float radius = BG.Width * 0.5f * ringFactor * scale;

            CelesteNetClientUtils.GetClampedScreenPos(Tracking.Position, level, out Vector2 center, radius * 1.15f, radius * 1.15f, 0f, -8f);

            Color wheelTint = Color.White * alpha * alpha * alpha;
            BG.DrawCentered(center, wheelTint, Vector2.One * scale);

            if (Indicator != null && Shown && Selected >= 0)
            {
                Indicator.DrawCentered(center, wheelTint, Vector2.One * scale, Angle);
            }

            if (count == 0)
            {
                string emptyMsg = "MODOPTIONS_NRM_ORG_EMPTY_WHEEL".DialogCleanOrNull() ?? "Vacía";
                CelesteNetClientFont.DrawOutline(
                    emptyMsg,
                    center + new Vector2(0f, -18f * scale),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.24f * scale,
                    Color.LightGray * (alpha * 0.85f),
                    2f,
                    Color.Black * (alpha * alpha * alpha)
                );

                if (TotalPages > 1)
                {
                    string emptyPageText = $"{PageIndex + 1}/{TotalPages}";
                    CelesteNetClientFont.DrawOutline(
                        emptyPageText,
                        center + new Vector2(0f, 18f * scale),
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * 0.22f * scale,
                        Color.White * (alpha * 0.85f),
                        2f,
                        Color.Black * (alpha * alpha * alpha)
                    );
                }
                return;
            }

            float selectedScale = 1.2f
                - 0.2f * Calc.Clamp(Ease.CubeOut(selectedTime / 0.1f), 0f, 1f)
                + (float)Math.Sin(time * 1.8f) * 0.05f;

            for (int i = 0; i < count; i++)
            {
                if (Line != null && count > 1)
                {
                    float lineAngle = (i + 0.5f) / count * 2f * (float)Math.PI;
                    Line.DrawCentered(center, wheelTint, Vector2.One * scale, lineAngle);
                }

                string emote = NrmEmoteConfig.RepairUnsafeEmote(emotes[i]);
                if (string.IsNullOrEmpty(emote))
                {
                    continue;
                }

                float itemAngle = (float)i / count * 2f * (float)Math.PI;
                Vector2 itemPos = center + new Vector2((float)Math.Cos(itemAngle), (float)Math.Sin(itemAngle)) * radius;

                bool isSelected = Selected == i;

                if (GhostEmote.IsIcon(emote))
                {
                    MTexture icon = GhostEmote.GetIcon(emote, isSelected ? selectedTime : 0f);
                    if (icon == null)
                    {
                        continue;
                    }

                    Vector2 iconSize = new Vector2(icon.Width, icon.Height);
                    float iconScale = GhostEmote.Size / Math.Max(iconSize.X, iconSize.Y) * iconFactor * scale;
                    float iconAlpha = !isSelected
                        ? 0.7f
                        : (Calc.BetweenInterval(selectedTime, 0.1f) ? 0.9f : 1f);

                    icon.DrawCentered(
                        itemPos,
                        Color.White * iconAlpha * alpha,
                        Vector2.One * (isSelected ? selectedScale : 1f) * iconScale
                    );
                }
                else
                {
                    bool hasCustomColor = NrmEmoteConfig.TryParseColoredTextEmote(emote, out string displayText, out Color customColor, out _);
                    if (!hasCustomColor)
                    {
                        displayText = emote;
                    }

                    Vector2 textSize = CelesteNetClientFont.Measure(displayText);
                    float maxDim = Math.Max(textSize.X, textSize.Y);
                    if (maxDim <= 0f)
                    {
                        continue;
                    }

                    float textScale = GhostEmote.Size / maxDim * iconFactor * scale;
                    Color textColor;
                    if (hasCustomColor)
                    {
                        textColor = isSelected ? customColor : (customColor * 0.80f);
                    }
                    else
                    {
                        textColor = !isSelected
                            ? Color.LightSlateGray
                            : (Calc.BetweenInterval(selectedTime, 0.1f) ? TextSelectColorA : TextSelectColorB);
                    }

                    CelesteNetClientFont.DrawOutline(
                        displayText,
                        itemPos,
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * (isSelected ? selectedScale : 1f) * textScale,
                        textColor * alpha,
                        2f,
                        Color.Black * alpha * alpha * alpha
                    );
                }
            }

            if (TotalPages > 1)
            {
                string pageText = $"{PageIndex + 1}/{TotalPages}";
                CelesteNetClientFont.DrawOutline(
                    pageText,
                    center,
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.22f * scale,
                    Color.White * (alpha * 0.85f),
                    2f,
                    Color.Black * (alpha * alpha * alpha)
                );
            }
        }
    }
}
