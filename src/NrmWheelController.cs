using System;
using System.Collections.Generic;
using System.Reflection;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Components;
using Celeste.Mod.CelesteNet.Client.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Teclas efectivas ya resueltas para el frame actual (navegación activa y prevención de colisiones).
    /// </summary>
    public readonly struct NrmEffectiveKeys
    {
        public readonly Keys[] OpenKeys;
        public readonly Keys[] CancelKeys;
        public readonly Keys[] NavUpKeys;
        public readonly Keys[] NavDownKeys;
        public readonly Keys[] NavLeftKeys;
        public readonly Keys[] NavRightKeys;
        public readonly Keys[] PrevPageKeys;
        public readonly Keys[] NextPageKeys;
        public readonly Keys[] SpamEmoteKeys;
        public readonly Keys[] RainbowEmoteKeys;
        public readonly Keys[] AllNavKeys;
        public readonly Keys[] AllPageKeys;

        public NrmEffectiveKeys(
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] allNavKeys,
            Keys[] allPageKeys)
            : this(
                openKeys,
                cancelKeys,
                navUpKeys,
                navDownKeys,
                navLeftKeys,
                navRightKeys,
                prevPageKeys,
                nextPageKeys,
                NrmEmoteConfig.DefaultSpamEmoteKeys,
                NrmEmoteConfig.DefaultRainbowEmoteKeys,
                allNavKeys,
                allPageKeys)
        {
        }

        public NrmEffectiveKeys(
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] spamEmoteKeys,
            Keys[] rainbowEmoteKeys,
            Keys[] allNavKeys,
            Keys[] allPageKeys)
        {
            OpenKeys = openKeys;
            CancelKeys = cancelKeys;
            NavUpKeys = navUpKeys;
            NavDownKeys = navDownKeys;
            NavLeftKeys = navLeftKeys;
            NavRightKeys = navRightKeys;
            PrevPageKeys = prevPageKeys;
            NextPageKeys = nextPageKeys;
            SpamEmoteKeys = spamEmoteKeys;
            RainbowEmoteKeys = rainbowEmoteKeys;
            AllNavKeys = allNavKeys;
            AllPageKeys = allPageKeys;
        }
    }

    /// <summary>
    /// Controlador de entradas y ciclo de vida de la rueda de emotes NRM en teclado.
    /// </summary>
    public sealed class NrmWheelController
    {
        private const string ForceIdleTag = "NrmEmoteWheel";
        private const int CancelPostReleaseGraceFrames = 3;

        private static readonly MethodInfo VirtualJoystickSetValueMethod =
            typeof(VirtualJoystick).GetProperty("Value", BindingFlags.Instance | BindingFlags.Public)?.GetSetMethod(true);

        private static readonly FieldInfo VirtualJoystickValueBackingField =
            typeof(VirtualJoystick).GetField("<Value>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly NrmEmoteConfig _config;
        private readonly NrmWheelStateMachine _state = new NrmWheelStateMachine();
        private readonly NrmRainbowEmoteController _rainbow = new NrmRainbowEmoteController();
        private readonly List<NrmEmoteWheel> _orphanWheelsBuffer = new List<NrmEmoteWheel>();

        private Player _player;
        private NrmEmoteWheel _wheel;
        private int _cancelSuppressionGraceFrames;
        private bool _suppressOpenKeysUntilReleased;
        private bool _hooksInstalled;

        public NrmWheelController(NrmEmoteConfig config)
        {
            _config = config;
        }

        public void Load()
        {
            if (_hooksInstalled)
            {
                return;
            }

            On.Monocle.MInput.Update += OnMInputUpdate;
            On.Celeste.HeartGem.Collect += OnHeartGemCollect;
            On.Celeste.HeartGem.EndCutscene += OnHeartGemEndCutscene;
            On.Celeste.Player.Die += OnPlayerDie;
            _hooksInstalled = true;
        }

        public void Unload()
        {
            if (_hooksInstalled)
            {
                On.Monocle.MInput.Update -= OnMInputUpdate;
                On.Celeste.HeartGem.Collect -= OnHeartGemCollect;
                On.Celeste.HeartGem.EndCutscene -= OnHeartGemEndCutscene;
                On.Celeste.Player.Die -= OnPlayerDie;
                _hooksInstalled = false;
            }

            CleanupWheelAndForceIdle();
            _state.Reset();
            _rainbow.Reset();
            _cancelSuppressionGraceFrames = 0;
            _suppressOpenKeysUntilReleased = false;
            _player = null;
        }

        private void OnMInputUpdate(On.Monocle.MInput.orig_Update orig)
        {
            orig();

            try
            {
                UpdateWheelFromInput();
            }
            catch (Exception ex)
            {
                Logger.Log(LogLevel.Warn, "NRM", $"Error actualizando rueda NRM: {ex.Message}");
            }
        }

        private void UpdateWheelFromInput()
        {
            Level level = Engine.Scene as Level;
            if (level == null)
            {
                CleanupWheelAndForceIdle();
                _player = null;
            }
            else
            {
                if (_player == null || _player.Scene != level)
                {
                    _player = level.Tracker.GetEntity<Player>();
                }

                if (_wheel != null && _wheel.Scene != level)
                {
                    _wheel.ForceHideAndRemove();
                    _wheel = null;
                }

                if (_player != null && _wheel == null)
                {
                    _wheel = new NrmEmoteWheel(_player);
                    NrmEmoteWheel.ActiveInstance = _wheel;
                    level.Add(_wheel);
                }

                PurgeOrphanWheels(level);
            }

            MInput.KeyboardData kb = MInput.Keyboard;
            if (!(NrmModule.Instance?.IsKeyboardConfigOpen ?? false))
            {
                _config.CheckForHotReload(DateTime.UtcNow, forceCheck: false);
                if (kb != null && AnyKeyPressed(kb, _config.OpenKeys))
                {
                    _config.CheckForHotReload(DateTime.UtcNow, forceCheck: true);
                }
            }

            NrmSettings settings = NrmModule.Settings;
            bool enabled = settings?.Enabled ?? true;
            WheelActivationMode mode = settings?.ActivationMode ?? WheelActivationMode.Hold;
            WheelNavigationMode navMode = settings?.NavigationMode ?? WheelNavigationMode.Arrows;
            bool enablePageSwitching = settings?.EnablePageSwitching ?? true;
            int pageSize = NrmEmoteConfig.SanitizePageSize(settings?.WheelSlotsPerPage ?? NrmEmoteConfig.PageSize);
            bool freezePlayer = settings?.FreezePlayerOnWheel ?? false;

            NrmEffectiveKeys keys = ResolveEffectiveKeys(navMode, _config);

            CelesteNetClientContext ctx = CelesteNetClientModule.Instance?.Context;
            CelesteNetChatComponent chat = ctx?.Chat;
            CelesteNetEmoteComponent cnetEmote = ctx?.Get<CelesteNetEmoteComponent>();
            bool controllerWheelShown = cnetEmote?.Wheel?.Shown ?? false;
            bool consoleOpen = Engine.Commands?.Open ?? false;

            bool weAreFreezing = _wheel != null && _wheel.IsFreezingScene;
            bool externalPause = level != null && level.Paused && !weAreFreezing;
            bool externalOverlay = level != null && level.Overlay != null && !(_wheel?.IsOwnOverlay(level.Overlay) ?? false);

#pragma warning disable CS0618
            bool canInteract = enabled
                && level != null
                && !externalPause
                && !externalOverlay
                && _player != null
                && !_player.Dead
                && (Engine.TimeRate > 0.05f || weAreFreezing)
                && !consoleOpen
                && !(chat?.Active ?? false)
                && !controllerWheelShown;
#pragma warning restore CS0618

            bool confirmPressed = IsExpandedConfirmPressed(kb, in keys);

            int effectiveTotalPages = enablePageSwitching ? _config.GetTotalPages(pageSize) : 1;
            int previewPageIndex = effectiveTotalPages > 0 ? ((_state.PageIndex % effectiveTotalPages) + effectiveTotalPages) % effectiveTotalPages : 0;
            string[] currentPagePreview = _config.GetPageEmotes(previewPageIndex, pageSize);

            var wheelInput = new NrmWheelInput
            {
                Enabled = enabled,
                CanInteract = canInteract,
                Mode = mode,
                WDown = kb != null && AnyKeyCheck(kb, keys.OpenKeys),
                WPressed = kb != null && AnyKeyPressed(kb, keys.OpenKeys),
                WReleased = kb != null && AnyKeyReleased(kb, keys.OpenKeys),
                UpDown = kb != null && AnyKeyCheck(kb, keys.NavUpKeys),
                DownDown = kb != null && AnyKeyCheck(kb, keys.NavDownKeys),
                LeftDown = kb != null && AnyKeyCheck(kb, keys.NavLeftKeys),
                RightDown = kb != null && AnyKeyCheck(kb, keys.NavRightKeys),
                UpPressed = kb != null && AnyKeyPressed(kb, keys.NavUpKeys),
                DownPressed = kb != null && AnyKeyPressed(kb, keys.NavDownKeys),
                LeftPressed = kb != null && AnyKeyPressed(kb, keys.NavLeftKeys),
                RightPressed = kb != null && AnyKeyPressed(kb, keys.NavRightKeys),
                CancelPressed = kb != null && AnyKeyPressed(kb, keys.CancelKeys),
                ConfirmPressed = confirmPressed,
                SpamPressed = kb != null && AnyKeyPressed(kb, keys.SpamEmoteKeys),
                SpamDown = kb != null && AnyKeyCheck(kb, keys.SpamEmoteKeys),
                PrevPagePressed = enablePageSwitching && kb != null && AnyKeyPressed(kb, keys.PrevPageKeys),
                NextPagePressed = enablePageSwitching && kb != null && AnyKeyPressed(kb, keys.NextPageKeys),
                TotalEmotes = enablePageSwitching ? _config.Emotes.Length : Math.Min(_config.Emotes.Length, pageSize),
                PageSize = pageSize,
                ExplicitTotalPages = effectiveTotalPages,
                CurrentPageEmoteCount = currentPagePreview.Length,
                RawDeltaTime = Engine.RawDeltaTime
            };

            NrmWheelStepResult step = _state.Step(in wheelInput);
            string[] pageEmotes = _config.GetPageEmotes(_state.PageIndex, pageSize);

            if (!enabled || externalPause || externalOverlay)
            {
                _wheel?.ForceHideImmediately();
                _rainbow.Reset();
            }

            if (_wheel != null)
            {
                NrmEmoteWheel.ActiveInstance = _wheel;
                _wheel.FreezeMode = freezePlayer;
                _wheel.Emotes = pageEmotes;
                _wheel.PageIndex = _state.PageIndex;
                _wheel.TotalPages = enablePageSwitching ? _config.GetTotalPages(pageSize) : 1;
                _wheel.Shown = _state.IsOpen;
                _wheel.Selected = _state.Selected;
                _wheel.Angle = _state.Angle;
                _wheel.SyncFreezeAndTimeRate(level);
            }

            if (step.ShouldSuppressCancelAction)
            {
                _rainbow.Reset();
            }

            if (step.SendSlotIndex >= 0 && step.SendSlotIndex < pageEmotes.Length)
            {
                SendEmote(_player, pageEmotes[step.SendSlotIndex]);
            }

            bool rainbowTogglePressed = kb != null &&
                keys.RainbowEmoteKeys != null &&
                keys.RainbowEmoteKeys.Length > 0 &&
                AnyKeyPressed(kb, keys.RainbowEmoteKeys);

            if (rainbowTogglePressed && canInteract)
            {
                ConsumeKeysButtons(keys.RainbowEmoteKeys);
            }

            string rainbowEmote = _rainbow.Step(canInteract, rainbowTogglePressed, _config.Emotes, Engine.RawDeltaTime);
            if (!string.IsNullOrEmpty(rainbowEmote))
            {
                SendEmote(_player, rainbowEmote);
            }

            if (step.ShouldSuppressCancelAction || step.ShouldSuppressOpenKeyAction)
            {
                _cancelSuppressionGraceFrames = CancelPostReleaseGraceFrames;
            }

            if (step.ShouldSuppressOpenKeyAction)
            {
                _suppressOpenKeysUntilReleased = true;
            }

            bool openKeysHeld = kb != null && AnyKeyCheck(kb, keys.OpenKeys);
            if (!openKeysHeld)
            {
                _suppressOpenKeysUntilReleased = false;
            }

            bool cancelKeysHeld = kb != null && AnyKeyCheck(kb, keys.CancelKeys);
            if (_cancelSuppressionGraceFrames > 0 || _suppressOpenKeysUntilReleased)
            {
                ConsumeActionButtons(
                    in keys,
                    suppressOpenKeys: _state.IsOpen || _suppressOpenKeysUntilReleased || _cancelSuppressionGraceFrames > 0,
                    suppressNavAndPageKeys: _state.IsOpen || _cancelSuppressionGraceFrames > 0,
                    enablePageSwitching: enablePageSwitching);
                if (!cancelKeysHeld && !_suppressOpenKeysUntilReleased && _cancelSuppressionGraceFrames > 0)
                {
                    _cancelSuppressionGraceFrames--;
                }
            }

            if (step.ShouldSuppressPlayerInput)
            {
                SuppressMovementAndActions(in keys, enablePageSwitching);
            }

            CelesteNetMainComponent main = ctx?.Main;
            if (main != null)
            {
                if (_wheel != null && _wheel.Shown)
                {
                    main.StateUpdated |= main.ForceIdle.Add(ForceIdleTag);
                }
                else
                {
                    main.StateUpdated |= main.ForceIdle.Remove(ForceIdleTag);
                }
            }
        }

        /// <summary>
        /// Resuelve las teclas efectivas según el modo de navegación activo, evitando colisiones
        /// entre teclas de navegación (WASD o personalizadas), abrir, cancelar y cambiar pestañas.
        /// </summary>
        public static NrmEffectiveKeys ResolveEffectiveKeys(WheelNavigationMode mode, NrmEmoteConfig config)
        {
            if (config == null)
            {
                return ResolveEffectiveKeys(
                    mode,
                    NrmEmoteConfig.DefaultOpenKeys,
                    NrmEmoteConfig.DefaultCancelKeys,
                    NrmEmoteConfig.DefaultNavUpKeys,
                    NrmEmoteConfig.DefaultNavDownKeys,
                    NrmEmoteConfig.DefaultNavLeftKeys,
                    NrmEmoteConfig.DefaultNavRightKeys,
                    NrmEmoteConfig.DefaultPrevPageKeys,
                    NrmEmoteConfig.DefaultNextPageKeys,
                    NrmEmoteConfig.DefaultSpamEmoteKeys,
                    NrmEmoteConfig.DefaultRainbowEmoteKeys);
            }

            return ResolveEffectiveKeys(
                mode,
                config.OpenKeys,
                config.CancelKeys,
                config.NavUpKeys,
                config.NavDownKeys,
                config.NavLeftKeys,
                config.NavRightKeys,
                config.PrevPageKeys,
                config.NextPageKeys,
                config.SpamEmoteKeys,
                config.RainbowEmoteKeys);
        }

        /// <summary>
        /// Sobrecarga de compatibilidad para 9 parámetros de teclas (usa Spam y Rainbow por defecto).
        /// </summary>
        public static NrmEffectiveKeys ResolveEffectiveKeys(
            WheelNavigationMode mode,
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] customUpKeys,
            Keys[] customDownKeys,
            Keys[] customLeftKeys,
            Keys[] customRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys)
        {
            return ResolveEffectiveKeys(
                mode,
                openKeys,
                cancelKeys,
                customUpKeys,
                customDownKeys,
                customLeftKeys,
                customRightKeys,
                prevPageKeys,
                nextPageKeys,
                NrmEmoteConfig.DefaultSpamEmoteKeys,
                NrmEmoteConfig.DefaultRainbowEmoteKeys);
        }

        /// <summary>
        /// Resuelve las teclas efectivas a partir de arreglos explícitos de configuración.
        /// </summary>
        public static NrmEffectiveKeys ResolveEffectiveKeys(
            WheelNavigationMode mode,
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] customUpKeys,
            Keys[] customDownKeys,
            Keys[] customLeftKeys,
            Keys[] customRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] spamEmoteKeys,
            Keys[] rainbowEmoteKeys)
        {
            Keys[] navUp;
            Keys[] navDown;
            Keys[] navLeft;
            Keys[] navRight;

            switch (mode)
            {
                case WheelNavigationMode.Wasd:
                    navUp = new[] { Keys.W };
                    navDown = new[] { Keys.S };
                    navLeft = new[] { Keys.A };
                    navRight = new[] { Keys.D };
                    break;
                case WheelNavigationMode.Custom:
                    navUp = SanitizeNonEmpty(customUpKeys, NrmEmoteConfig.DefaultNavUpKeys);
                    navDown = SanitizeNonEmpty(customDownKeys, NrmEmoteConfig.DefaultNavDownKeys);
                    navLeft = SanitizeNonEmpty(customLeftKeys, NrmEmoteConfig.DefaultNavLeftKeys);
                    navRight = SanitizeNonEmpty(customRightKeys, NrmEmoteConfig.DefaultNavRightKeys);
                    break;
                default:
                    navUp = (Keys[])NrmEmoteConfig.DefaultNavUpKeys.Clone();
                    navDown = (Keys[])NrmEmoteConfig.DefaultNavDownKeys.Clone();
                    navLeft = (Keys[])NrmEmoteConfig.DefaultNavLeftKeys.Clone();
                    navRight = (Keys[])NrmEmoteConfig.DefaultNavRightKeys.Clone();
                    break;
            }

            Keys[] allNavKeys = DistinctUnion(navUp, navDown, navLeft, navRight);

            Keys[] safeOpen = SanitizeNonEmpty(openKeys, NrmEmoteConfig.DefaultOpenKeys);
            Keys[] nonCollidingOpen = ExcludeKeys(safeOpen, allNavKeys);
            Keys[] effectiveOpen = nonCollidingOpen.Length > 0 ? nonCollidingOpen : safeOpen;

            Keys[] safeCancel = SanitizeNonEmpty(cancelKeys, NrmEmoteConfig.DefaultCancelKeys);
            Keys[] effectiveCancel = ExcludeKeys(safeCancel, allNavKeys, effectiveOpen);

            Keys[] safePrevPage = SanitizeNonEmpty(prevPageKeys, NrmEmoteConfig.DefaultPrevPageKeys);
            Keys[] effectivePrevPage = ExcludeKeys(safePrevPage, effectiveOpen, effectiveCancel, allNavKeys);

            Keys[] safeNextPage = SanitizeNonEmpty(nextPageKeys, NrmEmoteConfig.DefaultNextPageKeys);
            Keys[] effectiveNextPage = ExcludeKeys(safeNextPage, effectiveOpen, effectiveCancel, allNavKeys, effectivePrevPage);

            Keys[] allPageKeys = DistinctUnion(effectivePrevPage, effectiveNextPage);

            Keys[] safeSpam = SanitizeNonEmpty(spamEmoteKeys, NrmEmoteConfig.DefaultSpamEmoteKeys);
            Keys[] effectiveSpam = ExcludeKeys(safeSpam, effectiveOpen, effectiveCancel, allNavKeys, allPageKeys);

            Keys[] safeRainbow = SanitizeAllowEmpty(rainbowEmoteKeys);
            Keys[] effectiveRainbow = safeRainbow.Length > 0
                ? ExcludeKeys(safeRainbow, effectiveOpen, effectiveCancel, allNavKeys, allPageKeys, effectiveSpam)
                : Array.Empty<Keys>();

            return new NrmEffectiveKeys(
                effectiveOpen,
                effectiveCancel,
                navUp,
                navDown,
                navLeft,
                navRight,
                effectivePrevPage,
                effectiveNextPage,
                effectiveSpam,
                effectiveRainbow,
                allNavKeys,
                allPageKeys);
        }

        private void SendEmote(Player player, string emoteText)
        {
            string trimmed = NrmEmoteConfig.RepairUnsafeEmote(emoteText);
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return;
            }

            bool isColored = NrmEmoteConfig.TryParseColoredTextEmote(trimmed, out string plainText, out Color customColor, out _);
            string wireText = isColored ? plainText : trimmed;

            CelesteNetClientContext ctx = CelesteNetClientModule.Instance?.Context ?? CelesteNetClientModule.Instance?.AnyContext;
            if (ctx?.Client?.IsReady == true)
            {
                uint localId = ctx.Client.PlayerInfo?.ID ?? 0u;
                if (isColored)
                {
                    if (localId != 0u)
                    {
                        NrmColoredEmoteRenderer.RecordRecentColor(localId, wireText, customColor);
                    }
                    NrmModule.GetActiveNetComponent()?.SendEmoteColor(wireText, customColor);
                }
                else if (localId != 0u && NrmColoredEmoteRenderer.ClearRecentColor(localId, wireText))
                {
                    NrmModule.GetActiveNetComponent()?.SendEmoteColor(wireText, Color.White);
                }

                CelesteNetEmoteComponent emoteComp = ctx.Get<CelesteNetEmoteComponent>();
                if (emoteComp != null)
                {
                    emoteComp.Send(wireText);
                    return;
                }
            }

            // Respaldo local cuando aún no hay conexión activa a CelesteNet.
            if (player?.Scene != null)
            {
                var ge = new GhostEmote(player, wireText)
                {
                    PopIn = true,
                    FadeOut = true
                };
                if (isColored)
                {
                    NrmColoredEmoteRenderer.TagGhostEmote(ge, customColor);
                }
                player.Scene.Add(ge);
            }
        }

        private static Keys[] SanitizeNonEmpty(Keys[] keys, Keys[] fallback)
        {
            if (keys == null || keys.Length == 0)
            {
                return (Keys[])fallback.Clone();
            }

            var list = new List<Keys>(keys.Length);
            var seen = new HashSet<Keys>();
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != Keys.None && seen.Add(keys[i]))
                {
                    list.Add(keys[i]);
                }
            }

            return list.Count > 0 ? list.ToArray() : (Keys[])fallback.Clone();
        }

        private static Keys[] SanitizeAllowEmpty(Keys[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return Array.Empty<Keys>();
            }

            var list = new List<Keys>(keys.Length);
            var seen = new HashSet<Keys>();
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != Keys.None && seen.Add(keys[i]))
                {
                    list.Add(keys[i]);
                }
            }

            return list.Count > 0 ? list.ToArray() : Array.Empty<Keys>();
        }

        private static Keys[] ExcludeKeys(Keys[] source, params Keys[][] excludedSets)
        {
            var result = new List<Keys>(source.Length);
            for (int i = 0; i < source.Length; i++)
            {
                Keys candidate = source[i];
                bool excluded = false;
                for (int s = 0; s < excludedSets.Length; s++)
                {
                    if (ContainsKey(excludedSets[s], candidate))
                    {
                        excluded = true;
                        break;
                    }
                }

                if (!excluded)
                {
                    result.Add(candidate);
                }
            }

            return result.Count > 0 ? result.ToArray() : Array.Empty<Keys>();
        }

        private static Keys[] DistinctUnion(params Keys[][] arrays)
        {
            var list = new List<Keys>();
            var seen = new HashSet<Keys>();
            for (int a = 0; a < arrays.Length; a++)
            {
                Keys[] arr = arrays[a];
                if (arr == null)
                {
                    continue;
                }

                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] != Keys.None && seen.Add(arr[i]))
                    {
                        list.Add(arr[i]);
                    }
                }
            }

            return list.ToArray();
        }

        private static bool AnyKeyCheck(MInput.KeyboardData kb, Keys[] keys)
        {
            if (keys == null)
            {
                return false;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (kb.Check(keys[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyKeyPressed(MInput.KeyboardData kb, Keys[] keys)
        {
            if (keys == null)
            {
                return false;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (kb.Pressed(keys[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyKeyReleased(MInput.KeyboardData kb, Keys[] keys)
        {
            if (keys == null)
            {
                return false;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (kb.Released(keys[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsKey(Keys[] keys, Keys target)
        {
            if (keys == null)
            {
                return false;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsExpandedConfirmPressed(MInput.KeyboardData kb, in NrmEffectiveKeys keys)
        {
            if (kb != null)
            {
                Keys[] candidates = { Keys.Enter, Keys.Space };
                for (int i = 0; i < candidates.Length; i++)
                {
                    Keys k = candidates[i];
                    if (kb.Pressed(k) && !IsKeyUsedByWheel(k, in keys))
                    {
                        return true;
                    }
                }
            }

            VirtualButton menuConfirm = Input.MenuConfirm;
            if (menuConfirm != null && menuConfirm.Pressed)
            {
                List<Keys> boundKeys = menuConfirm.Binding?.Keyboard;
                if (boundKeys == null ||
                    (!BindingContainsAnyKey(boundKeys, keys.OpenKeys) &&
                     !BindingContainsAnyKey(boundKeys, keys.CancelKeys) &&
                     !BindingContainsAnyKey(boundKeys, keys.AllNavKeys) &&
                     !BindingContainsAnyKey(boundKeys, keys.SpamEmoteKeys) &&
                     !BindingContainsAnyKey(boundKeys, keys.RainbowEmoteKeys)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsKeyUsedByWheel(Keys key, in NrmEffectiveKeys keys)
        {
            return ContainsKey(keys.OpenKeys, key) ||
                   ContainsKey(keys.CancelKeys, key) ||
                   ContainsKey(keys.AllNavKeys, key) ||
                   ContainsKey(keys.AllPageKeys, key) ||
                   ContainsKey(keys.SpamEmoteKeys, key) ||
                   ContainsKey(keys.RainbowEmoteKeys, key);
        }

        private static void SuppressMovementAndActions(in NrmEffectiveKeys keys, bool enablePageSwitching)
        {
            if (Input.MoveX != null)
            {
                Input.MoveX.Value = 0;
            }

            if (Input.MoveY != null)
            {
                Input.MoveY.Value = 0;
            }

            if (Input.GliderMoveY != null)
            {
                Input.GliderMoveY.Value = 0;
            }

            SetJoystickValue(Input.Aim, Vector2.Zero);
            SetJoystickValue(Input.Feather, Vector2.Zero);
            ConsumeActionButtons(in keys, suppressOpenKeys: true, suppressNavAndPageKeys: true, enablePageSwitching: enablePageSwitching);
        }

        private static void ConsumeActionButtons(
            in NrmEffectiveKeys keys,
            bool suppressOpenKeys,
            bool suppressNavAndPageKeys,
            bool enablePageSwitching)
        {
            // Nota: LeftShift/RightShift también suele estar en Input.CrouchDash (DemoDash),
            // así que consumir CrouchDash evita un demo-dash involuntario al abrir/cerrar con Shift.
            ConsumeButton(Input.Dash);
            ConsumeButton(Input.CrouchDash);
            ConsumeButton(Input.Talk);
            ConsumeButton(Input.MenuCancel);
            ConsumeButton(Input.MenuConfirm);
            ConsumeButton(CelesteNetClientModule.Settings?.ButtonChat?.Button);

            ConsumeIfMapped(Input.Jump, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
            ConsumeIfMapped(Input.Grab, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
            ConsumeIfMapped(Input.QuickRestart, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
            ConsumeIfMapped(Input.MenuJournal, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
            ConsumeIfMapped(Input.Pause, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
            ConsumeIfMapped(Input.MenuConfirm, in keys, suppressOpenKeys, suppressNavAndPageKeys, enablePageSwitching);
        }

        private static void ConsumeIfMapped(
            VirtualButton button,
            in NrmEffectiveKeys keys,
            bool suppressOpenKeys,
            bool suppressNavAndPageKeys,
            bool enablePageSwitching)
        {
            if (button?.Binding?.Keyboard == null)
            {
                return;
            }

            List<Keys> boundKeys = button.Binding.Keyboard;
            if (BindingContainsAnyKey(boundKeys, keys.CancelKeys) ||
                (suppressOpenKeys && BindingContainsAnyKey(boundKeys, keys.OpenKeys)) ||
                (suppressNavAndPageKeys && BindingContainsAnyKey(boundKeys, keys.AllNavKeys)) ||
                (suppressNavAndPageKeys && BindingContainsAnyKey(boundKeys, keys.SpamEmoteKeys)) ||
                (suppressNavAndPageKeys && enablePageSwitching && BindingContainsAnyKey(boundKeys, keys.AllPageKeys)))
            {
                ConsumeButton(button);
            }
        }

        private static void ConsumeKeysButtons(Keys[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return;
            }

            VirtualButton[] buttons =
            {
                Input.Dash,
                Input.CrouchDash,
                Input.Talk,
                Input.Jump,
                Input.Grab,
                Input.QuickRestart,
                Input.MenuJournal,
                Input.Pause,
                Input.MenuConfirm,
                Input.MenuCancel,
                CelesteNetClientModule.Settings?.ButtonChat?.Button
            };

            for (int i = 0; i < buttons.Length; i++)
            {
                VirtualButton btn = buttons[i];
                if (btn?.Binding?.Keyboard != null && BindingContainsAnyKey(btn.Binding.Keyboard, keys))
                {
                    ConsumeButton(btn);
                }
            }
        }

        private void PurgeOrphanWheels(Level level)
        {
            if (level?.Entities == null)
            {
                return;
            }

            _orphanWheelsBuffer.Clear();
            foreach (Entity entity in level.Entities)
            {
                if (entity is NrmEmoteWheel other && !ReferenceEquals(other, _wheel))
                {
                    _orphanWheelsBuffer.Add(other);
                }
            }

            for (int i = 0; i < _orphanWheelsBuffer.Count; i++)
            {
                _orphanWheelsBuffer[i].ForceHideAndRemove();
            }

            _orphanWheelsBuffer.Clear();
        }

        private static bool BindingContainsAnyKey(List<Keys> boundKeys, Keys[] keys)
        {
            if (keys == null)
            {
                return false;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (boundKeys.Contains(keys[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ConsumeButton(VirtualButton button)
        {
            if (button == null)
            {
                return;
            }

            button.ConsumeBuffer();
            button.ConsumePress();
        }

        private static void SetJoystickValue(VirtualJoystick joystick, Vector2 value)
        {
            if (joystick == null)
            {
                return;
            }

            if (VirtualJoystickSetValueMethod != null)
            {
                VirtualJoystickSetValueMethod.Invoke(joystick, new object[] { value });
                return;
            }

            VirtualJoystickValueBackingField?.SetValue(joystick, value);
        }

        private void OnHeartGemCollect(On.Celeste.HeartGem.orig_Collect orig, HeartGem self, Player player)
        {
            orig(self, player);

            if (_wheel != null)
            {
                _wheel.TimeRateSkip.Add(self.IsFake ? "EmptySpaceHeart" : "HeartGem");
                if (self.IsFake)
                {
                    _wheel.TimeSkipForcedDelay = 10f;
                }
            }
        }

        private void OnHeartGemEndCutscene(On.Celeste.HeartGem.orig_EndCutscene orig, HeartGem self)
        {
            orig(self);

            if (_wheel != null)
            {
                _wheel.TimeRateSkip.Remove("HeartGem");
            }
        }

        private PlayerDeadBody OnPlayerDie(
            On.Celeste.Player.orig_Die orig,
            Player self,
            Vector2 direction,
            bool evenIfInvincible,
            bool registerDeathInStats)
        {
            PlayerDeadBody body = orig(self, direction, evenIfInvincible, registerDeathInStats);

            if (body != null && _wheel != null)
            {
                _wheel.TimeRateSkip.Add("PlayerDead");
                _wheel.Shown = false;
                _wheel.ForceSetTimeRate = true;
            }

            return body;
        }

        private void CleanupWheelAndForceIdle()
        {
            _rainbow.Reset();
            if (_wheel != null)
            {
                _wheel.ForceHideAndRemove();
                _wheel = null;
            }

            NrmEmoteWheel.ActiveInstance = null;

            CelesteNetMainComponent main = CelesteNetClientModule.Instance?.Context?.Main;
            if (main != null)
            {
                main.StateUpdated |= main.ForceIdle.Remove(ForceIdleTag);
            }
        }
    }
}
