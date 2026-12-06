using System;
using System.Collections.Generic;
using System.IO;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.CelesteNet.Client;
using FMOD.Studio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Monocle;
using NRM.Net;
using NRM.Updater;

namespace NRM
{
    /// <summary>
    /// Módulo principal de NRM (Navi Rueda Mod), dedicado para sol :3.
    /// </summary>
    public sealed class NrmModule : EverestModule
    {
        private const string LogTag = "NRM";
        private const int MaxAutoConnectDelayFrames = 10;

        public static NrmModule Instance { get; private set; }
        public static NrmSettings Settings => Instance?._Settings as NrmSettings;

        public override Type SettingsType => typeof(NrmSettings);

        public NrmEmoteConfig EmoteConfig { get; private set; }
        public NrmWheelController Controller { get; private set; }
        public bool IsKeyboardConfigOpen => _isKeyboardConfigOpen;

        private bool _autoConnectAttempted;
        private bool _isKeyboardConfigOpen;
        private bool _startupSyncDone;

        public override void Load()
        {
            Instance = this;
            _startupSyncDone = false;

            EmoteConfig = new NrmEmoteConfig();
            EmoteConfig.Initialize(Metadata);
            EmoteConfig.OnConfigChanged += OnEmoteConfigChanged;

            Controller = new NrmWheelController(EmoteConfig);
            Controller.Load();

            NrmMenuWidthFix.Load();
            NrmChatCommandHook.Load();
            NrmGitHubUpdater.Load();

            CelesteNetClientContext.OnCreate += OnClientContextCreated;
            CelesteNetClientContext existingContext = CelesteNetClientModule.Instance?.AnyContext;
            if (existingContext != null && !existingContext.IsDisposed)
            {
                AttachNetComponent(existingContext, initializeIfConnected: true);
            }

            Everest.Events.Celeste.OnSceneTransition += OnSceneTransition;

            ApplyStartupSync();
            Logger.Log(LogLevel.Info, LogTag, "NRM (Navi Rueda Mod) cargado - Dedicado para sol :3");
        }

        public override void Unload()
        {
            if (_isKeyboardConfigOpen && Settings != null && EmoteConfig != null)
            {
                _isKeyboardConfigOpen = false;
                PersistKeyboardConfigLive(Settings);
            }

            Everest.Events.Celeste.OnSceneTransition -= OnSceneTransition;
            CelesteNetClientContext.OnCreate -= OnClientContextCreated;

            CelesteNetClientContext existingContext = CelesteNetClientModule.Instance?.AnyContext;
            if (existingContext != null &&
                !existingContext.IsDisposed &&
                existingContext.Components.TryGetValue(typeof(NrmNetSyncComponent), out CelesteNetGameComponent component))
            {
                existingContext.Components.Remove(typeof(NrmNetSyncComponent));
                component.Dispose();
            }

            NrmGitHubUpdater.Unload();
            NrmChatCommandHook.Unload();
            NrmMenuWidthFix.Unload();

            if (EmoteConfig != null)
            {
                EmoteConfig.OnConfigChanged -= OnEmoteConfigChanged;
            }

            Controller?.Unload();
            Controller = null;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public override void OnInputInitialize()
        {
            base.OnInputInitialize();

            if (EmoteConfig == null || Settings == null)
            {
                return;
            }

            if (_isKeyboardConfigOpen)
            {
                PersistKeyboardConfigLive(Settings);
                return;
            }

            if (!_startupSyncDone)
            {
                ApplyStartupSync();
            }
            else
            {
                SyncSettingsBindingsFromConfig();
            }
        }

        /// <summary>
        /// Devuelve el componente P2P activo de NRM dentro del contexto actual de CelesteNet.
        /// </summary>
        public static NrmNetSyncComponent GetActiveNetComponent()
        {
            CelesteNetClientContext context = CelesteNetClientModule.Instance?.AnyContext;
            if (context == null || context.IsDisposed)
            {
                return null;
            }

            return context.Components.TryGetValue(typeof(NrmNetSyncComponent), out CelesteNetGameComponent component)
                ? component as NrmNetSyncComponent
                : null;
        }

        /// <summary>
        /// Aplica cambios en los emotes (organizador o copia P2P) y los persiste tanto en emotes.txt como en ajustes del juego.
        /// </summary>
        public void ApplyEmotesAndPersist(IList<string> emotes)
        {
            if (EmoteConfig == null)
            {
                return;
            }

            EmoteConfig.SetEmotes(emotes, persistToDisk: true);
            NrmSettings settings = Settings;
            if (settings != null)
            {
                settings.SavedEmotes = new List<string>(EmoteConfig.Emotes);
                settings.HasCustomSavedEmotes = true;
                SaveSettings();
            }
        }

        public override void CreateModMenuSection(TextMenu menu, bool inGame, EventInstance snapshot)
        {
            int startIndex = menu.Items.Count;
            base.CreateModMenuSection(menu, inGame, snapshot);

            for (int i = startIndex; i < menu.Items.Count; i++)
            {
                if (menu.Items[i] is TextMenu.OnOff onOff)
                {
                    onOff.OnValueChange += _ => SaveSettings();
                }
            }
        }

        /// <summary>
        /// Determina si al iniciar el juego deben prevalecer los ajustes guardados dentro del juego
        /// por encima de las directivas leídas de emotes.txt (o de un archivo .zip de solo lectura).
        /// </summary>
        public static bool ShouldPreferSettingsOverConfigOnStartup(
            bool hasCustomInGameKeys,
            bool hasWritableDiskConfig,
            DateTime? settingsFileWriteTimeUtc,
            DateTime? emotesFileWriteTimeUtc)
        {
            if (!hasCustomInGameKeys)
            {
                return false;
            }

            if (!hasWritableDiskConfig)
            {
                return true;
            }

            if (settingsFileWriteTimeUtc.HasValue &&
                emotesFileWriteTimeUtc.HasValue &&
                settingsFileWriteTimeUtc.Value > emotesFileWriteTimeUtc.Value.AddSeconds(1))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Sincroniza las teclas efectivas de EmoteConfig hacia los ButtonBinding de Mod Options.
        /// </summary>
        public void SyncSettingsBindingsFromConfig()
        {
            NrmSettings settings = Settings;
            if (settings == null || EmoteConfig == null)
            {
                return;
            }

            SetBindingKeys(settings.ButtonOpenWheel, EmoteConfig.OpenKeys);
            SetBindingKeys(settings.ButtonCancelWheel, EmoteConfig.CancelKeys);
            SetBindingKeys(settings.ButtonWheelUp, EmoteConfig.NavUpKeys);
            SetBindingKeys(settings.ButtonWheelDown, EmoteConfig.NavDownKeys);
            SetBindingKeys(settings.ButtonWheelLeft, EmoteConfig.NavLeftKeys);
            SetBindingKeys(settings.ButtonWheelRight, EmoteConfig.NavRightKeys);
            SetBindingKeys(settings.ButtonPrevPage, EmoteConfig.PrevPageKeys);
            SetBindingKeys(settings.ButtonNextPage, EmoteConfig.NextPageKeys);
            SetBindingKeys(settings.ButtonSpamEmote, EmoteConfig.SpamEmoteKeys);
            SetBindingKeys(settings.ButtonRainbowEmotes, EmoteConfig.RainbowEmoteKeys);
        }

        protected override void CreateModMenuSectionHeader(TextMenu menu, bool inGame, EventInstance snapshot)
        {
            base.CreateModMenuSectionHeader(menu, inGame, snapshot);

            string description = "MODOPTIONS_NRM_DESCRIPTION".DialogCleanOrNull()
                ?? "Se llama NRM por las siglas de Navi Rueda Mod.\nRueda de emotes de CelesteNet para teclado.\nDedicado para sol :3";

            var headerDescription = new TextMenuExt.SubHeaderExt(description, null)
            {
                TextColor = Color.LightGray,
                HeightExtra = 10f
            };

            menu.Add(headerDescription);
        }

        protected override void CreateModMenuSectionKeyBindings(TextMenu menu, bool inGame, EventInstance snapshot)
        {
            SyncSettingsBindingsFromConfig();

            menu.Add(new TextMenu.Button(Dialog.Clean("options_keyconfig")).Pressed(() =>
            {
                menu.Focused = false;
                _isKeyboardConfigOpen = true;
                Keys[][] prevNavSnapshot = SnapshotDirectionalKeys(Settings);

                var ui = new ModuleSettingsKeyboardConfigUI(this);
                ui.OnClose += () =>
                {
                    _isKeyboardConfigOpen = false;
                    OnKeyboardConfigClosed(menu, prevNavSnapshot);
                    menu.Focused = true;
                };

                Engine.Scene.Add(ui);
                Engine.Scene.OnEndOfFrame += () => Engine.Scene.Entities.UpdateLists();
            }));
        }

        private void OnKeyboardConfigClosed(TextMenu menu, Keys[][] prevNavSnapshot)
        {
            NrmSettings settings = Settings;
            if (settings == null || EmoteConfig == null)
            {
                return;
            }

            Keys[][] currentNavKeys = SnapshotDirectionalKeys(settings);
            if (!DirectionalKeysEqual(prevNavSnapshot, currentNavKeys) &&
                !IsDefaultArrowNavigation(currentNavKeys))
            {
                settings.NavigationMode = WheelNavigationMode.Custom;
                SyncNavigationModeOptionInMenu(menu, WheelNavigationMode.Custom);
            }

            settings.HasCustomInGameKeys = true;
            EmoteConfig.ApplyKeysFromSettings(
                ReadBindingsFromSettings(settings),
                persistToDisk: true);
            SyncSettingsBindingsFromConfig();
            SaveSettings();
        }

        private void OnEmoteConfigChanged()
        {
            SyncSettingsBindingsFromConfig();
            if (_startupSyncDone && !_isKeyboardConfigOpen)
            {
                NrmSettings settings = Settings;
                if (settings != null && EmoteConfig != null)
                {
                    settings.SavedEmotes = new List<string>(EmoteConfig.Emotes);
                }

                SaveSettings();
            }
        }

        private void ApplyStartupSync()
        {
            NrmSettings settings = Settings;
            if (settings == null || EmoteConfig == null)
            {
                return;
            }

            DateTime? emotesTimeUtc = EmoteConfig.HasWritableDiskConfig
                ? EmoteConfig.DiskConfigLastWriteTimeUtc
                : (DateTime?)null;

            bool preferSettingsOnStartup = ShouldPreferSettingsOverConfigOnStartup(
                settings.HasCustomInGameKeys || settings.HasCustomSavedEmotes,
                EmoteConfig.HasWritableDiskConfig,
                TryGetSettingsFileWriteTimeUtc(),
                emotesTimeUtc);

            if (preferSettingsOnStartup)
            {
                if (settings.HasCustomSavedEmotes && settings.SavedEmotes != null && settings.SavedEmotes.Count > 0)
                {
                    EmoteConfig.SetEmotes(settings.SavedEmotes, persistToDisk: EmoteConfig.HasWritableDiskConfig);
                }

                if (settings.HasCustomInGameKeys)
                {
                    if (!HasAnyInitializedKeyBinding(settings))
                    {
                        return;
                    }

                    NrmKeyBindings bindings = ReadBindingsFromSettingsWithFallback(settings, EmoteConfig);
                    EmoteConfig.ApplyKeysFromSettings(bindings, persistToDisk: EmoteConfig.HasWritableDiskConfig);
                }

                MigrateCatalogEmotesIfNeeded(settings);
                SyncSettingsBindingsFromConfig();
                _startupSyncDone = true;
                return;
            }

            if (settings.HasCustomSavedEmotes)
            {
                settings.SavedEmotes = new List<string>(EmoteConfig.Emotes);
            }

            MigrateCatalogEmotesIfNeeded(settings);
            SyncSettingsBindingsFromConfig();
            if (HasAnyInitializedKeyBinding(settings))
            {
                _startupSyncDone = true;
            }
        }

        private void MigrateCatalogEmotesIfNeeded(NrmSettings settings)
        {
            if (settings == null || EmoteConfig == null ||
                settings.AppliedEmoteCatalogVersion >= NrmEmoteConfig.CurrentEmoteCatalogVersion)
            {
                return;
            }

            string[] repaired = NrmEmoteConfig.RepairUnsafeEmotes(EmoteConfig.Emotes, out int repairedCount);
            string[] merged = NrmEmoteConfig.MergeCatalogEmotes(
                repaired,
                NrmEmoteConfig.DefaultEmotes,
                out int addedCount);

            if (repairedCount > 0 || addedCount > 0)
            {
                EmoteConfig.SetEmotes(merged, persistToDisk: EmoteConfig.HasWritableDiskConfig);
            }

            if (settings.HasCustomSavedEmotes)
            {
                settings.SavedEmotes = new List<string>(EmoteConfig.Emotes);
            }

            settings.AppliedEmoteCatalogVersion = NrmEmoteConfig.CurrentEmoteCatalogVersion;
            SaveSettings();
        }

        private static void OnClientContextCreated(CelesteNetClientContext context)
        {
            AttachNetComponent(context, initializeIfConnected: false);
        }

        private static void AttachNetComponent(CelesteNetClientContext context, bool initializeIfConnected)
        {
            if (context == null || context.IsDisposed || context.Components.ContainsKey(typeof(NrmNetSyncComponent)))
            {
                return;
            }

            Game game = Engine.Instance;
            if (game == null)
            {
                return;
            }

            var component = new NrmNetSyncComponent(context, game);
            context.Components[typeof(NrmNetSyncComponent)] = component;
            game.Components.Add(component);
            if (initializeIfConnected && context.Client != null)
            {
                component.Init();
            }
        }

        private void PersistKeyboardConfigLive(NrmSettings settings)
        {
            if (settings == null || EmoteConfig == null)
            {
                return;
            }

            NrmKeyBindings liveBindings = ReadBindingsFromSettingsWithFallback(settings, EmoteConfig);
            settings.HasCustomInGameKeys = true;
            EmoteConfig.ApplyKeysFromSettings(liveBindings, persistToDisk: true);
            SaveSettings();
        }

        private DateTime? TryGetSettingsFileWriteTimeUtc()
        {
            try
            {
                string modName = Metadata?.Name;
                if (string.IsNullOrEmpty(modName))
                {
                    return null;
                }

                string path = UserIO.GetSaveFilePath("modsettings-" + modName);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    return File.GetLastWriteTimeUtc(path);
                }
            }
            catch
            {
                // Ignora errores transitorios al consultar la fecha del archivo de ajustes.
            }

            return null;
        }

        private static bool HasAnyInitializedKeyBinding(NrmSettings settings)
        {
            return settings != null &&
                (HasKeys(settings.ButtonOpenWheel) ||
                 HasKeys(settings.ButtonCancelWheel) ||
                 HasKeys(settings.ButtonWheelUp) ||
                 HasKeys(settings.ButtonWheelDown) ||
                 HasKeys(settings.ButtonWheelLeft) ||
                 HasKeys(settings.ButtonWheelRight) ||
                 HasKeys(settings.ButtonPrevPage) ||
                 HasKeys(settings.ButtonNextPage) ||
                 HasKeys(settings.ButtonSpamEmote) ||
                 HasKeys(settings.ButtonRainbowEmotes));
        }

        private static bool HasKeys(ButtonBinding binding)
        {
            return binding?.Keys != null && binding.Keys.Count > 0;
        }

        private static NrmKeyBindings ReadBindingsFromSettingsWithFallback(NrmSettings settings, NrmEmoteConfig config)
        {
            return new NrmKeyBindings(
                CopyBindingKeys(settings?.ButtonOpenWheel) ?? CloneKeys(config?.OpenKeys, NrmEmoteConfig.DefaultOpenKeys),
                CopyBindingKeys(settings?.ButtonCancelWheel) ?? CloneKeys(config?.CancelKeys, NrmEmoteConfig.DefaultCancelKeys),
                CopyBindingKeys(settings?.ButtonWheelUp) ?? CloneKeys(config?.NavUpKeys, NrmEmoteConfig.DefaultNavUpKeys),
                CopyBindingKeys(settings?.ButtonWheelDown) ?? CloneKeys(config?.NavDownKeys, NrmEmoteConfig.DefaultNavDownKeys),
                CopyBindingKeys(settings?.ButtonWheelLeft) ?? CloneKeys(config?.NavLeftKeys, NrmEmoteConfig.DefaultNavLeftKeys),
                CopyBindingKeys(settings?.ButtonWheelRight) ?? CloneKeys(config?.NavRightKeys, NrmEmoteConfig.DefaultNavRightKeys),
                CopyBindingKeys(settings?.ButtonPrevPage) ?? CloneKeys(config?.PrevPageKeys, NrmEmoteConfig.DefaultPrevPageKeys),
                CopyBindingKeys(settings?.ButtonNextPage) ?? CloneKeys(config?.NextPageKeys, NrmEmoteConfig.DefaultNextPageKeys),
                CopyBindingKeys(settings?.ButtonSpamEmote) ?? CloneKeys(config?.SpamEmoteKeys, NrmEmoteConfig.DefaultSpamEmoteKeys),
                CopyBindingKeysAllowEmpty(settings?.ButtonRainbowEmotes, config?.RainbowEmoteKeys));
        }

        private static Keys[] CloneKeys(Keys[] source, Keys[] fallback)
        {
            Keys[] target = source != null && source.Length > 0 ? source : fallback;
            return (Keys[])target.Clone();
        }

        private static NrmKeyBindings ReadBindingsFromSettings(NrmSettings settings)
        {
            return new NrmKeyBindings(
                CopyBindingKeys(settings.ButtonOpenWheel),
                CopyBindingKeys(settings.ButtonCancelWheel),
                CopyBindingKeys(settings.ButtonWheelUp),
                CopyBindingKeys(settings.ButtonWheelDown),
                CopyBindingKeys(settings.ButtonWheelLeft),
                CopyBindingKeys(settings.ButtonWheelRight),
                CopyBindingKeys(settings.ButtonPrevPage),
                CopyBindingKeys(settings.ButtonNextPage),
                CopyBindingKeys(settings.ButtonSpamEmote),
                CopyBindingKeysAllowEmpty(settings.ButtonRainbowEmotes, NrmEmoteConfig.DefaultRainbowEmoteKeys));
        }

        private static Keys[] CopyBindingKeys(ButtonBinding binding)
        {
            List<Keys> keys = binding?.Keys;
            return keys != null && keys.Count > 0 ? keys.ToArray() : null;
        }

        private static Keys[] CopyBindingKeysAllowEmpty(ButtonBinding binding, Keys[] fallback)
        {
            if (binding == null)
            {
                return fallback != null && fallback.Length > 0 ? (Keys[])fallback.Clone() : Array.Empty<Keys>();
            }

            List<Keys> keys = binding.Keys;
            return keys != null && keys.Count > 0 ? keys.ToArray() : Array.Empty<Keys>();
        }

        private static Keys[][] SnapshotDirectionalKeys(NrmSettings settings)
        {
            return new[]
            {
                CopyBindingKeys(settings?.ButtonWheelUp) ?? (Keys[])NrmEmoteConfig.DefaultNavUpKeys.Clone(),
                CopyBindingKeys(settings?.ButtonWheelDown) ?? (Keys[])NrmEmoteConfig.DefaultNavDownKeys.Clone(),
                CopyBindingKeys(settings?.ButtonWheelLeft) ?? (Keys[])NrmEmoteConfig.DefaultNavLeftKeys.Clone(),
                CopyBindingKeys(settings?.ButtonWheelRight) ?? (Keys[])NrmEmoteConfig.DefaultNavRightKeys.Clone()
            };
        }

        private static bool DirectionalKeysEqual(Keys[][] a, Keys[][] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                Keys[] ka = a[i];
                Keys[] kb = b[i];
                if (ka == null || kb == null || ka.Length != kb.Length)
                {
                    return false;
                }

                for (int j = 0; j < ka.Length; j++)
                {
                    if (ka[j] != kb[j])
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool IsDefaultArrowNavigation(Keys[][] navKeys)
        {
            return DirectionalKeysEqual(navKeys, new[]
            {
                NrmEmoteConfig.DefaultNavUpKeys,
                NrmEmoteConfig.DefaultNavDownKeys,
                NrmEmoteConfig.DefaultNavLeftKeys,
                NrmEmoteConfig.DefaultNavRightKeys
            });
        }

        private static void SyncNavigationModeOptionInMenu(TextMenu menu, WheelNavigationMode mode)
        {
            if (menu?.Items == null)
            {
                return;
            }

            for (int i = 0; i < menu.Items.Count; i++)
            {
                if (menu.Items[i] is TextMenu.Option<WheelNavigationMode> option)
                {
                    for (int j = 0; j < option.Values.Count; j++)
                    {
                        if (option.Values[j].Item2 == mode)
                        {
                            option.Index = j;
                            return;
                        }
                    }
                }
            }
        }

        private static void SetBindingKeys(ButtonBinding binding, Keys[] keys)
        {
            if (binding == null)
            {
                return;
            }

            var target = new List<Keys>(keys?.Length ?? 0);
            if (keys != null)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (keys[i] != Keys.None && !target.Contains(keys[i]))
                    {
                        target.Add(keys[i]);
                    }
                }
            }

            binding.Keys = target;
        }

        private void OnSceneTransition(Scene last, Scene next)
        {
            if (_autoConnectAttempted)
            {
                return;
            }

            if (!(Settings?.AutoConnectCelesteNet ?? true))
            {
                return;
            }

            if (next is Overworld || next is Level)
            {
                _autoConnectAttempted = true;
                MainThreadHelper.Schedule(() => TryAutoConnectCelesteNet(0));
            }
        }

        private void TryAutoConnectCelesteNet(int attempt)
        {
            if (!(Settings?.AutoConnectCelesteNet ?? true))
            {
                return;
            }

            CelesteNetClientModule cnet = CelesteNetClientModule.Instance;
            CelesteNetClientSettings cnetSettings = CelesteNetClientModule.Settings;

            if ((cnet == null || cnetSettings == null || cnet.UIRenderTarget == null) && attempt < MaxAutoConnectDelayFrames)
            {
                MainThreadHelper.Schedule(() => TryAutoConnectCelesteNet(attempt + 1), forceQueue: true);
                return;
            }

            if (cnet == null || cnetSettings == null)
            {
                return;
            }

            if (!cnetSettings.Connected)
            {
                Logger.Log(LogLevel.Info, LogTag, "Activando CelesteNet automáticamente al abrir el juego.");
                cnetSettings.Connected = true;
            }
        }
    }
}
