using System.Collections.Generic;
using Celeste;
using Celeste.Mod;
using Microsoft.Xna.Framework.Input;
using Monocle;
using YamlDotNet.Serialization;

namespace NRM
{
    /// <summary>
    /// Modo de apertura de la rueda de emotes con la tecla de activación.
    /// </summary>
    public enum WheelActivationMode
    {
        /// <summary>
        /// La rueda permanece abierta mientras se mantiene presionada la tecla de abrir (predeterminado).
        /// </summary>
        Hold,

        /// <summary>
        /// La rueda se abre al pulsar una vez y se cierra al pulsar otra vez.
        /// </summary>
        Toggle
    }

    /// <summary>
    /// Modo de navegación dentro de la rueda de emotes.
    /// </summary>
    public enum WheelNavigationMode
    {
        /// <summary>
        /// Navega con las flechas del teclado (predeterminado).
        /// </summary>
        Arrows,

        /// <summary>
        /// Navega con las teclas W, A, S y D.
        /// </summary>
        Wasd,

        /// <summary>
        /// Usa las teclas personalizadas configuradas en Opciones de Teclado o emotes.txt.
        /// </summary>
        Custom
    }

    /// <summary>
    /// Ajustes del mod NRM (Navi Rueda Mod) mostrados en Mod Options de Everest.
    /// </summary>
    [SettingName("MODOPTIONS_NRM_TITLE")]
    public class NrmSettings : EverestModuleSettings
    {
        [SettingName("MODOPTIONS_NRM_ENABLED")]
        [SettingSubText("MODOPTIONS_NRM_ENABLED_SUB")]
        public bool Enabled { get; set; } = true;

        [SettingName("MODOPTIONS_NRM_ACTIVATION_MODE")]
        [SettingSubText("MODOPTIONS_NRM_ACTIVATION_MODE_SUB")]
        public WheelActivationMode ActivationMode { get; set; } = WheelActivationMode.Hold;

        [SettingName("MODOPTIONS_NRM_NAVIGATION_MODE")]
        [SettingSubText("MODOPTIONS_NRM_NAVIGATION_MODE_SUB")]
        public WheelNavigationMode NavigationMode { get; set; } = WheelNavigationMode.Arrows;

        [SettingName("MODOPTIONS_NRM_ENABLE_PAGE_SWITCH")]
        [SettingSubText("MODOPTIONS_NRM_ENABLE_PAGE_SWITCH_SUB")]
        public bool EnablePageSwitching { get; set; } = true;

        [SettingName("MODOPTIONS_NRM_SLOTS_PER_PAGE")]
        [SettingSubText("MODOPTIONS_NRM_SLOTS_PER_PAGE_SUB")]
        public int WheelSlotsPerPage { get; set; } = NrmEmoteConfig.PageSize;

        [SettingName("MODOPTIONS_NRM_FREEZE_PLAYER")]
        [SettingSubText("MODOPTIONS_NRM_FREEZE_PLAYER_SUB")]
        public bool FreezePlayerOnWheel { get; set; } = false;

        [SettingName("MODOPTIONS_NRM_AUTOCONNECT")]
        [SettingSubText("MODOPTIONS_NRM_AUTOCONNECT_SUB")]
        public bool AutoConnectCelesteNet { get; set; } = true;

        [SettingName("MODOPTIONS_NRM_FIX_MENU_WIDTH")]
        [SettingSubText("MODOPTIONS_NRM_FIX_MENU_WIDTH_SUB")]
        public bool FixCutOffModOptions { get; set; } = true;

        [SettingName("MODOPTIONS_NRM_CHECK_GITHUB_UPDATES")]
        [SettingSubText("MODOPTIONS_NRM_CHECK_GITHUB_UPDATES_SUB")]
        public bool CheckGitHubUpdates { get; set; } = true;

        [SettingIgnore]
        public bool HasCustomInGameKeys { get; set; }

        [SettingIgnore]
        public bool HasCustomSavedEmotes { get; set; }

        [SettingIgnore]
        public List<string> SavedEmotes { get; set; } = new List<string>();

        [SettingIgnore]
        public bool HasCustomPages { get; set; }

        [SettingIgnore]
        public List<List<string>> SavedPages { get; set; } = new List<List<string>>();

        [SettingIgnore]
        public int AppliedEmoteCatalogVersion { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_OPEN")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.W, Keys.LeftShift, Keys.RightShift })]
        public ButtonBinding ButtonOpenWheel { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_CANCEL")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.X, Keys.S })]
        public ButtonBinding ButtonCancelWheel { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_UP")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.Up })]
        public ButtonBinding ButtonWheelUp { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_DOWN")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.Down })]
        public ButtonBinding ButtonWheelDown { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_LEFT")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.Left })]
        public ButtonBinding ButtonWheelLeft { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_RIGHT")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.Right })]
        public ButtonBinding ButtonWheelRight { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_PREV_PAGE")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.Q })]
        public ButtonBinding ButtonPrevPage { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_NEXT_PAGE")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.E })]
        public ButtonBinding ButtonNextPage { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_SPAM")]
        [DefaultButtonBinding(new Buttons[0], new[] { Keys.F })]
        public ButtonBinding ButtonSpamEmote { get; set; }

        [SettingName("MODOPTIONS_NRM_KEY_RAINBOW")]
        [DefaultButtonBinding(new Buttons[0], new Keys[0])]
        public ButtonBinding ButtonRainbowEmotes { get; set; }

        [YamlIgnore]
        [SettingName("MODOPTIONS_NRM_ORGANIZE_EMOTES")]
        [SettingSubText("MODOPTIONS_NRM_ORGANIZE_EMOTES_SUB")]
        public bool OrganizeEmotes { get; set; }

        [YamlIgnore]
        [SettingName("MODOPTIONS_NRM_COPY_PLAYER_EMOTES")]
        [SettingSubText("MODOPTIONS_NRM_COPY_PLAYER_EMOTES_SUB")]
        public bool CopyPlayerEmotes { get; set; }

        [YamlIgnore]
        [SettingName("MODOPTIONS_NRM_RELOAD_EMOTES")]
        [SettingSubText("MODOPTIONS_NRM_RELOAD_EMOTES_SUB")]
        public bool ReloadEmotes { get; set; }

        /// <summary>
        /// Crea el selector de modo de apertura (Mantener tecla / Presionar tecla) con nombres localizados.
        /// </summary>
        public void CreateActivationModeEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_ACTIVATION_MODE".DialogCleanOrNull() ?? "Modo de apertura de rueda";
            string description = "MODOPTIONS_NRM_ACTIVATION_MODE_SUB".DialogCleanOrNull()
                ?? "Mantener (por defecto): abre mientras mantienes W o Shift.";

            string holdLabel = "MODOPTIONS_NRM_MODE_HOLD".DialogCleanOrNull() ?? "Mantener tecla";
            string toggleLabel = "MODOPTIONS_NRM_MODE_TOGGLE".DialogCleanOrNull() ?? "Presionar tecla";

            var option = new TextMenu.Option<WheelActivationMode>(label);
            option.Add(holdLabel, WheelActivationMode.Hold, ActivationMode == WheelActivationMode.Hold);
            option.Add(toggleLabel, WheelActivationMode.Toggle, ActivationMode == WheelActivationMode.Toggle);
            option.Change(selected =>
            {
                ActivationMode = selected;
                NrmModule.Instance?.SaveSettings();
            });

            menu.Add(option);
            option.AddDescription(menu, description);
        }

        /// <summary>
        /// Crea un único selector cíclico para elegir entre Flechas, WASD o teclas personalizadas.
        /// </summary>
        public void CreateNavigationModeEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_NAVIGATION_MODE".DialogCleanOrNull() ?? "Mover rueda con";
            string description = "MODOPTIONS_NRM_NAVIGATION_MODE_SUB".DialogCleanOrNull()
                ?? "Elige si mueves la rueda con Flechas, WASD o botones personalizados.";

            string arrowsLabel = "MODOPTIONS_NRM_NAV_ARROWS".DialogCleanOrNull() ?? "Flechas";
            string wasdLabel = "MODOPTIONS_NRM_NAV_WASD".DialogCleanOrNull() ?? "WASD";
            string customLabel = "MODOPTIONS_NRM_NAV_CUSTOM".DialogCleanOrNull() ?? "Personalizado";

            var option = new TextMenu.Option<WheelNavigationMode>(label);
            option.Add(arrowsLabel, WheelNavigationMode.Arrows, NavigationMode == WheelNavigationMode.Arrows);
            option.Add(wasdLabel, WheelNavigationMode.Wasd, NavigationMode == WheelNavigationMode.Wasd);
            option.Add(customLabel, WheelNavigationMode.Custom, NavigationMode == WheelNavigationMode.Custom);
            option.Change(selected =>
            {
                NavigationMode = selected;
                NrmModule.Instance?.SaveSettings();
            });

            menu.Add(option);
            option.AddDescription(menu, description);
        }

        /// <summary>
        /// Crea el selector de cantidad de casillas por pestaña en la rueda (8, 12 o 16).
        /// </summary>
        public void CreateWheelSlotsPerPageEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_SLOTS_PER_PAGE".DialogCleanOrNull() ?? "Casillas por pestaña";
            string description = "MODOPTIONS_NRM_SLOTS_PER_PAGE_SUB".DialogCleanOrNull()
                ?? "8 (Clásico): 8 direcciones. 12 o 16: usa Izq/Der para girar y Arr/Ab para saltar.";

            int sanitized = NrmEmoteConfig.SanitizePageSize(WheelSlotsPerPage);
            string slot8Label = "MODOPTIONS_NRM_SLOTS_8".DialogCleanOrNull() ?? "8 (Clásico)";
            string slot12Label = "MODOPTIONS_NRM_SLOTS_12".DialogCleanOrNull() ?? "12";
            string slot16Label = "MODOPTIONS_NRM_SLOTS_16".DialogCleanOrNull() ?? "16";

            var option = new TextMenu.Option<int>(label);
            option.Add(slot8Label, 8, sanitized == 8);
            option.Add(slot12Label, 12, sanitized == 12);
            option.Add(slot16Label, 16, sanitized == 16);
            option.Change(selected =>
            {
                WheelSlotsPerPage = NrmEmoteConfig.SanitizePageSize(selected);
                NrmModule.Instance?.SaveSettings();
            });

            menu.Add(option);
            option.AddDescription(menu, description);
        }

        /// <summary>
        /// Abre el menú interactivo para reordenar emotes o moverlos entre pestañas en caliente.
        /// </summary>
        public void CreateOrganizeEmotesEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_ORGANIZE_EMOTES".DialogCleanOrNull() ?? "Organizar emotes de la rueda";
            string description = "MODOPTIONS_NRM_ORGANIZE_EMOTES_SUB".DialogCleanOrNull()
                ?? "Cambia el lugar o la pestaña de cualquier emote en caliente.";

            var button = new TextMenu.Button(label);
            button.Pressed(() =>
            {
                if (Engine.Scene == null)
                {
                    return;
                }

                menu.Focused = false;
                var ui = new NrmEmoteOrganizerUI(menu);
                Engine.Scene.Add(ui);
                Engine.Scene.OnEndOfFrame += () => Engine.Scene?.Entities?.UpdateLists();
            });

            menu.Add(button);
            button.AddDescription(menu, description);
        }

        /// <summary>
        /// Abre la lista de jugadores conectados para copiarles emotes que no tengas.
        /// </summary>
        public void CreateCopyPlayerEmotesEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_COPY_PLAYER_EMOTES".DialogCleanOrNull() ?? "Copiar emotes de jugador";
            string description = "MODOPTIONS_NRM_COPY_PLAYER_EMOTES_SUB".DialogCleanOrNull()
                ?? "Copia emotes de otro jugador con NRM (o usa /pr <nombre>).";

            var button = new TextMenu.Button(label);
            button.Pressed(() =>
            {
                if (Engine.Scene == null)
                {
                    return;
                }

                menu.Focused = false;
                var ui = new NrmCopyPlayerEmotesUI(menu);
                Engine.Scene.Add(ui);
                Engine.Scene.OnEndOfFrame += () => Engine.Scene?.Entities?.UpdateLists();
            });

            menu.Add(button);
            button.AddDescription(menu, description);
        }

        /// <summary>
        /// Crea el botón para recargar emotes.txt en caliente desde el menú del juego.
        /// </summary>
        public void CreateReloadEmotesEntry(TextMenu menu, bool inGame)
        {
            string label = "MODOPTIONS_NRM_RELOAD_EMOTES".DialogCleanOrNull() ?? "Recargar emotes y teclas (emotes.txt)";
            string description = "MODOPTIONS_NRM_RELOAD_EMOTES_SUB".DialogCleanOrNull()
                ?? "Vuelve a leer emotes.txt sin reiniciar el juego.";

            var button = new TextMenu.Button(label);
            button.Pressed(() =>
            {
                NrmModule.Instance?.EmoteConfig?.Reload();
                NrmModule.Instance?.SyncSettingsBindingsFromConfig();
            });

            menu.Add(button);
            button.AddDescription(menu, description);
        }
    }
}
