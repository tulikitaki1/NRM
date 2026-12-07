using System;
using System.Collections.Generic;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Editor visual completo de la rueda NRM: permite añadir o quitar emotes del catálogo,
    /// crear o eliminar pestañas y reordenar o mover emotes entre ranuras y pestañas en vivo.
    /// </summary>
    public sealed class NrmEmoteOrganizerUI : Entity
    {
        private static readonly string[] SlotDirectionLabels =
        {
            "1 Der",
            "2 Ab-Der",
            "3 Abajo",
            "4 Ab-Izq",
            "5 Izq",
            "6 Arr-Izq",
            "7 Arriba",
            "8 Arr-Der"
        };

        private static readonly Color AccentGreen = Calc.HexToColor("84FF54");
        private static readonly Color AccentYellow = Calc.HexToColor("FCFF59");
        private static readonly Color AccentCyan = Calc.HexToColor("67E8F9");
        private static readonly Color AccentRed = Calc.HexToColor("FB7185");

        private const int MaxVisibleTabs = 7;
        private const int ToolbarButtonCount = 5;
        private const int CatalogVisibleRows = 8;

        private readonly TextMenu _parentMenu;
        private readonly bool _parentMenuWasVisible;
        private readonly Level _level;
        private bool? _oldAllowHudHide;
        private bool _restoredParent;

        private readonly MTexture _wheelBg;
        private readonly MTexture _wheelLine;
        private readonly MTexture _wheelIndicator;

        private int _currentPage;
        private int _selectedSlot;
        private bool _focusToolbar;
        private int _toolbarIndex;

        private int _pickedPage = -1;
        private int _pickedSlot = -1;
        private string _pendingCreatedEmote;

        private bool _inCatalogMode;
        private int _catalogCategoryIndex;
        private int _catalogSelectedIndex;
        private int _catalogScrollOffset;
        private int _catalogPreferredSlot = -1;

        private bool _inTextCreatorMode;
        private bool _textInputSubscribed;
        private string _textCreatorBuffer = string.Empty;
        private int _textCreatorColorIndex;
        private int _textCreatorEditPage = -1;
        private int _textCreatorEditSlot = -1;
        private int _textCreatorPreferredSlot = -1;

        private float _inputDelay = 0.16f;
        private float _animTime;
        private string _statusToast;
        private float _statusToastTimer;
        private bool _closing;

        public NrmEmoteOrganizerUI(TextMenu parentMenu)
            : base(Vector2.Zero)
        {
            Tag = Tags.HUD | Tags.PauseUpdate;
            Depth = -10000;

            _parentMenu = parentMenu;
            if (_parentMenu != null)
            {
                _parentMenuWasVisible = _parentMenu.Visible;
                _parentMenu.Focused = false;
                _parentMenu.Visible = false;
            }

            _level = Engine.Scene as Level;
            if (_level != null)
            {
                _oldAllowHudHide = _level.AllowHudHide;
                _level.AllowHudHide = false;
            }

            _wheelBg = GFX.Gui.Has("celestenet/iconwheel/bg") ? GFX.Gui["celestenet/iconwheel/bg"] : null;
            _wheelLine = GFX.Gui.Has("celestenet/iconwheel/line") ? GFX.Gui["celestenet/iconwheel/line"] : null;
            _wheelIndicator = GFX.Gui.Has("celestenet/iconwheel/indicator") ? GFX.Gui["celestenet/iconwheel/indicator"] : null;
        }

        private static int GetActivePageSize()
        {
            return NrmEmoteConfig.SanitizePageSize(NrmModule.Settings?.WheelSlotsPerPage ?? NrmEmoteConfig.PageSize);
        }

        private static List<List<string>> LoadEditablePages(int pageSize)
        {
            NrmEmoteConfig cfg = NrmModule.Instance?.EmoteConfig;
            return cfg != null
                ? cfg.GetEditablePages(pageSize)
                : NrmEmoteConfig.BuildPagesFromFlat(NrmEmoteConfig.StarterEmotes, pageSize);
        }

        private void SavePages(List<List<string>> pages)
        {
            NrmModule.Instance?.ApplyPagesAndPersist(pages);
        }

        private void ShowToast(string text, float duration = 2.2f)
        {
            _statusToast = text;
            _statusToastTimer = duration;
        }

        public override void Update()
        {
            base.Update();
            _animTime += Engine.RawDeltaTime;
            if (_statusToastTimer > 0f)
            {
                _statusToastTimer = Math.Max(0f, _statusToastTimer - Engine.RawDeltaTime);
                if (_statusToastTimer <= 0f)
                {
                    _statusToast = null;
                }
            }

            if (_closing)
            {
                return;
            }

            int pageSize = GetActivePageSize();
            List<List<string>> pages = LoadEditablePages(pageSize);
            int totalPages = Math.Max(1, pages.Count);
            _currentPage = Math.Clamp(_currentPage, 0, totalPages - 1);
            _selectedSlot = Math.Clamp(_selectedSlot, 0, pageSize - 1);

            if (_pickedPage >= totalPages || (_pickedPage >= 0 && (_pickedSlot < 0 || _pickedSlot >= pages[_pickedPage].Count)))
            {
                _pickedPage = -1;
                _pickedSlot = -1;
            }

            if (_inputDelay > 0f)
            {
                _inputDelay -= Engine.RawDeltaTime;
                ConsumeAllMenuInputs();
                return;
            }

            MInput.KeyboardData kb = MInput.Keyboard;
            bool tabPressed = kb != null && kb.Pressed(Keys.Tab);
            bool deletePressed = kb != null && (kb.Pressed(Keys.Delete) || kb.Pressed(Keys.Back));
            bool colorKeyPressed = kb != null && kb.Pressed(Keys.C) && !kb.Check(Keys.LeftControl) && !kb.Check(Keys.RightControl);

            if (_inTextCreatorMode)
            {
                UpdateTextCreatorMode(pages, pageSize, kb);
                ConsumeAllMenuInputs();
                return;
            }

            if (_inCatalogMode)
            {
                UpdateCatalogMode(pages, pageSize, tabPressed);
                ConsumeAllMenuInputs();
                return;
            }

            if (tabPressed && _pickedPage < 0 && string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                OpenCatalogMode(-1);
                ConsumeAllMenuInputs();
                return;
            }

            if (_pickedPage >= 0)
            {
                // Carrying an emote: toolbar has [Quitar] (and [Color] if text emote)
                bool pickedIsText = NrmEmoteConfig.IsTextEmote(pages[_pickedPage][_pickedSlot]);
                _toolbarIndex = pickedIsText ? Math.Clamp(_toolbarIndex, 0, 1) : 0;
            }
            else if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                _toolbarIndex = Math.Clamp(_toolbarIndex, 0, 1);
            }

            if (colorKeyPressed && !_focusToolbar && _pickedPage < 0 && string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                List<string> curTabForColor = pages[_currentPage];
                if (_selectedSlot >= 0 && _selectedSlot < curTabForColor.Count && NrmEmoteConfig.IsTextEmote(curTabForColor[_selectedSlot]))
                {
                    OpenTextCreatorMode(-1, _currentPage, _selectedSlot, curTabForColor[_selectedSlot]);
                    ConsumeAllMenuInputs();
                    return;
                }
            }

            if (deletePressed && !_focusToolbar && _pickedPage < 0 && string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                List<string> curTab = pages[_currentPage];
                if (_selectedSlot >= 0 && _selectedSlot < curTab.Count)
                {
                    string removed = curTab[_selectedSlot];
                    List<List<string>> updated = NrmEmoteConfig.RemoveEmoteFromTab(pages, _currentPage, _selectedSlot, pageSize);
                    SavePages(updated);
                    _pickedPage = -1;
                    _pickedSlot = -1;
                    ShowToast($"Quitado: {NrmEmoteConfig.FormatEmoteDisplayName(removed)}");
                    Audio.Play(SFX.ui_main_button_toggle_off);
                }
                else
                {
                    Audio.Play(SFX.ui_main_button_invalid);
                }

                ConsumeAllMenuInputs();
                return;
            }

            if (_focusToolbar)
            {
                int activeToolbarCount = !string.IsNullOrEmpty(_pendingCreatedEmote)
                    ? 2
                    : (_pickedPage >= 0
                        ? (NrmEmoteConfig.IsTextEmote(pages[_pickedPage][_pickedSlot]) ? 2 : 1)
                        : ToolbarButtonCount);

                if (Input.MenuLeft.Pressed)
                {
                    if (activeToolbarCount > 1)
                    {
                        _toolbarIndex = (_toolbarIndex - 1 + activeToolbarCount) % activeToolbarCount;
                        Audio.Play(SFX.ui_main_roll_up);
                    }
                }
                else if (Input.MenuRight.Pressed)
                {
                    if (activeToolbarCount > 1)
                    {
                        _toolbarIndex = (_toolbarIndex + 1) % activeToolbarCount;
                        Audio.Play(SFX.ui_main_roll_down);
                    }
                }
                else if (Input.MenuDown.Pressed || Input.MenuDown.Repeating)
                {
                    _focusToolbar = false;
                    _selectedSlot = 0;
                    Audio.Play(SFX.ui_main_roll_down);
                }
                else if (Input.MenuUp.Pressed || Input.MenuUp.Repeating)
                {
                    _focusToolbar = false;
                    _selectedSlot = pageSize - 1;
                    Audio.Play(SFX.ui_main_roll_up);
                }
                else if (Input.MenuConfirm.Pressed)
                {
                    HandleToolbarConfirm(pages, pageSize);
                }
                else if (Input.MenuCancel.Pressed || Input.ESC.Pressed)
                {
                    if (!string.IsNullOrEmpty(_pendingCreatedEmote))
                    {
                        _pendingCreatedEmote = null;
                        _focusToolbar = false;
                        ShowToast("Creación cancelada.");
                        Audio.Play(SFX.ui_main_button_back);
                    }
                    else if (_pickedPage >= 0)
                    {
                        _pickedPage = -1;
                        _pickedSlot = -1;
                        _focusToolbar = false;
                        Audio.Play(SFX.ui_main_button_back);
                    }
                    else
                    {
                        Audio.Play(SFX.ui_main_button_back);
                        CloseOrganizer();
                    }
                }
            }
            else
            {
                if (Input.MenuLeft.Pressed)
                {
                    _currentPage = (_currentPage - 1 + totalPages) % totalPages;
                    Audio.Play(SFX.ui_main_button_toggle_off);
                }
                else if (Input.MenuRight.Pressed)
                {
                    _currentPage = (_currentPage + 1) % totalPages;
                    Audio.Play(SFX.ui_main_button_toggle_on);
                }
                else if (Input.MenuUp.Pressed || Input.MenuUp.Repeating)
                {
                    if (_selectedSlot == 0)
                    {
                        _focusToolbar = true;
                    }
                    else
                    {
                        _selectedSlot--;
                    }
                    Audio.Play(SFX.ui_main_roll_up);
                }
                else if (Input.MenuDown.Pressed || Input.MenuDown.Repeating)
                {
                    if (_selectedSlot >= pageSize - 1)
                    {
                        _focusToolbar = true;
                    }
                    else
                    {
                        _selectedSlot++;
                    }
                    Audio.Play(SFX.ui_main_roll_down);
                }
                else if (Input.MenuConfirm.Pressed)
                {
                    HandleSlotConfirm(pages, pageSize);
                }
                else if (Input.MenuCancel.Pressed || Input.ESC.Pressed)
                {
                    if (!string.IsNullOrEmpty(_pendingCreatedEmote))
                    {
                        _pendingCreatedEmote = null;
                        ShowToast("Creación cancelada.");
                        Audio.Play(SFX.ui_main_button_back);
                    }
                    else if (_pickedPage >= 0)
                    {
                        _pickedPage = -1;
                        _pickedSlot = -1;
                        Audio.Play(SFX.ui_main_button_back);
                    }
                    else
                    {
                        Audio.Play(SFX.ui_main_button_back);
                        CloseOrganizer();
                    }
                }
            }

            ConsumeAllMenuInputs();
        }

        private void HandleToolbarConfirm(List<List<string>> pages, int pageSize)
        {
            if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                if (_toolbarIndex == 0)
                {
                    if (pages.Count >= NrmEmoteConfig.MaxPages)
                    {
                        ShowToast($"Máximo {NrmEmoteConfig.MaxPages} pestañas alcanzado.");
                        Audio.Play(SFX.ui_main_button_invalid);
                        return;
                    }

                    string placed = _pendingCreatedEmote;
                    List<List<string>> updated = NrmEmoteConfig.AddTab(pages, pageSize);
                    int newPageIdx = updated.Count - 1;
                    updated = NrmEmoteConfig.AddOrSetEmoteInTab(updated, newPageIdx, 0, placed, pageSize);
                    SavePages(updated);
                    _pendingCreatedEmote = null;
                    _currentPage = newPageIdx;
                    _selectedSlot = 0;
                    _focusToolbar = false;
                    ShowToast($"Añadido en nueva Pestaña {newPageIdx + 1}: {NrmEmoteConfig.FormatEmoteDisplayName(placed)}");
                    Audio.Play(SFX.ui_main_button_toggle_on);
                }
                else
                {
                    _pendingCreatedEmote = null;
                    _focusToolbar = false;
                    ShowToast("Creación cancelada.");
                    Audio.Play(SFX.ui_main_button_back);
                }
                return;
            }

            if (_pickedPage >= 0)
            {
                if (_toolbarIndex == 1 && NrmEmoteConfig.IsTextEmote(pages[_pickedPage][_pickedSlot]))
                {
                    string existing = pages[_pickedPage][_pickedSlot];
                    int editP = _pickedPage;
                    int editS = _pickedSlot;
                    _pickedPage = -1;
                    _pickedSlot = -1;
                    _focusToolbar = false;
                    OpenTextCreatorMode(-1, editP, editS, existing);
                    Audio.Play(SFX.ui_main_button_select);
                    return;
                }

                string removed = pages[_pickedPage][_pickedSlot];
                List<List<string>> updated = NrmEmoteConfig.RemoveEmoteFromTab(pages, _pickedPage, _pickedSlot, pageSize);
                SavePages(updated);
                _currentPage = Math.Clamp(_pickedPage, 0, Math.Max(0, updated.Count - 1));
                _selectedSlot = Math.Clamp(_pickedSlot, 0, pageSize - 1);
                _pickedPage = -1;
                _pickedSlot = -1;
                _focusToolbar = false;
                ShowToast($"Quitado: {NrmEmoteConfig.FormatEmoteDisplayName(removed)}");
                Audio.Play(SFX.ui_main_button_toggle_off);
                return;
            }

            switch (_toolbarIndex)
            {
                case 0:
                    OpenCatalogMode(-1);
                    Audio.Play(SFX.ui_main_button_select);
                    break;

                case 1:
                    OpenTextCreatorMode(-1, -1, -1, null);
                    Audio.Play(SFX.ui_main_button_select);
                    break;

                case 2:
                {
                    if (pages.Count >= NrmEmoteConfig.MaxPages)
                    {
                        ShowToast($"Máximo {NrmEmoteConfig.MaxPages} pestañas alcanzado.");
                        Audio.Play(SFX.ui_main_button_invalid);
                        return;
                    }

                    List<List<string>> updated = NrmEmoteConfig.AddTab(pages, pageSize);
                    SavePages(updated);
                    _currentPage = updated.Count - 1;
                    _selectedSlot = 0;
                    _focusToolbar = false;
                    ShowToast($"Nueva Pestaña {updated.Count} creada.");
                    Audio.Play(SFX.ui_main_button_toggle_on);
                    break;
                }

                case 3:
                {
                    bool hadOnlyOne = pages.Count <= 1;
                    int removedPage = _currentPage + 1;
                    List<List<string>> updated = NrmEmoteConfig.RemoveTab(pages, _currentPage, pageSize);
                    SavePages(updated);
                    _currentPage = Math.Clamp(_currentPage, 0, Math.Max(0, updated.Count - 1));
                    _selectedSlot = 0;
                    ShowToast(hadOnlyOne ? "Pestaña 1 vaciada." : $"Pestaña {removedPage} eliminada.");
                    Audio.Play(SFX.ui_main_button_toggle_off);
                    break;
                }

                case 4:
                {
                    List<List<string>> updated = NrmEmoteConfig.ClearTab(pages, _currentPage, pageSize);
                    SavePages(updated);
                    _selectedSlot = 0;
                    ShowToast($"Pestaña {_currentPage + 1} vaciada.");
                    Audio.Play(SFX.ui_main_button_toggle_off);
                    break;
                }
            }
        }

        private void HandleSlotConfirm(List<List<string>> pages, int pageSize)
        {
            List<string> curTab = pages[_currentPage];

            if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                string placed = _pendingCreatedEmote;
                int targetSlot = _selectedSlot < curTab.Count ? _selectedSlot : curTab.Count;
                List<List<string>> updated = NrmEmoteConfig.AddOrSetEmoteInTab(pages, _currentPage, _selectedSlot, placed, pageSize);
                SavePages(updated);
                _pendingCreatedEmote = null;
                _currentPage = Math.Clamp(_currentPage, 0, Math.Max(0, updated.Count - 1));
                _selectedSlot = Math.Clamp(targetSlot, 0, pageSize - 1);
                ShowToast($"Añadido a Pestaña {_currentPage + 1}: {NrmEmoteConfig.FormatEmoteDisplayName(placed)}");
                Audio.Play(SFX.ui_main_button_toggle_on);
                return;
            }

            if (_pickedPage < 0)
            {
                if (_selectedSlot < curTab.Count)
                {
                    _pickedPage = _currentPage;
                    _pickedSlot = _selectedSlot;
                    Audio.Play(SFX.ui_main_button_select);
                }
                else
                {
                    OpenCatalogMode(_selectedSlot);
                    Audio.Play(SFX.ui_main_button_select);
                }
                return;
            }

            List<List<string>> moved = NrmEmoteConfig.MoveOrSwapAcrossTabs(
                pages, _pickedPage, _pickedSlot, _currentPage, _selectedSlot, pageSize,
                out int landedPage, out int landedSlot);
            SavePages(moved);
            _pickedPage = -1;
            _pickedSlot = -1;
            _currentPage = Math.Clamp(landedPage, 0, Math.Max(0, moved.Count - 1));
            _selectedSlot = Math.Clamp(landedSlot, 0, pageSize - 1);
            Audio.Play(SFX.ui_main_button_select);
        }

        private void OpenCatalogMode(int preferredSlot)
        {
            _inCatalogMode = true;
            _focusToolbar = false;
            _catalogPreferredSlot = preferredSlot;
            List<string> items = GetCurrentCatalogItems(LoadEditablePages(GetActivePageSize()));
            _catalogSelectedIndex = items.Count > 0 ? Math.Clamp(_catalogSelectedIndex, 0, items.Count - 1) : 0;
            ClampCatalogScroll(items.Count);
        }

        private void UpdateCatalogMode(List<List<string>> pages, int pageSize, bool tabPressed)
        {
            List<string> items = GetCurrentCatalogItems(pages);
            int catCount = GetCatalogTabCount();

            if (tabPressed || Input.MenuCancel.Pressed || Input.ESC.Pressed)
            {
                _inCatalogMode = false;
                _catalogPreferredSlot = -1;
                Audio.Play(SFX.ui_main_button_back);
                return;
            }

            if (Input.MenuLeft.Pressed)
            {
                _catalogCategoryIndex = (_catalogCategoryIndex - 1 + catCount) % catCount;
                _catalogSelectedIndex = 0;
                _catalogScrollOffset = 0;
                Audio.Play(SFX.ui_main_button_toggle_off);
                return;
            }

            if (Input.MenuRight.Pressed)
            {
                _catalogCategoryIndex = (_catalogCategoryIndex + 1) % catCount;
                _catalogSelectedIndex = 0;
                _catalogScrollOffset = 0;
                Audio.Play(SFX.ui_main_button_toggle_on);
                return;
            }

            if (items.Count == 0)
            {
                _catalogSelectedIndex = 0;
                _catalogScrollOffset = 0;
                return;
            }

            _catalogSelectedIndex = Math.Clamp(_catalogSelectedIndex, 0, items.Count - 1);

            if (Input.MenuUp.Pressed || Input.MenuUp.Repeating)
            {
                _catalogSelectedIndex = (_catalogSelectedIndex - 1 + items.Count) % items.Count;
                ClampCatalogScroll(items.Count);
                Audio.Play(SFX.ui_main_roll_up);
            }
            else if (Input.MenuDown.Pressed || Input.MenuDown.Repeating)
            {
                _catalogSelectedIndex = (_catalogSelectedIndex + 1) % items.Count;
                ClampCatalogScroll(items.Count);
                Audio.Play(SFX.ui_main_roll_down);
            }
            else if (Input.MenuConfirm.Pressed)
            {
                string chosen = items[_catalogSelectedIndex];
                if (chosen == "__PRESET_STARTER_8__")
                {
                    var starterPages = new List<List<string>> { new List<string>(NrmEmoteConfig.StarterEmotes) };
                    SavePages(starterPages);
                    _currentPage = 0;
                    _selectedSlot = 0;
                    ShowToast("Rueda reiniciada a 1 pestaña con 8 emotes base.");
                    Audio.Play(SFX.ui_main_button_toggle_on);
                    return;
                }

                List<string> curTab = pages[_currentPage];
                bool alreadyInThisTab = curTab.Exists(x => string.Equals(NrmEmoteConfig.RepairUnsafeEmote(x), chosen, StringComparison.Ordinal));
                if (!alreadyInThisTab && curTab.Count >= pageSize)
                {
                    ShowToast($"Pestaña {_currentPage + 1} llena ({pageSize}/{pageSize}): quita uno o crea + Pestaña.");
                    Audio.Play(SFX.ui_main_button_invalid);
                    return;
                }

                List<List<string>> updated = NrmEmoteConfig.ToggleEmoteInTab(
                    pages, _currentPage, chosen, pageSize, _catalogPreferredSlot, out bool added);
                SavePages(updated);
                _catalogPreferredSlot = -1;
                ShowToast(added
                    ? $"Añadido a Pestaña {_currentPage + 1}: {NrmEmoteConfig.FormatEmoteDisplayName(chosen)}"
                    : $"Quitado de Pestaña {_currentPage + 1}: {NrmEmoteConfig.FormatEmoteDisplayName(chosen)}");
                Audio.Play(added ? SFX.ui_main_button_toggle_on : SFX.ui_main_button_toggle_off);
            }
        }

        private void ClampCatalogScroll(int itemCount)
        {
            if (itemCount <= CatalogVisibleRows)
            {
                _catalogScrollOffset = 0;
                return;
            }

            if (_catalogSelectedIndex < _catalogScrollOffset)
            {
                _catalogScrollOffset = _catalogSelectedIndex;
            }
            else if (_catalogSelectedIndex >= _catalogScrollOffset + CatalogVisibleRows)
            {
                _catalogScrollOffset = _catalogSelectedIndex - CatalogVisibleRows + 1;
            }

            _catalogScrollOffset = Math.Clamp(_catalogScrollOffset, 0, Math.Max(0, itemCount - CatalogVisibleRows));
        }

        private static int GetCatalogTabCount()
        {
            // 0 = Todos, 1..N = CatalogCategories, N+1 = Propios/Presets
            return NrmEmoteConfig.CatalogCategories.Length + 2;
        }

        private static string GetCatalogCategoryName(int index)
        {
            if (index == 0)
            {
                return "Todos";
            }

            int catIdx = index - 1;
            if (catIdx >= 0 && catIdx < NrmEmoteConfig.CatalogCategories.Length)
            {
                return NrmEmoteConfig.CatalogCategories[catIdx].Name;
            }

            return "Propios";
        }

        private List<string> GetCurrentCatalogItems(List<List<string>> pages)
        {
            var items = new List<string>();
            if (_catalogCategoryIndex == 0)
            {
                items.Add("__PRESET_STARTER_8__");
                items.AddRange(NrmEmoteConfig.DefaultEmotes);
                AddCustomWheelEmotes(items, pages);
                return items;
            }

            int catIdx = _catalogCategoryIndex - 1;
            if (catIdx >= 0 && catIdx < NrmEmoteConfig.CatalogCategories.Length)
            {
                items.AddRange(NrmEmoteConfig.CatalogCategories[catIdx].Emotes);
                return items;
            }

            // "Propios": emotes personalizados actuales del usuario no listados en DefaultEmotes
            items.Add("__PRESET_STARTER_8__");
            AddCustomWheelEmotes(items, pages);
            return items;
        }

        private static void AddCustomWheelEmotes(List<string> dest, List<List<string>> pages)
        {
            var known = new HashSet<string>(NrmEmoteConfig.DefaultEmotes, StringComparer.Ordinal);
            var seen = new HashSet<string>(dest, StringComparer.Ordinal);
            for (int p = 0; p < pages.Count; p++)
            {
                List<string> tab = pages[p];
                for (int i = 0; i < tab.Count; i++)
                {
                    string clean = NrmEmoteConfig.RepairUnsafeEmote(tab[i]);
                    if (!string.IsNullOrEmpty(clean) && !known.Contains(clean) && seen.Add(clean))
                    {
                        dest.Add(clean);
                    }
                }
            }
        }

        private void OpenTextCreatorMode(int preferredSlot, int editPage, int editSlot, string existingEmote)
        {
            _inCatalogMode = false;
            _inTextCreatorMode = true;
            _focusToolbar = false;
            _textCreatorPreferredSlot = preferredSlot;
            _textCreatorEditPage = editPage;
            _textCreatorEditSlot = editSlot;

            if (!string.IsNullOrWhiteSpace(existingEmote))
            {
                if (NrmEmoteConfig.TryParseColoredTextEmote(existingEmote, out string plainText, out _, out string hex))
                {
                    _textCreatorBuffer = plainText;
                    _textCreatorColorIndex = FindColorPaletteIndex(hex);
                }
                else
                {
                    _textCreatorBuffer = existingEmote.Trim();
                    _textCreatorColorIndex = 0;
                }
            }
            else
            {
                _textCreatorBuffer = string.Empty;
                _textCreatorColorIndex = 0;
            }

            if (!_textInputSubscribed)
            {
                TextInput.OnInput += OnTextCreatorInput;
                _textInputSubscribed = true;
            }
        }

        private void CloseTextCreatorMode()
        {
            _inTextCreatorMode = false;
            _textCreatorEditPage = -1;
            _textCreatorEditSlot = -1;
            _textCreatorPreferredSlot = -1;
            UnsubscribeTextInput();
            _inputDelay = 0.12f;
        }

        private void UnsubscribeTextInput()
        {
            if (_textInputSubscribed)
            {
                TextInput.OnInput -= OnTextCreatorInput;
                _textInputSubscribed = false;
            }
        }

        private void OnTextCreatorInput(char c)
        {
            if (!_inTextCreatorMode)
            {
                return;
            }

            if (c == '\b')
            {
                if (_textCreatorBuffer.Length > 0)
                {
                    _textCreatorBuffer = _textCreatorBuffer.Substring(0, _textCreatorBuffer.Length - 1);
                    Audio.Play(SFX.ui_main_roll_up);
                }
                return;
            }

            if (c == '\r' || c == '\n' || c == '\t' || char.IsControl(c))
            {
                return;
            }

            if (_textCreatorBuffer.Length < NrmEmoteConfig.MaxCustomTextEmoteLength)
            {
                _textCreatorBuffer += c;
                Audio.Play(SFX.ui_main_button_lowkey);
            }
        }

        private void UpdateTextCreatorMode(List<List<string>> pages, int pageSize, MInput.KeyboardData kb)
        {
            int paletteLen = NrmEmoteConfig.TextColorPalette.Length;
            _textCreatorColorIndex = Math.Clamp(_textCreatorColorIndex, 0, Math.Max(0, paletteLen - 1));

            if (kb == null)
            {
                return;
            }

            if (kb.Pressed(Keys.Escape))
            {
                CloseTextCreatorMode();
                Audio.Play(SFX.ui_main_button_back);
                return;
            }

            if ((kb.Check(Keys.LeftControl) || kb.Check(Keys.RightControl)) && kb.Pressed(Keys.V))
            {
                string clip = NrmEmoteConfig.SanitizeCustomTextEmote(TextInput.GetClipboardText());
                if (!string.IsNullOrEmpty(clip))
                {
                    string combined = NrmEmoteConfig.SanitizeCustomTextEmote(_textCreatorBuffer + clip);
                    _textCreatorBuffer = combined;
                }
            }

            if (kb.Pressed(Keys.Left))
            {
                _textCreatorColorIndex = (_textCreatorColorIndex - 1 + paletteLen) % paletteLen;
                Audio.Play(SFX.ui_main_roll_up);
            }
            else if (kb.Pressed(Keys.Right))
            {
                _textCreatorColorIndex = (_textCreatorColorIndex + 1) % paletteLen;
                Audio.Play(SFX.ui_main_roll_down);
            }
            else if (kb.Pressed(Keys.Up))
            {
                _textCreatorColorIndex = (_textCreatorColorIndex - 8 + paletteLen) % paletteLen;
                Audio.Play(SFX.ui_main_roll_up);
            }
            else if (kb.Pressed(Keys.Down))
            {
                _textCreatorColorIndex = (_textCreatorColorIndex + 8) % paletteLen;
                Audio.Play(SFX.ui_main_roll_down);
            }
            else if (kb.Pressed(Keys.Enter))
            {
                string hex = NrmEmoteConfig.TextColorPalette[_textCreatorColorIndex].Hex;
                string encoded = NrmEmoteConfig.FormatColoredTextEmote(_textCreatorBuffer, hex);
                if (string.IsNullOrEmpty(encoded))
                {
                    ShowToast("MODOPTIONS_NRM_ORG_TEXT_EMPTY".DialogCleanOrNull() ?? "Escribe el texto del emote primero.");
                    Audio.Play(SFX.ui_main_button_invalid);
                    return;
                }

                if (_textCreatorEditPage >= 0 &&
                    _textCreatorEditPage < pages.Count &&
                    _textCreatorEditSlot >= 0 &&
                    _textCreatorEditSlot < pages[_textCreatorEditPage].Count)
                {
                    int editP = _textCreatorEditPage;
                    int editS = _textCreatorEditSlot;
                    List<List<string>> updated = NrmEmoteConfig.AddOrSetEmoteInTab(pages, editP, editS, encoded, pageSize);
                    SavePages(updated);
                    _currentPage = Math.Clamp(editP, 0, Math.Max(0, updated.Count - 1));
                    _selectedSlot = Math.Clamp(editS, 0, pageSize - 1);
                    CloseTextCreatorMode();
                    ShowToast($"Emote actualizado: {NrmEmoteConfig.FormatEmoteDisplayName(encoded)}");
                    Audio.Play(SFX.ui_main_button_toggle_on);
                    return;
                }

                _pendingCreatedEmote = encoded;
                _focusToolbar = false;
                List<string> curTab = pages[_currentPage];
                _selectedSlot = curTab.Count < pageSize ? curTab.Count : 0;
                CloseTextCreatorMode();
                ShowToast($"Creado: {NrmEmoteConfig.FormatEmoteDisplayName(encoded)} — elige pestaña y ranura");
                Audio.Play(SFX.ui_main_button_select);
            }
        }

        private static int FindColorPaletteIndex(string hex)
        {
            for (int i = 0; i < NrmEmoteConfig.TextColorPalette.Length; i++)
            {
                if (string.Equals(NrmEmoteConfig.TextColorPalette[i].Hex, hex, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }

        public override void Render()
        {
            base.Render();

            int pageSize = GetActivePageSize();
            List<List<string>> pages = LoadEditablePages(pageSize);
            int totalPages = Math.Max(1, pages.Count);
            int currentPage = Math.Clamp(_currentPage, 0, totalPages - 1);

            Draw.Rect(-10f, -10f, 1940f, 1100f, Color.Black * 0.90f);

            string title = "MODOPTIONS_NRM_ORG_TITLE".DialogCleanOrNull() ?? "EDITOR DE RUEDA Y PESTAÑAS";
            ActiveFont.DrawOutline(title, new Vector2(960f, 44f), new Vector2(0.5f, 0.5f), Vector2.One * 1.0f, Color.White, 2f, Color.Black);

            RenderTabBar(pages, totalPages, currentPage);
            RenderWheelPreview(pages[currentPage], totalPages, currentPage, pageSize);

            if (_inCatalogMode)
            {
                RenderCatalogPicker(pages, currentPage, pageSize);
            }
            else
            {
                RenderToolbar(pages, currentPage, totalPages);
                RenderSlotCards(pages, currentPage, pageSize);
            }

            if (_inTextCreatorMode)
            {
                RenderTextCreatorModal();
            }
            else
            {
                RenderCarryingOrToastBanner(pages, pageSize);
            }

            RenderFooterHelp();
        }

        public override void Removed(Scene scene)
        {
            RestoreParentAndHud();
            base.Removed(scene);
        }

        public override void SceneEnd(Scene scene)
        {
            RestoreParentAndHud();
            base.SceneEnd(scene);
        }

        public static void ComputeVisibleTabWindow(
            int totalPages,
            int currentPage,
            int maxVisible,
            out int startPage,
            out int endPage)
        {
            if (totalPages <= 0)
            {
                startPage = 0;
                endPage = -1;
                return;
            }

            int clampedMax = Math.Max(1, maxVisible);
            int clampedCurrent = Math.Clamp(currentPage, 0, totalPages - 1);

            if (totalPages <= clampedMax)
            {
                startPage = 0;
                endPage = totalPages - 1;
                return;
            }

            int half = clampedMax / 2;
            startPage = Math.Clamp(clampedCurrent - half, 0, totalPages - clampedMax);
            endPage = startPage + clampedMax - 1;
        }

        private void RenderTabBar(List<List<string>> pages, int totalPages, int currentPage)
        {
            string tabPrefix = "MODOPTIONS_NRM_ORG_TAB".DialogCleanOrNull() ?? "Pestaña";
            const float pillWidth = 186f;
            const float pillHeight = 42f;
            const float gap = 14f;
            const float y = 86f;

            ComputeVisibleTabWindow(totalPages, currentPage, MaxVisibleTabs, out int windowStart, out int windowEnd);
            int visibleCount = Math.Max(1, (windowEnd - windowStart) + 1);

            float totalWidth = (visibleCount * pillWidth) + ((visibleCount - 1) * gap);
            float startX = 960f - (totalWidth * 0.5f);

            string leftArrow = windowStart > 0 ? "< ..." : "<";
            string rightArrow = windowEnd < totalPages - 1 ? "... >" : ">";

            ActiveFont.DrawOutline(leftArrow, new Vector2(startX - 36f, y + pillHeight * 0.5f), new Vector2(1f, 0.5f), Vector2.One * 0.58f, Color.LightGray, 2f, Color.Black);
            ActiveFont.DrawOutline(rightArrow, new Vector2(startX + totalWidth + 36f, y + pillHeight * 0.5f), new Vector2(0f, 0.5f), Vector2.One * 0.58f, Color.LightGray, 2f, Color.Black);

            for (int p = windowStart; p <= windowEnd; p++)
            {
                int visualIndex = p - windowStart;
                float x = startX + visualIndex * (pillWidth + gap);
                bool isCurrent = p == currentPage;
                bool hasPicked = p == _pickedPage;
                int count = pages[p].Count;

                Color fill = isCurrent ? AccentGreen * 0.22f : Color.White * 0.08f;
                Color border = isCurrent ? AccentGreen : (hasPicked ? Color.Gold * 0.85f : Color.White * 0.25f);
                Color textColor = isCurrent ? AccentGreen : (hasPicked ? Color.Gold : Color.LightGray);

                Draw.Rect(x, y, pillWidth, pillHeight, fill);
                Draw.HollowRect(x, y, pillWidth, pillHeight, border);

                ActiveFont.DrawOutline(
                    $"{tabPrefix} {p + 1} ({count})",
                    new Vector2(x + pillWidth * 0.5f, y + pillHeight * 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.46f,
                    textColor,
                    2f,
                    Color.Black);
            }
        }

        private void RenderWheelPreview(List<string> tabEmotes, int totalPages, int currentPage, int pageSize)
        {
            Vector2 center = new Vector2(455f, 545f);
            int pageCount = Math.Min(pageSize, tabEmotes.Count);

            float wheelScale = pageCount > 12 ? 2.18f : (pageCount > 8 ? 2.08f : 1.98f);
            float ringFactor = pageCount > 8 ? 0.78f : 0.75f;
            float iconBaseSize = pageCount > 12 ? 42f : (pageCount > 8 ? 52f : 64f);
            float radius = (_wheelBg != null ? _wheelBg.Width : 256f) * 0.5f * ringFactor * wheelScale;

            if (_wheelBg != null)
            {
                _wheelBg.DrawCentered(center, Color.White * 0.94f, Vector2.One * wheelScale);
            }

            if (!_inCatalogMode && !_focusToolbar && _wheelIndicator != null && _selectedSlot >= 0 && pageCount > 0)
            {
                int indicatorDivisor = Math.Max(1, _selectedSlot < pageCount ? pageCount : pageSize);
                float angle = (float)_selectedSlot / indicatorDivisor * 2f * MathF.PI;
                _wheelIndicator.DrawCentered(center, Color.White, Vector2.One * wheelScale, angle);
            }

            int drawSlots = Math.Max(pageCount, 1);
            for (int slot = 0; slot < pageCount; slot++)
            {
                if (_wheelLine != null && drawSlots > 1)
                {
                    float lineAngle = (slot + 0.5f) / drawSlots * 2f * MathF.PI;
                    _wheelLine.DrawCentered(center, Color.White * 0.75f, Vector2.One * wheelScale, lineAngle);
                }

                string emote = tabEmotes[slot];
                float itemAngle = (float)slot / drawSlots * 2f * MathF.PI;
                Vector2 itemPos = center + new Vector2(MathF.Cos(itemAngle), MathF.Sin(itemAngle)) * radius;

                bool isSelected = !_inCatalogMode && !_focusToolbar && slot == _selectedSlot;
                bool isPicked = currentPage == _pickedPage && slot == _pickedSlot;
                float pulseScale = isSelected ? (1.16f + MathF.Sin(_animTime * 4f) * 0.05f) : 1f;
                Color tint = isPicked ? Color.Gold : (isSelected ? Color.White : Color.White * 0.85f);

                DrawEmotePreview(
                    emote,
                    itemPos,
                    iconBaseSize * pulseScale,
                    (isSelected || isPicked) ? _animTime : 0f,
                    tint);
            }

            if (pageCount == 0)
            {
                ActiveFont.DrawOutline(
                    "MODOPTIONS_NRM_ORG_EMPTY_WHEEL".DialogCleanOrNull() ?? "Pestaña vacía",
                    center + new Vector2(0f, -26f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.52f,
                    Color.LightGray * 0.85f,
                    2f,
                    Color.Black);
            }

            string pageText = $"{currentPage + 1}/{totalPages}";
            CelesteNetClientFont.DrawOutline(
                pageText,
                center,
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.44f,
                Color.White * 0.9f,
                2f,
                Color.Black);
        }

        private void RenderToolbar(List<List<string>> pages, int currentPage, int totalPages)
        {
            const float panelX = 910f;
            const float toolbarY = 160f;
            const float barWidth = 900f;
            const float barHeight = 46f;

            if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                const float halfGap = 12f;
                float halfW = (barWidth - halfGap) * 0.5f;
                string[] pendingLabels = { "+ Pestaña nueva y añadir", "Cancelar nuevo emote" };
                Color[] pendingColors = { AccentCyan, AccentRed };
                for (int i = 0; i < 2; i++)
                {
                    float bx = panelX + i * (halfW + halfGap);
                    bool sel = _focusToolbar && _toolbarIndex == i;
                    Color col = pendingColors[i];
                    Draw.Rect(bx, toolbarY, halfW, barHeight, sel ? col * 0.28f : col * 0.10f);
                    Draw.HollowRect(bx, toolbarY, halfW, barHeight, sel ? col : col * 0.50f);
                    ActiveFont.DrawOutline(
                        pendingLabels[i],
                        new Vector2(bx + halfW * 0.5f, toolbarY + barHeight * 0.5f),
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * 0.44f,
                        sel ? Color.White : col,
                        2f,
                        Color.Black);
                }
                return;
            }

            if (_pickedPage >= 0 && _pickedPage < pages.Count && _pickedSlot >= 0 && _pickedSlot < pages[_pickedPage].Count)
            {
                bool pickedIsText = NrmEmoteConfig.IsTextEmote(pages[_pickedPage][_pickedSlot]);
                if (!pickedIsText)
                {
                    Color fill = _focusToolbar ? AccentRed * 0.30f : AccentRed * 0.14f;
                    Color border = _focusToolbar ? AccentRed : AccentRed * 0.55f;
                    Draw.Rect(panelX, toolbarY, barWidth, barHeight, fill);
                    Draw.HollowRect(panelX, toolbarY, barWidth, barHeight, border);
                    ActiveFont.DrawOutline(
                        _focusToolbar ? "[Confirmar] Quitar emote seleccionado de esta pestaña" : "Arriba o Supr: quitar emote seleccionado",
                        new Vector2(panelX + barWidth * 0.5f, toolbarY + barHeight * 0.5f),
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * 0.46f,
                        _focusToolbar ? Color.White : AccentRed,
                        2f,
                        Color.Black);
                    return;
                }

                const float halfGap = 12f;
                float halfW = (barWidth - halfGap) * 0.5f;
                string[] pickLabels = { "Quitar emote", "Editar texto / color" };
                Color[] pickColors = { AccentRed, AccentYellow };
                for (int i = 0; i < 2; i++)
                {
                    float bx = panelX + i * (halfW + halfGap);
                    bool sel = _focusToolbar && _toolbarIndex == i;
                    Color col = pickColors[i];
                    Draw.Rect(bx, toolbarY, halfW, barHeight, sel ? col * 0.28f : col * 0.10f);
                    Draw.HollowRect(bx, toolbarY, halfW, barHeight, sel ? col : col * 0.50f);
                    ActiveFont.DrawOutline(
                        pickLabels[i],
                        new Vector2(bx + halfW * 0.5f, toolbarY + barHeight * 0.5f),
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * 0.44f,
                        sel ? Color.White : col,
                        2f,
                        Color.Black);
                }
                return;
            }

            string[] labels =
            {
                "+ Catálogo",
                "+ Texto",
                "+ Pestaña",
                "- Pestaña",
                "Vaciar tab"
            };
            Color[] colors =
            {
                AccentGreen,
                AccentYellow,
                AccentCyan,
                AccentRed,
                Color.Orange
            };

            const float gap = 12f;
            float btnWidth = (barWidth - (ToolbarButtonCount - 1) * gap) / ToolbarButtonCount;

            for (int i = 0; i < ToolbarButtonCount; i++)
            {
                float bx = panelX + i * (btnWidth + gap);
                bool selected = _focusToolbar && _toolbarIndex == i;
                Color col = colors[i];
                Draw.Rect(bx, toolbarY, btnWidth, barHeight, selected ? col * 0.28f : Color.White * 0.06f);
                Draw.HollowRect(bx, toolbarY, btnWidth, barHeight, selected ? col : col * 0.42f);
                ActiveFont.DrawOutline(
                    labels[i],
                    new Vector2(bx + btnWidth * 0.5f, toolbarY + barHeight * 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.45f,
                    selected ? Color.White : col,
                    2f,
                    Color.Black);
            }
        }

        private void RenderSlotCards(List<List<string>> pages, int currentPage, int pageSize)
        {
            const float panelX = 910f;
            const float startY = 224f;
            const float cardHeight = 72f;
            const float rowStep = 80f;

            bool twoColumns = pageSize > 8;
            float cardWidth = twoColumns ? 440f : 900f;
            const float colGap = 20f;
            int rowsPerCol = twoColumns ? (pageSize + 1) / 2 : pageSize;

            List<string> curTab = pages[currentPage];

            for (int slot = 0; slot < pageSize; slot++)
            {
                int col = twoColumns ? (slot / rowsPerCol) : 0;
                int row = twoColumns ? (slot % rowsPerCol) : slot;
                float cardX = panelX + col * (cardWidth + colGap);
                float y = startY + (row * rowStep);

                bool hasEmote = slot < curTab.Count;
                bool isSelected = !_focusToolbar && slot == _selectedSlot;
                bool isPicked = hasEmote && currentPage == _pickedPage && slot == _pickedSlot;

                Color cardFill = isPicked
                    ? Color.Gold * 0.22f
                    : (isSelected ? AccentGreen * 0.18f : (hasEmote ? Color.White * 0.06f : Color.White * 0.025f));
                Color cardBorder = isPicked
                    ? Color.Gold
                    : (isSelected ? AccentGreen : (hasEmote ? Color.White * 0.22f : Color.White * 0.12f));

                Draw.Rect(cardX, y, cardWidth, cardHeight, cardFill);
                Draw.HollowRect(cardX, y, cardWidth, cardHeight, cardBorder);

                string dirLabel = FormatSlotLabel(slot, pageSize);
                Color dirColor = isPicked ? Color.Gold : (isSelected ? AccentYellow : (hasEmote ? Color.White : Color.Gray * 0.7f));
                ActiveFont.DrawOutline(
                    dirLabel,
                    new Vector2(cardX + (twoColumns ? 14f : 20f), y + cardHeight * 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.One * (twoColumns ? 0.42f : 0.50f),
                    dirColor,
                    2f,
                    Color.Black);

                float boxSize = twoColumns ? 50f : 56f;
                float boxX = cardX + (twoColumns ? 105f : 185f);
                float boxY = y + (cardHeight - boxSize) * 0.5f;
                Vector2 boxCenter = new Vector2(boxX + boxSize * 0.5f, boxY + boxSize * 0.5f);

                if (hasEmote)
                {
                    string emote = NrmEmoteConfig.RepairUnsafeEmote(curTab[slot]);
                    if (GhostEmote.IsIcon(emote))
                    {
                        Draw.Rect(boxX, boxY, boxSize, boxSize, Color.Black * 0.45f);
                        Draw.HollowRect(boxX, boxY, boxSize, boxSize, isPicked ? Color.Gold * 0.8f : Color.White * 0.2f);
                        DrawEmotePreview(emote, boxCenter, twoColumns ? 44f : 48f, (isSelected || isPicked) ? _animTime : 0f, Color.White);
                        if (!twoColumns)
                        {
                            ActiveFont.DrawOutline(
                                NrmEmoteConfig.FormatEmoteDisplayName(emote),
                                new Vector2(boxX + boxSize + 18f, boxCenter.Y),
                                new Vector2(0f, 0.5f),
                                Vector2.One * 0.44f,
                                isSelected ? Color.White : Color.LightGray,
                                2f,
                                Color.Black);
                        }
                    }
                    else
                    {
                        bool isColored = NrmEmoteConfig.TryParseColoredTextEmote(emote, out string displayText, out Color textCol, out _);
                        if (!isColored)
                        {
                            displayText = emote;
                            textCol = Color.White;
                        }

                        Vector2 textSize = CelesteNetClientFont.Measure(displayText);
                        float maxTextWidth = twoColumns ? 185f : 380f;
                        float textScale = textSize.X > 0f ? Math.Min(twoColumns ? 0.34f : 0.38f, maxTextWidth / textSize.X) : 0.34f;
                        if (isColored)
                        {
                            Draw.Rect(boxX - 10f, boxCenter.Y - 6f, 6f, 12f, textCol);
                        }
                        CelesteNetClientFont.DrawOutline(
                            displayText,
                            new Vector2(boxX + 4f, boxCenter.Y),
                            new Vector2(0f, 0.5f),
                            Vector2.One * textScale,
                            isPicked ? Color.Gold : textCol,
                            2f,
                            Color.Black);
                    }
                }
                else
                {
                    Draw.Rect(boxX, boxY, boxSize, boxSize, Color.Black * 0.30f);
                    Draw.HollowRect(boxX, boxY, boxSize, boxSize, isSelected ? AccentCyan : Color.White * 0.16f);
                    ActiveFont.DrawOutline(
                        !string.IsNullOrEmpty(_pendingCreatedEmote) ? "(Colocar aquí)" : (_pickedPage >= 0 ? "(Vacío)" : "+ Añadir"),
                        new Vector2(boxX + boxSize + 14f, boxCenter.Y),
                        new Vector2(0f, 0.5f),
                        Vector2.One * (twoColumns ? 0.38f : 0.44f),
                        isSelected ? AccentCyan : Color.Gray * 0.75f,
                        2f,
                        Color.Black);
                }

                string hintText = string.Empty;
                Color hintColor = Color.LightGray;
                if (isPicked)
                {
                    hintText = twoColumns ? "[MOV]" : "[MOVIENDO]";
                    hintColor = Color.Gold;
                }
                else if (isSelected)
                {
                    if (!string.IsNullOrEmpty(_pendingCreatedEmote))
                    {
                        hintText = hasEmote
                            ? (twoColumns ? "Reemplazar" : "Confirmar: reemplazar aquí")
                            : (twoColumns ? "Colocar" : "Confirmar: añadir aquí");
                        hintColor = AccentYellow;
                    }
                    else if (_pickedPage < 0 && hasEmote)
                    {
                        bool isTextSlot = NrmEmoteConfig.IsTextEmote(curTab[slot]);
                        hintText = isTextSlot
                            ? (twoColumns ? "Mov|C|Supr" : "Mover | C: color | Supr")
                            : (twoColumns ? "Mover|Supr" : "Mover | Supr: quitar");
                        hintColor = AccentGreen;
                    }
                    else if (_pickedPage < 0)
                    {
                        hintText = twoColumns ? "Catálogo" : "Confirmar: elegir emote";
                        hintColor = AccentCyan;
                    }
                    else if (hasEmote)
                    {
                        hintText = twoColumns ? "Cambiar" : "Confirmar: intercambiar";
                        hintColor = AccentYellow;
                    }
                    else
                    {
                        hintText = twoColumns ? "Colocar" : "Confirmar: colocar aquí";
                        hintColor = AccentGreen;
                    }
                }

                if (!string.IsNullOrEmpty(hintText))
                {
                    ActiveFont.DrawOutline(
                        hintText,
                        new Vector2(cardX + cardWidth - (twoColumns ? 12f : 20f), y + cardHeight * 0.5f),
                        new Vector2(1f, 0.5f),
                        Vector2.One * (twoColumns ? 0.36f : 0.42f),
                        hintColor,
                        2f,
                        Color.Black);
                }
            }
        }

        private void RenderCatalogPicker(List<List<string>> pages, int currentPage, int pageSize)
        {
            const float panelX = 910f;
            const float catY = 158f;
            const float listStartY = 222f;
            const float barWidth = 900f;
            const float rowH = 74f;
            const float rowStep = 80f;

            string catName = GetCatalogCategoryName(_catalogCategoryIndex);
            int catCount = GetCatalogTabCount();
            Draw.Rect(panelX, catY, barWidth, 46f, AccentCyan * 0.16f);
            Draw.HollowRect(panelX, catY, barWidth, 46f, AccentCyan * 0.7f);
            ActiveFont.DrawOutline(
                $"<   Categoría ({_catalogCategoryIndex + 1}/{catCount}): {catName}   >",
                new Vector2(panelX + barWidth * 0.5f, catY + 23f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.48f,
                Color.White,
                2f,
                Color.Black);

            List<string> items = GetCurrentCatalogItems(pages);
            List<string> curTab = pages[currentPage];
            if (items.Count == 0)
            {
                ActiveFont.DrawOutline(
                    "No hay emotes propios en esta categoría.",
                    new Vector2(panelX + barWidth * 0.5f, listStartY + 120f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.5f,
                    Color.LightGray,
                    2f,
                    Color.Black);
                return;
            }

            ClampCatalogScroll(items.Count);
            int maxShow = Math.Min(CatalogVisibleRows, items.Count - _catalogScrollOffset);

            for (int r = 0; r < maxShow; r++)
            {
                int idx = _catalogScrollOffset + r;
                string emote = items[idx];
                bool isPreset = emote == "__PRESET_STARTER_8__";
                bool selected = idx == _catalogSelectedIndex;

                float y = listStartY + r * rowStep;
                bool inCurTab = !isPreset && curTab.Exists(x => string.Equals(NrmEmoteConfig.RepairUnsafeEmote(x), emote, StringComparison.Ordinal));
                int foundPage = isPreset ? -1 : NrmEmoteConfig.FindEmoteTabIndex(pages, emote);

                Color fill = selected
                    ? (inCurTab ? AccentGreen * 0.22f : AccentCyan * 0.20f)
                    : (inCurTab ? AccentGreen * 0.08f : Color.White * 0.05f);
                Color border = selected
                    ? (inCurTab ? AccentGreen : AccentCyan)
                    : (inCurTab ? AccentGreen * 0.45f : Color.White * 0.18f);

                Draw.Rect(panelX, y, barWidth, rowH, fill);
                Draw.HollowRect(panelX, y, barWidth, rowH, border);

                if (isPreset)
                {
                    ActiveFont.DrawOutline(
                        "Preset: Reiniciar rueda a 1 pestaña (8 emotes base)",
                        new Vector2(panelX + 24f, y + rowH * 0.5f),
                        new Vector2(0f, 0.5f),
                        Vector2.One * 0.46f,
                        selected ? AccentYellow : Color.LightGray,
                        2f,
                        Color.Black);
                }
                else
                {
                    float iconBox = 54f;
                    float ix = panelX + 18f;
                    float iy = y + (rowH - iconBox) * 0.5f;
                    Vector2 iconCenter = new Vector2(ix + iconBox * 0.5f, iy + iconBox * 0.5f);

                    if (GhostEmote.IsIcon(emote))
                    {
                        Draw.Rect(ix, iy, iconBox, iconBox, Color.Black * 0.45f);
                        Draw.HollowRect(ix, iy, iconBox, iconBox, Color.White * 0.22f);
                        DrawEmotePreview(emote, iconCenter, 46f, selected ? _animTime : 0f, Color.White);
                    }
                    else
                    {
                        Draw.Rect(ix, iy, iconBox, iconBox, Color.Black * 0.45f);
                        DrawEmotePreview(emote, iconCenter, 44f, 0f, Color.White);
                    }

                    ActiveFont.DrawOutline(
                        NrmEmoteConfig.FormatEmoteDisplayName(emote),
                        new Vector2(ix + iconBox + 18f, y + rowH * 0.5f),
                        new Vector2(0f, 0.5f),
                        Vector2.One * 0.46f,
                        selected ? Color.White : Color.LightGray,
                        2f,
                        Color.Black);

                    string badge = inCurTab
                        ? $"[EN PESTAÑA {currentPage + 1}]"
                        : (foundPage >= 0 ? $"[En Pestaña {foundPage + 1}]" : "+ Añadir");
                    Color badgeCol = inCurTab
                        ? AccentGreen
                        : (foundPage >= 0 ? AccentCyan : (selected ? AccentYellow : Color.LightGray * 0.7f));
                    ActiveFont.DrawOutline(
                        badge,
                        new Vector2(panelX + barWidth - 20f, y + rowH * 0.5f),
                        new Vector2(1f, 0.5f),
                        Vector2.One * 0.44f,
                        badgeCol,
                        2f,
                        Color.Black);
                }
            }

            if (items.Count > CatalogVisibleRows)
            {
                ActiveFont.DrawOutline(
                    $"{_catalogSelectedIndex + 1} / {items.Count}",
                    new Vector2(panelX + barWidth - 10f, listStartY + CatalogVisibleRows * rowStep + 6f),
                    new Vector2(1f, 0f),
                    Vector2.One * 0.38f,
                    Color.LightGray * 0.8f,
                    2f,
                    Color.Black);
            }
        }

        private static string FormatSlotLabel(int slot, int pageSize)
        {
            if (pageSize <= 8)
            {
                return slot < SlotDirectionLabels.Length ? SlotDirectionLabels[slot] : (slot + 1).ToString();
            }

            if (slot == 0) return "#1 Der";
            if (slot == pageSize / 4) return $"#{slot + 1} Abj";
            if (slot == pageSize / 2) return $"#{slot + 1} Izq";
            if (slot == (3 * pageSize) / 4) return $"#{slot + 1} Arr";
            return $"#{slot + 1}";
        }

        private void RenderTextCreatorModal()
        {
            const float modalW = 920f;
            const float modalH = 440f;
            float modalX = (1920f - modalW) * 0.5f;
            float modalY = (1080f - modalH) * 0.5f - 20f;

            Draw.Rect(0f, 0f, 1920f, 1080f, Color.Black * 0.65f);
            Draw.Rect(modalX, modalY, modalW, modalH, new Color(18, 20, 30) * 0.96f);
            Draw.HollowRect(modalX, modalY, modalW, modalH, AccentYellow);

            bool isEdit = _textCreatorEditPage >= 0;
            string modalTitle = isEdit
                ? ("MODOPTIONS_NRM_ORG_TEXT_EDIT_TITLE".DialogCleanOrNull() ?? "EDITAR EMOTE DE TEXTO Y COLOR")
                : ("MODOPTIONS_NRM_ORG_TEXT_CREATE_TITLE".DialogCleanOrNull() ?? "CREAR EMOTE DE TEXTO CON COLOR");
            ActiveFont.DrawOutline(
                modalTitle,
                new Vector2(modalX + modalW * 0.5f, modalY + 40f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.72f,
                AccentYellow,
                2f,
                Color.Black);

            NrmTextColorOption activeColor = NrmEmoteConfig.TextColorPalette[
                Math.Clamp(_textCreatorColorIndex, 0, NrmEmoteConfig.TextColorPalette.Length - 1)];

            // Input box + live colored preview
            float inputX = modalX + 48f;
            float inputY = modalY + 90f;
            float inputW = modalW - 96f;
            float inputH = 82f;
            Draw.Rect(inputX, inputY, inputW, inputH, Color.Black * 0.70f);
            Draw.HollowRect(inputX, inputY, inputW, inputH, activeColor.Color);

            string caret = (_animTime % 1.0f) < 0.55f ? "|" : string.Empty;
            string previewText = string.IsNullOrEmpty(_textCreatorBuffer) ? "Escribe tu texto..." + caret : _textCreatorBuffer + caret;
            Color previewColor = string.IsNullOrEmpty(_textCreatorBuffer) ? Color.Gray * 0.7f : activeColor.Color;

            Vector2 measured = CelesteNetClientFont.Measure(previewText);
            float textScale = measured.X > 0f ? Math.Min(0.62f, (inputW - 44f) / measured.X) : 0.56f;
            CelesteNetClientFont.DrawOutline(
                previewText,
                new Vector2(inputX + inputW * 0.5f, inputY + inputH * 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * textScale,
                previewColor,
                2f,
                Color.Black);

            ActiveFont.DrawOutline(
                $"{_textCreatorBuffer.Length}/{NrmEmoteConfig.MaxCustomTextEmoteLength}",
                new Vector2(inputX + inputW - 14f, inputY + inputH + 8f),
                new Vector2(1f, 0f),
                Vector2.One * 0.34f,
                Color.LightGray * 0.85f,
                1.5f,
                Color.Black);

            // Color palette (2 rows of 8 swatches)
            ActiveFont.DrawOutline(
                $"Color seleccionado: {activeColor.NameEs} (#{activeColor.Hex})",
                new Vector2(inputX, modalY + 204f),
                new Vector2(0f, 0.5f),
                Vector2.One * 0.44f,
                activeColor.Color,
                2f,
                Color.Black);

            const int cols = 8;
            const float swatchSize = 52f;
            const float swatchGapX = 18f;
            const float swatchGapY = 16f;
            float gridTotalW = cols * swatchSize + (cols - 1) * swatchGapX;
            float gridStartX = modalX + (modalW - gridTotalW) * 0.5f;
            float gridStartY = modalY + 236f;

            for (int i = 0; i < NrmEmoteConfig.TextColorPalette.Length; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float sx = gridStartX + col * (swatchSize + swatchGapX);
                float sy = gridStartY + row * (swatchSize + swatchGapY);
                NrmTextColorOption opt = NrmEmoteConfig.TextColorPalette[i];
                bool isSel = i == _textCreatorColorIndex;

                if (isSel)
                {
                    Draw.Rect(sx - 5f, sy - 5f, swatchSize + 10f, swatchSize + 10f, Color.White);
                }
                Draw.Rect(sx, sy, swatchSize, swatchSize, opt.Color);
                Draw.HollowRect(sx, sy, swatchSize, swatchSize, isSel ? Color.Black : Color.White * 0.35f);
            }

            ActiveFont.DrawOutline(
                "Escribe normalmente | Flechas: elegir color | Ctrl+V: pegar | Enter: confirmar | Esc: cancelar",
                new Vector2(modalX + modalW * 0.5f, modalY + modalH - 28f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.38f,
                Color.LightGray,
                1.5f,
                Color.Black);
        }

        private void RenderCarryingOrToastBanner(List<List<string>> pages, int pageSize)
        {
            const float bannerW = 760f;
            const float bannerH = 56f;
            float bannerX = 960f - bannerW * 0.5f;
            const float bannerY = 916f;

            if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                Draw.Rect(bannerX, bannerY, bannerW, bannerH, Color.Black * 0.90f);
                Draw.HollowRect(bannerX, bannerY, bannerW, bannerH, AccentYellow);

                ActiveFont.DrawOutline(
                    "Nuevo emote listo (elige pestaña y ranura):",
                    new Vector2(bannerX + 24f, bannerY + bannerH * 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.One * 0.44f,
                    AccentYellow,
                    2f,
                    Color.Black);

                DrawEmotePreview(
                    _pendingCreatedEmote,
                    new Vector2(bannerX + bannerW - 110f, bannerY + bannerH * 0.5f),
                    44f,
                    _animTime,
                    Color.White);
                return;
            }

            if (_pickedPage >= 0 && _pickedPage < pages.Count && _pickedSlot >= 0 && _pickedSlot < pages[_pickedPage].Count)
            {
                Draw.Rect(bannerX, bannerY, bannerW, bannerH, Color.Black * 0.88f);
                Draw.HollowRect(bannerX, bannerY, bannerW, bannerH, Color.Gold);

                ActiveFont.DrawOutline(
                    $"Moviendo (#{_pickedSlot + 1}, Pestaña {_pickedPage + 1}):",
                    new Vector2(bannerX + 24f, bannerY + bannerH * 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.One * 0.48f,
                    Color.Gold,
                    2f,
                    Color.Black);

                DrawEmotePreview(
                    pages[_pickedPage][_pickedSlot],
                    new Vector2(bannerX + bannerW - 72f, bannerY + bannerH * 0.5f),
                    44f,
                    _animTime,
                    Color.White);
                return;
            }

            if (!string.IsNullOrEmpty(_statusToast))
            {
                Draw.Rect(bannerX, bannerY, bannerW, bannerH, Color.Black * 0.88f);
                Draw.HollowRect(bannerX, bannerY, bannerW, bannerH, AccentCyan);
                ActiveFont.DrawOutline(
                    _statusToast,
                    new Vector2(960f, bannerY + bannerH * 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.46f,
                    AccentCyan,
                    2f,
                    Color.Black);
            }
        }

        private void RenderFooterHelp()
        {
            string helpLine;
            if (_inTextCreatorMode)
            {
                helpLine = "MODOPTIONS_NRM_ORG_HELP_TEXT".DialogCleanOrNull()
                    ?? "Escribe el texto | Flechas: elegir color | Enter: confirmar | Esc: cancelar";
            }
            else if (!string.IsNullOrEmpty(_pendingCreatedEmote))
            {
                helpLine = "MODOPTIONS_NRM_ORG_HELP_PLACE".DialogCleanOrNull()
                    ?? "Izq/Der: pestaña | Arr/Abj: ranura | Arr en barra: + Pestaña nueva | Confirmar: colocar | Cancelar: descartar";
            }
            else if (_inCatalogMode)
            {
                helpLine = "MODOPTIONS_NRM_ORG_HELP_CAT".DialogCleanOrNull()
                    ?? "Arr/Abj: elegir | Izq/Der: categoría | Confirmar: activar/quitar | Tab/Cancelar: volver";
            }
            else if (_pickedPage >= 0)
            {
                helpLine = "MODOPTIONS_NRM_ORG_HELP_2".DialogCleanOrNull()
                    ?? "Elige ranura/pestaña (o Arr para Quitar/Color) | Confirmar: colocar | Cancelar: soltar";
            }
            else
            {
                helpLine = "MODOPTIONS_NRM_ORG_HELP_1".DialogCleanOrNull()
                    ?? "Arr: herramientas (+Texto/+Catálogo) | C: color texto | Supr: quitar | Izq/Der: pestaña | Conf: mover";
            }

            ActiveFont.DrawOutline(
                helpLine,
                new Vector2(960f, 1005f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.46f,
                Color.LightGray,
                2f,
                Color.Black);
        }

        private static void DrawEmotePreview(
            string emote,
            Vector2 position,
            float targetSize,
            float animTime,
            Color tint,
            bool leftAlignedText = false)
        {
            string safeEmote = NrmEmoteConfig.RepairUnsafeEmote(emote);
            if (string.IsNullOrWhiteSpace(safeEmote))
            {
                return;
            }

            if (GhostEmote.IsIcon(safeEmote))
            {
                MTexture icon = GhostEmote.GetIcon(safeEmote, animTime);
                if (icon != null)
                {
                    float maxDim = Math.Max(1f, Math.Max(icon.Width, icon.Height));
                    float scale = targetSize / maxDim;
                    icon.DrawCentered(position, tint, Vector2.One * scale);
                    return;
                }
            }

            bool hasCustomColor = NrmEmoteConfig.TryParseColoredTextEmote(safeEmote, out string plainText, out Color customColor, out _);
            string displayText = hasCustomColor ? plainText : safeEmote;
            Color finalTint = hasCustomColor ? customColor * (tint.A / 255f) : tint;
            if (tint == Color.Gold && hasCustomColor)
            {
                finalTint = Color.Lerp(customColor, Color.Gold, 0.35f);
            }

            Vector2 textSize = CelesteNetClientFont.Measure(displayText);
            float maxTextDim = Math.Max(1f, Math.Max(textSize.X, textSize.Y));
            float textScale = Math.Min(0.44f, targetSize / maxTextDim);
            Vector2 justify = leftAlignedText ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);

            CelesteNetClientFont.DrawOutline(
                displayText,
                position,
                justify,
                Vector2.One * textScale,
                finalTint,
                2f,
                Color.Black);
        }

        private static void ConsumeAllMenuInputs()
        {
            Consume(Input.MenuUp);
            Consume(Input.MenuDown);
            Consume(Input.MenuLeft);
            Consume(Input.MenuRight);
            Consume(Input.MenuConfirm);
            Consume(Input.MenuCancel);
            Consume(Input.ESC);
        }

        private static void Consume(VirtualButton button)
        {
            if (button == null)
            {
                return;
            }

            button.ConsumeBuffer();
            button.ConsumePress();
        }

        private void CloseOrganizer()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            RestoreParentAndHud();
            RemoveSelf();
        }

        private void RestoreParentAndHud()
        {
            UnsubscribeTextInput();

            if (_restoredParent)
            {
                return;
            }

            _restoredParent = true;

            if (_level != null && _oldAllowHudHide.HasValue)
            {
                _level.AllowHudHide = _oldAllowHudHide.Value;
                _oldAllowHudHide = null;
            }

            if (_parentMenu != null)
            {
                _parentMenu.Visible = _parentMenuWasVisible;
                _parentMenu.Focused = true;
            }
        }
    }
}
