using System;
using System.Windows;
using System.Windows.Media;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Complete semantic color palette for a StreamTools theme.
    /// All brushes generated from this palette are frozen for cross-thread WPF safety.
    /// </summary>
    public sealed class ThemePalette
    {
        // Window & layout surfaces
        public Color WindowBackground { get; set; }
        public Color SidebarBackground { get; set; }
        public Color ContentBackground { get; set; }
        public Color CardBackground { get; set; }
        public Color CardAltBackground { get; set; }

        // Interactive controls
        public Color ControlBackground { get; set; }
        public Color ControlHover { get; set; }
        public Color ControlPressed { get; set; }
        public Color ControlDisabled { get; set; }
        public Color InputBackground { get; set; }
        public Color InputFocusBackground { get; set; }

        // Borders
        public Color Border { get; set; }
        public Color SubtleBorder { get; set; }
        public Color ControlBorder { get; set; }
        public Color ControlHoverBorder { get; set; }

        // Accent
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentPressed { get; set; }
        public Color AccentSubtle { get; set; }
        public Color AccentForeground { get; set; }

        // Typography
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TextMuted { get; set; }
        public Color TextDisabled { get; set; }

        // Semantic status
        public Color Success { get; set; }
        public Color SuccessBackground { get; set; }
        public Color Warning { get; set; }
        public Color WarningBackground { get; set; }
        public Color Danger { get; set; }
        public Color DangerHover { get; set; }
        public Color DangerPressed { get; set; }
        public Color DangerBackground { get; set; }
        public Color DangerForeground { get; set; }

        // Navigation
        public Color NavItemHover { get; set; }
        public Color NavItemSelected { get; set; }
        public Color NavIndicator { get; set; }

        // DataGrid & lists
        public Color GridHeaderBackground { get; set; }
        public Color GridRowBackground { get; set; }
        public Color GridAltRowBackground { get; set; }
        public Color GridRowHover { get; set; }
        public Color GridRowSelected { get; set; }
        public Color GridLine { get; set; }

        // Scrollbars
        public Color ScrollTrack { get; set; }
        public Color ScrollThumb { get; set; }
        public Color ScrollThumbHover { get; set; }

        /// <summary>
        /// Parses a hex color string (#RRGGBB or #AARRGGBB) into a WPF <see cref="Color"/>.
        /// </summary>
        public static Color Parse(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
                throw new ArgumentException("Hex color cannot be empty.", nameof(hex));

            var parsed = ColorConverter.ConvertFromString(hex.Trim());
            if (!(parsed is Color))
                throw new FormatException("Invalid color value: " + hex);

            return (Color)parsed;
        }

        public ThemePalette Clone()
        {
            return (ThemePalette)MemberwiseClone();
        }

        /// <summary>
        /// Updates the accent, hover, pressed, subtle, selection, and nav indicator tokens from a single base accent color.
        /// </summary>
        public void ApplyAccent(Color accent, bool isDark)
        {
            Color opaqueAccent = Color.FromRgb(accent.R, accent.G, accent.B);
            Accent = opaqueAccent;
            AccentHover = isDark
                ? Blend(opaqueAccent, Colors.White, 0.14)
                : Blend(opaqueAccent, Colors.Black, 0.12);
            AccentPressed = isDark
                ? Blend(opaqueAccent, Colors.Black, 0.16)
                : Blend(opaqueAccent, Colors.Black, 0.22);
            AccentSubtle = Blend(opaqueAccent, isDark ? CardBackground : ContentBackground, isDark ? 0.78 : 0.84);
            AccentForeground = GetLuminance(opaqueAccent) > 0.56
                ? Parse("#141414")
                : Colors.White;
            NavIndicator = isDark
                ? Blend(opaqueAccent, Colors.White, 0.12)
                : opaqueAccent;
            GridRowSelected = Blend(opaqueAccent, GridRowBackground, isDark ? 0.76 : 0.84);
        }

        public static Color CompositeOver(Color foreground, Color background)
        {
            if (foreground.A == 255)
                return Color.FromRgb(foreground.R, foreground.G, foreground.B);
            if (foreground.A == 0)
                return Color.FromRgb(background.R, background.G, background.B);

            double a = foreground.A / 255.0;
            byte r = (byte)Math.Round(foreground.R * a + background.R * (1.0 - a));
            byte g = (byte)Math.Round(foreground.G * a + background.G * (1.0 - a));
            byte b = (byte)Math.Round(foreground.B * a + background.B * (1.0 - a));
            return Color.FromRgb(r, g, b);
        }

        public static Color Blend(Color from, Color to, double amount)
        {
            double t = amount < 0.0 ? 0.0 : (amount > 1.0 ? 1.0 : amount);
            byte r = (byte)Math.Round(from.R + (to.R - from.R) * t);
            byte g = (byte)Math.Round(from.G + (to.G - from.G) * t);
            byte b = (byte)Math.Round(from.B + (to.B - from.B) * t);
            return Color.FromRgb(r, g, b);
        }

        public static double GetLuminance(Color color)
        {
            return (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
        }

        /// <summary>
        /// Applies all palette tokens into the target <see cref="ResourceDictionary"/> using frozen brushes.
        /// </summary>
        public void PopulateResources(ResourceDictionary target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            SetBrush(target, ThemeKeys.WindowBackgroundBrush, WindowBackground);
            SetBrush(target, ThemeKeys.SidebarBackgroundBrush, SidebarBackground);
            SetBrush(target, ThemeKeys.ContentBackgroundBrush, ContentBackground);
            SetBrush(target, ThemeKeys.CardBackgroundBrush, CardBackground);
            SetBrush(target, ThemeKeys.CardAltBackgroundBrush, CardAltBackground);

            SetBrush(target, ThemeKeys.ControlBackgroundBrush, ControlBackground);
            SetBrush(target, ThemeKeys.ControlHoverBrush, ControlHover);
            SetBrush(target, ThemeKeys.ControlPressedBrush, ControlPressed);
            SetBrush(target, ThemeKeys.ControlDisabledBrush, ControlDisabled);
            SetBrush(target, ThemeKeys.InputBackgroundBrush, InputBackground);
            SetBrush(target, ThemeKeys.InputFocusBackgroundBrush, InputFocusBackground);

            SetBrush(target, ThemeKeys.BorderBrush, Border);
            SetBrush(target, ThemeKeys.SubtleBorderBrush, SubtleBorder);
            SetBrush(target, ThemeKeys.ControlBorderBrush, ControlBorder);
            SetBrush(target, ThemeKeys.ControlHoverBorderBrush, ControlHoverBorder);

            SetBrush(target, ThemeKeys.AccentBrush, Accent);
            SetBrush(target, ThemeKeys.AccentHoverBrush, AccentHover);
            SetBrush(target, ThemeKeys.AccentPressedBrush, AccentPressed);
            SetBrush(target, ThemeKeys.AccentSubtleBrush, AccentSubtle);
            SetBrush(target, ThemeKeys.AccentForegroundBrush, AccentForeground);

            SetBrush(target, ThemeKeys.TextPrimaryBrush, TextPrimary);
            SetBrush(target, ThemeKeys.TextSecondaryBrush, TextSecondary);
            SetBrush(target, ThemeKeys.TextMutedBrush, TextMuted);
            SetBrush(target, ThemeKeys.TextDisabledBrush, TextDisabled);

            SetBrush(target, ThemeKeys.SuccessBrush, Success);
            SetBrush(target, ThemeKeys.SuccessBackgroundBrush, SuccessBackground);
            SetBrush(target, ThemeKeys.WarningBrush, Warning);
            SetBrush(target, ThemeKeys.WarningBackgroundBrush, WarningBackground);
            SetBrush(target, ThemeKeys.DangerBrush, Danger);
            SetBrush(target, ThemeKeys.DangerHoverBrush, DangerHover);
            SetBrush(target, ThemeKeys.DangerPressedBrush, DangerPressed);
            SetBrush(target, ThemeKeys.DangerBackgroundBrush, DangerBackground);
            SetBrush(target, ThemeKeys.DangerForegroundBrush, DangerForeground);

            SetBrush(target, ThemeKeys.NavItemHoverBrush, NavItemHover);
            SetBrush(target, ThemeKeys.NavItemSelectedBrush, NavItemSelected);
            SetBrush(target, ThemeKeys.NavIndicatorBrush, NavIndicator);

            SetBrush(target, ThemeKeys.GridHeaderBackgroundBrush, GridHeaderBackground);
            SetBrush(target, ThemeKeys.GridRowBackgroundBrush, GridRowBackground);
            SetBrush(target, ThemeKeys.GridAltRowBackgroundBrush, GridAltRowBackground);
            SetBrush(target, ThemeKeys.GridRowHoverBrush, GridRowHover);
            SetBrush(target, ThemeKeys.GridRowSelectedBrush, GridRowSelected);
            SetBrush(target, ThemeKeys.GridLineBrush, GridLine);

            SetBrush(target, ThemeKeys.ScrollTrackBrush, ScrollTrack);
            SetBrush(target, ThemeKeys.ScrollThumbBrush, ScrollThumb);
            SetBrush(target, ThemeKeys.ScrollThumbHoverBrush, ScrollThumbHover);
        }

        private static void SetBrush(ResourceDictionary target, string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            if (brush.CanFreeze)
                brush.Freeze();
            target[key] = brush;
        }
    }
}
