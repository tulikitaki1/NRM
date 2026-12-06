using System;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Entities;
using Microsoft.Xna.Framework;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Organizador visual en tiempo real: muestra los iconos/retratos reales de cada emote
    /// en la rueda y en las ranuras de cada pestaña para moverlos o intercambiarlos en caliente.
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
        private int _pickedIndex = -1;
        private float _inputDelay = 0.16f;
        private float _animTime;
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

        public override void Update()
        {
            base.Update();
            _animTime += Engine.RawDeltaTime;

            if (_closing)
            {
                return;
            }

            string[] emotes = NrmModule.Instance?.EmoteConfig?.Emotes ?? Array.Empty<string>();
            int pageSize = GetActivePageSize();
            int totalPages = Math.Max(1, (emotes.Length + pageSize - 1) / pageSize);
            _currentPage = Math.Clamp(_currentPage, 0, totalPages - 1);

            int maxSlot = GetMaxSelectableSlot(emotes.Length, totalPages, _currentPage, pageSize, _pickedIndex >= 0);
            _selectedSlot = Math.Clamp(_selectedSlot, 0, maxSlot);

            if (_inputDelay > 0f)
            {
                _inputDelay -= Engine.RawDeltaTime;
                ConsumeAllMenuInputs();
                return;
            }

            if (Input.MenuLeft.Pressed)
            {
                _currentPage = (_currentPage - 1 + totalPages) % totalPages;
                int newMax = GetMaxSelectableSlot(emotes.Length, totalPages, _currentPage, pageSize, _pickedIndex >= 0);
                _selectedSlot = Math.Clamp(_selectedSlot, 0, newMax);
                Audio.Play(SFX.ui_main_button_toggle_off);
            }
            else if (Input.MenuRight.Pressed)
            {
                _currentPage = (_currentPage + 1) % totalPages;
                int newMax = GetMaxSelectableSlot(emotes.Length, totalPages, _currentPage, pageSize, _pickedIndex >= 0);
                _selectedSlot = Math.Clamp(_selectedSlot, 0, newMax);
                Audio.Play(SFX.ui_main_button_toggle_on);
            }
            else if (Input.MenuUp.Pressed || Input.MenuUp.Repeating)
            {
                int slotCount = maxSlot + 1;
                _selectedSlot = (_selectedSlot - 1 + slotCount) % slotCount;
                Audio.Play(SFX.ui_main_roll_up);
            }
            else if (Input.MenuDown.Pressed || Input.MenuDown.Repeating)
            {
                int slotCount = maxSlot + 1;
                _selectedSlot = (_selectedSlot + 1) % slotCount;
                Audio.Play(SFX.ui_main_roll_down);
            }
            else if (Input.MenuConfirm.Pressed)
            {
                HandleConfirm(emotes, pageSize);
            }
            else if (Input.MenuCancel.Pressed || Input.ESC.Pressed)
            {
                if (_pickedIndex >= 0)
                {
                    _pickedIndex = -1;
                    Audio.Play(SFX.ui_main_button_back);
                }
                else
                {
                    Audio.Play(SFX.ui_main_button_back);
                    CloseOrganizer();
                }
            }

            ConsumeAllMenuInputs();
        }

        public override void Render()
        {
            base.Render();

            string[] emotes = NrmModule.Instance?.EmoteConfig?.Emotes ?? Array.Empty<string>();
            int pageSize = GetActivePageSize();
            int totalPages = Math.Max(1, (emotes.Length + pageSize - 1) / pageSize);
            int currentPage = Math.Clamp(_currentPage, 0, totalPages - 1);

            Draw.Rect(-10f, -10f, 1940f, 1100f, Color.Black * 0.88f);

            string title = "MODOPTIONS_NRM_ORG_TITLE".DialogCleanOrNull() ?? "ORGANIZAR EMOTES";
            ActiveFont.DrawOutline(title, new Vector2(960f, 58f), new Vector2(0.5f, 0.5f), Vector2.One * 1.1f, Color.White, 2f, Color.Black);

            RenderTabBar(totalPages, currentPage, pageSize);
            RenderWheelPreview(emotes, totalPages, currentPage, pageSize);
            RenderSlotCards(emotes, totalPages, currentPage, pageSize);
            RenderCarryingBanner(emotes, pageSize);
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

        private void HandleConfirm(string[] emotes, int pageSize)
        {
            if (emotes.Length == 0)
            {
                Audio.Play(SFX.ui_main_button_invalid);
                return;
            }

            int globalIndex = (_currentPage * pageSize) + _selectedSlot;

            if (_pickedIndex < 0)
            {
                if (globalIndex >= 0 && globalIndex < emotes.Length)
                {
                    _pickedIndex = globalIndex;
                    Audio.Play(SFX.ui_main_button_select);
                }
                else
                {
                    Audio.Play(SFX.ui_main_button_invalid);
                }

                return;
            }

            string[] updated = NrmEmoteConfig.PlaceEmoteAtTarget(emotes, _pickedIndex, globalIndex, out int landedIndex);
            NrmModule.Instance?.ApplyEmotesAndPersist(updated);
            _pickedIndex = -1;

            if (landedIndex >= 0)
            {
                int newTotalPages = Math.Max(1, (updated.Length + pageSize - 1) / pageSize);
                _currentPage = Math.Clamp(landedIndex / pageSize, 0, newTotalPages - 1);
                _selectedSlot = Math.Clamp(landedIndex % pageSize, 0, pageSize - 1);
            }

            Audio.Play(SFX.ui_main_button_select);
        }

        private const int MaxVisibleTabs = 7;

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

        private void RenderTabBar(int totalPages, int currentPage, int pageSize)
        {
            string tabPrefix = "MODOPTIONS_NRM_ORG_TAB".DialogCleanOrNull() ?? "Pestaña";
            const float pillWidth = 176f;
            const float pillHeight = 44f;
            const float gap = 14f;
            const float y = 110f;

            ComputeVisibleTabWindow(totalPages, currentPage, MaxVisibleTabs, out int windowStart, out int windowEnd);
            int visibleCount = Math.Max(1, (windowEnd - windowStart) + 1);

            float totalWidth = (visibleCount * pillWidth) + ((visibleCount - 1) * gap);
            float startX = 960f - (totalWidth * 0.5f);

            string leftArrow = windowStart > 0 ? "< ..." : "<";
            string rightArrow = windowEnd < totalPages - 1 ? "... >" : ">";

            ActiveFont.DrawOutline(leftArrow, new Vector2(startX - 42f, y + pillHeight * 0.5f), new Vector2(1f, 0.5f), Vector2.One * 0.62f, Color.LightGray, 2f, Color.Black);
            ActiveFont.DrawOutline(rightArrow, new Vector2(startX + totalWidth + 42f, y + pillHeight * 0.5f), new Vector2(0f, 0.5f), Vector2.One * 0.62f, Color.LightGray, 2f, Color.Black);

            int pickedPage = _pickedIndex >= 0 ? _pickedIndex / pageSize : -1;

            for (int p = windowStart; p <= windowEnd; p++)
            {
                int visualIndex = p - windowStart;
                float x = startX + visualIndex * (pillWidth + gap);
                bool isCurrent = p == currentPage;
                bool hasPicked = p == pickedPage;

                Color fill = isCurrent ? AccentGreen * 0.22f : Color.White * 0.08f;
                Color border = isCurrent ? AccentGreen : (hasPicked ? Color.Gold * 0.85f : Color.White * 0.25f);
                Color textColor = isCurrent ? AccentGreen : (hasPicked ? Color.Gold : Color.LightGray);

                Draw.Rect(x, y, pillWidth, pillHeight, fill);
                Draw.HollowRect(x, y, pillWidth, pillHeight, border);

                ActiveFont.DrawOutline(
                    $"{tabPrefix} {p + 1}",
                    new Vector2(x + pillWidth * 0.5f, y + pillHeight * 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.52f,
                    textColor,
                    2f,
                    Color.Black);
            }

            if (totalPages > MaxVisibleTabs)
            {
                ActiveFont.DrawOutline(
                    $"{currentPage + 1} / {totalPages}",
                    new Vector2(960f, y + pillHeight + 18f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.44f,
                    Color.LightGray * 0.9f,
                    2f,
                    Color.Black);
            }
        }

        private void RenderWheelPreview(string[] emotes, int totalPages, int currentPage, int pageSize)
        {
            Vector2 center = new Vector2(490f, 545f);
            int pageStart = currentPage * pageSize;
            int pageCount = emotes.Length > pageStart ? Math.Min(pageSize, emotes.Length - pageStart) : 0;

            float wheelScale = pageCount > 12 ? 2.22f : (pageCount > 8 ? 2.12f : 2.0f);
            float ringFactor = pageCount > 8 ? 0.78f : 0.75f;
            float iconBaseSize = pageCount > 12 ? 42f : (pageCount > 8 ? 52f : 66f);
            float radius = (_wheelBg != null ? _wheelBg.Width : 256f) * 0.5f * ringFactor * wheelScale;

            if (_wheelBg != null)
            {
                _wheelBg.DrawCentered(center, Color.White * 0.94f, Vector2.One * wheelScale);
            }

            if (_wheelIndicator != null && _selectedSlot >= 0 && pageCount > 0)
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

                int globalIndex = pageStart + slot;
                string emote = emotes[globalIndex];
                float itemAngle = (float)slot / drawSlots * 2f * MathF.PI;
                Vector2 itemPos = center + new Vector2(MathF.Cos(itemAngle), MathF.Sin(itemAngle)) * radius;

                bool isSelected = slot == _selectedSlot;
                bool isPicked = globalIndex == _pickedIndex;
                float pulseScale = isSelected ? (1.16f + MathF.Sin(_animTime * 4f) * 0.05f) : 1f;
                Color tint = isPicked ? Color.Gold : (isSelected ? Color.White : Color.White * 0.8f);

                DrawEmotePreview(
                    emote,
                    itemPos,
                    iconBaseSize * pulseScale,
                    (isSelected || isPicked) ? _animTime : 0f,
                    tint);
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

        private void RenderSlotCards(string[] emotes, int totalPages, int currentPage, int pageSize)
        {
            const float panelX = 940f;
            const float startY = 190f;
            const float cardHeight = 76f;
            const float rowStep = 84f;

            bool twoColumns = pageSize > 8;
            float cardWidth = twoColumns ? 420f : 860f;
            const float colGap = 20f;
            int rowsPerCol = twoColumns ? (pageSize + 1) / 2 : pageSize;

            int pageStart = currentPage * pageSize;
            int pageCount = emotes.Length > pageStart ? Math.Min(pageSize, emotes.Length - pageStart) : 0;
            bool hasFreeSlotOnThisPage = _pickedIndex >= 0 && currentPage == totalPages - 1 && pageCount < pageSize;
            int rowsToRender = hasFreeSlotOnThisPage ? Math.Min(pageSize, pageCount + 1) : pageSize;

            for (int slot = 0; slot < rowsToRender; slot++)
            {
                int col = twoColumns ? (slot / rowsPerCol) : 0;
                int row = twoColumns ? (slot % rowsPerCol) : slot;
                float cardX = panelX + col * (cardWidth + colGap);
                float y = startY + (row * rowStep);

                int globalIndex = pageStart + slot;
                bool hasEmote = globalIndex < emotes.Length;
                bool isFreeDropSlot = !hasEmote && hasFreeSlotOnThisPage && slot == pageCount;
                bool isSelected = slot == _selectedSlot;
                bool isPicked = hasEmote && globalIndex == _pickedIndex;

                Color cardFill = isPicked
                    ? Color.Gold * 0.18f
                    : (isSelected ? AccentGreen * 0.16f : (hasEmote ? Color.White * 0.06f : Color.White * 0.02f));
                Color cardBorder = isPicked
                    ? Color.Gold
                    : (isSelected ? AccentGreen : (hasEmote ? Color.White * 0.22f : Color.White * 0.09f));

                Draw.Rect(cardX, y, cardWidth, cardHeight, cardFill);
                Draw.HollowRect(cardX, y, cardWidth, cardHeight, cardBorder);

                string dirLabel = FormatSlotLabel(slot, pageSize);
                Color dirColor = isPicked ? Color.Gold : (isSelected ? AccentYellow : (hasEmote || isFreeDropSlot ? Color.White : Color.Gray * 0.6f));
                ActiveFont.DrawOutline(
                    dirLabel,
                    new Vector2(cardX + (twoColumns ? 16f : 22f), y + cardHeight * 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.One * (twoColumns ? 0.46f : 0.54f),
                    dirColor,
                    2f,
                    Color.Black);

                float boxSize = twoColumns ? 56f : 62f;
                float boxX = cardX + (twoColumns ? 116f : 205f);
                float boxY = y + (cardHeight - boxSize) * 0.5f;
                Vector2 boxCenter = new Vector2(boxX + boxSize * 0.5f, boxY + boxSize * 0.5f);

                if (hasEmote)
                {
                    string emote = NrmEmoteConfig.RepairUnsafeEmote(emotes[globalIndex]);
                    if (GhostEmote.IsIcon(emote))
                    {
                        Draw.Rect(boxX, boxY, boxSize, boxSize, Color.Black * 0.45f);
                        Draw.HollowRect(boxX, boxY, boxSize, boxSize, isPicked ? Color.Gold * 0.8f : Color.White * 0.2f);
                        DrawEmotePreview(emote, boxCenter, twoColumns ? 48f : 54f, (isSelected || isPicked) ? _animTime : 0f, Color.White);
                    }
                    else
                    {
                        Vector2 textSize = CelesteNetClientFont.Measure(emote);
                        float maxTextWidth = twoColumns ? 170f : 340f;
                        float textScale = textSize.X > 0f ? Math.Min(twoColumns ? 0.34f : 0.38f, maxTextWidth / textSize.X) : 0.34f;
                        CelesteNetClientFont.DrawOutline(
                            emote,
                            new Vector2(boxX + 6f, boxCenter.Y),
                            new Vector2(0f, 0.5f),
                            Vector2.One * textScale,
                            isPicked ? Color.Gold : Color.White,
                            2f,
                            Color.Black);
                    }
                }
                else if (isFreeDropSlot)
                {
                    Draw.Rect(boxX, boxY, boxSize, boxSize, Color.Black * 0.35f);
                    Draw.HollowRect(boxX, boxY, boxSize, boxSize, isSelected ? AccentGreen : Color.White * 0.25f);
                    ActiveFont.DrawOutline(
                        twoColumns ? "(Libre)" : "(Espacio libre)",
                        new Vector2(boxX + boxSize + 14f, boxCenter.Y),
                        new Vector2(0f, 0.5f),
                        Vector2.One * (twoColumns ? 0.40f : 0.46f),
                        isSelected ? AccentYellow : Color.LightGray * 0.7f,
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
                    if (_pickedIndex < 0 && hasEmote)
                    {
                        hintText = twoColumns ? "Mover" : "Confirmar: mover";
                        hintColor = AccentGreen;
                    }
                    else if (_pickedIndex >= 0 && hasEmote)
                    {
                        hintText = twoColumns ? "Cambiar" : "Confirmar: intercambiar";
                        hintColor = AccentYellow;
                    }
                    else if (_pickedIndex >= 0 && isFreeDropSlot)
                    {
                        hintText = twoColumns ? "Colocar" : "Confirmar: colocar aquí";
                        hintColor = AccentGreen;
                    }
                }

                if (!string.IsNullOrEmpty(hintText))
                {
                    ActiveFont.DrawOutline(
                        hintText,
                        new Vector2(cardX + cardWidth - (twoColumns ? 16f : 22f), y + cardHeight * 0.5f),
                        new Vector2(1f, 0.5f),
                        Vector2.One * (twoColumns ? 0.42f : 0.48f),
                        hintColor,
                        2f,
                        Color.Black);
                }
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

        private void RenderCarryingBanner(string[] emotes, int pageSize)
        {
            if (_pickedIndex < 0 || _pickedIndex >= emotes.Length)
            {
                return;
            }

            const float bannerW = 660f;
            const float bannerH = 66f;
            float bannerX = 960f - bannerW * 0.5f;
            const float bannerY = 895f;

            Draw.Rect(bannerX, bannerY, bannerW, bannerH, Color.Black * 0.85f);
            Draw.HollowRect(bannerX, bannerY, bannerW, bannerH, Color.Gold);

            int sourcePage = (_pickedIndex / pageSize) + 1;
            int sourceSlot = (_pickedIndex % pageSize) + 1;

            ActiveFont.DrawOutline(
                $"Moviendo (#{sourceSlot}, Pestaña {sourcePage}):",
                new Vector2(bannerX + 26f, bannerY + bannerH * 0.5f),
                new Vector2(0f, 0.5f),
                Vector2.One * 0.52f,
                Color.Gold,
                2f,
                Color.Black);

            DrawEmotePreview(
                emotes[_pickedIndex],
                new Vector2(bannerX + bannerW - 76f, bannerY + bannerH * 0.5f),
                50f,
                _animTime,
                Color.White);
        }

        private void RenderFooterHelp()
        {
            string helpLine = _pickedIndex >= 0
                ? ("MODOPTIONS_NRM_ORG_HELP_2".DialogCleanOrNull() ?? "Arriba/Abajo: elegir ranura | Izq/Der: pestaña | Confirmar: colocar | Cancelar: soltar")
                : ("MODOPTIONS_NRM_ORG_HELP_1".DialogCleanOrNull() ?? "Arriba/Abajo: elegir emote | Izq/Der: pestaña | Confirmar: mover | Cancelar: salir");

            ActiveFont.DrawOutline(
                helpLine,
                new Vector2(960f, 1005f),
                new Vector2(0.5f, 0.5f),
                Vector2.One * 0.5f,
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

            Vector2 textSize = CelesteNetClientFont.Measure(safeEmote);
            float maxTextDim = Math.Max(1f, Math.Max(textSize.X, textSize.Y));
            float textScale = Math.Min(0.46f, targetSize / maxTextDim);
            Vector2 justify = leftAlignedText ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);

            CelesteNetClientFont.DrawOutline(
                safeEmote,
                position,
                justify,
                Vector2.One * textScale,
                tint,
                2f,
                Color.Black);
        }

        private static int GetMaxSelectableSlot(int totalEmotes, int totalPages, int currentPage, int pageSize, bool isCarrying)
        {
            int pageStart = currentPage * pageSize;
            int pageCount = totalEmotes > pageStart ? Math.Min(pageSize, totalEmotes - pageStart) : 0;

            if (isCarrying && currentPage == totalPages - 1 && pageCount < pageSize)
            {
                return Math.Min(pageSize - 1, pageCount);
            }

            return Math.Max(0, pageCount - 1);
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
