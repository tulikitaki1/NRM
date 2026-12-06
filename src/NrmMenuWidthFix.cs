using System;
using System.Collections.Generic;
using System.Reflection;
using Celeste;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Medición ligera de un ítem de menú usada para calcular el ancho seguro en CompactWidthMode.
    /// </summary>
    public readonly struct MenuItemMeasurement
    {
        public bool IsSubHeader { get; }
        public bool IsEaseInSubHeader { get; }
        public bool IncludeWidthInMeasurement { get; }
        public float LeftWidth { get; }
        public float RightWidth { get; }

        public MenuItemMeasurement(
            bool isSubHeader,
            bool isEaseInSubHeader,
            bool includeWidthInMeasurement,
            float leftWidth,
            float rightWidth)
        {
            IsSubHeader = isSubHeader;
            IsEaseInSubHeader = isEaseInSubHeader;
            IncludeWidthInMeasurement = includeWidthInMeasurement;
            LeftWidth = leftWidth;
            RightWidth = rightWidth;
        }
    }

    /// <summary>
    /// Corrige el desbordamiento horizontal en Mod Options de Everest cuando CompactWidthMode está activo.
    /// </summary>
    public static class NrmMenuWidthFix
    {
        private const float ScreenHorizontalMargin = 120f;

        private static readonly MethodInfo SetWidthMethod =
            typeof(TextMenu).GetProperty("Width", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true);

        private static readonly MethodInfo SetLeftColumnWidthMethod =
            typeof(TextMenu).GetProperty("LeftColumnWidth", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true);

        private static bool _hooked;

        public static void Load()
        {
            if (_hooked)
            {
                return;
            }

            On.Celeste.TextMenu.recalculateSizeForCompactWidthMode += OnRecalculateSizeForCompactWidthMode;
            _hooked = true;
        }

        public static void Unload()
        {
            if (!_hooked)
            {
                return;
            }

            On.Celeste.TextMenu.recalculateSizeForCompactWidthMode -= OnRecalculateSizeForCompactWidthMode;
            _hooked = false;
        }

        private static void OnRecalculateSizeForCompactWidthMode(
            On.Celeste.TextMenu.orig_recalculateSizeForCompactWidthMode orig,
            TextMenu self)
        {
            orig(self);

            if (!(NrmModule.Settings?.FixCutOffModOptions ?? true) || self?.Items == null || self.Items.Count == 0)
            {
                return;
            }

            var measurements = new List<MenuItemMeasurement>(self.Items.Count);
            foreach (TextMenu.Item item in self.Items)
            {
                if (item == null)
                {
                    continue;
                }

                bool isSubHeader = item is TextMenu.SubHeader;
                bool isEaseInSubHeader = item is TextMenuExt.EaseInSubHeaderExt;
                float left = item.IncludeWidthInMeasurement ? item.LeftWidth() : 0f;
                float right = item.IncludeWidthInMeasurement ? item.RightWidth() : 0f;

                measurements.Add(new MenuItemMeasurement(
                    isSubHeader,
                    isEaseInSubHeader,
                    item.IncludeWidthInMeasurement,
                    left,
                    right));
            }

            float screenWidth = Engine.Width > 0 ? Engine.Width : 1920f;
            float maxAllowedWidth = Math.Max(self.MinWidth, screenWidth - ScreenHorizontalMargin);
            float safeWidth = CalculateSafeCompactWidth(measurements, self.MinWidth, maxAllowedWidth);

            SetLeftColumnWidthMethod?.Invoke(self, new object[] { safeWidth });
            SetWidthMethod?.Invoke(self, new object[] { safeWidth });
        }

        /// <summary>
        /// Calcula un ancho seguro tratando SubHeader / EaseInSubHeaderExt como ancho completo
        /// (sin sumarlos a la columna derecha) y limitando el total al ancho visible de pantalla.
        /// </summary>
        public static float CalculateSafeCompactWidth(
            IReadOnlyList<MenuItemMeasurement> items,
            float minWidth,
            float maxAllowedWidth)
        {
            if (items == null || items.Count == 0)
            {
                return minWidth;
            }

            float maxWidth = minWidth;
            float sectionTwoColLeft = 0f;
            float sectionTwoColRight = 0f;

            for (int i = 0; i < items.Count; i++)
            {
                MenuItemMeasurement item = items[i];

                if (item.IsSubHeader)
                {
                    if (!item.IsEaseInSubHeader)
                    {
                        maxWidth = Math.Max(maxWidth, sectionTwoColLeft + sectionTwoColRight);
                        sectionTwoColLeft = 0f;
                        sectionTwoColRight = 0f;
                    }

                    if (item.IncludeWidthInMeasurement)
                    {
                        // SubHeader / EaseInSubHeaderExt ocupan una sola fila completa; no se suman a RightWidth.
                        maxWidth = Math.Max(maxWidth, item.LeftWidth);
                    }

                    continue;
                }

                if (item.IncludeWidthInMeasurement)
                {
                    sectionTwoColLeft = Math.Max(sectionTwoColLeft, item.LeftWidth);
                    sectionTwoColRight = Math.Max(sectionTwoColRight, item.RightWidth);
                }
            }

            maxWidth = Math.Max(maxWidth, sectionTwoColLeft + sectionTwoColRight);
            float effectiveMax = Math.Max(minWidth, maxAllowedWidth);
            return Math.Min(effectiveMax, Math.Max(minWidth, maxWidth));
        }
    }
}
