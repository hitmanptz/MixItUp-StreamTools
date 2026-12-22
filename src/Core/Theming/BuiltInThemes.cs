namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Built-in Fluent themes matched to Streamer.bot 1.0+ (WPF-UI neutral Dark and Light palettes).
    /// </summary>
    public static class BuiltInThemes
    {
        public const string AutoId = "auto";
        public const string DarkId = "dark";
        public const string LightId = "light";

        public static readonly IThemeProvider StreamerBotDark = new CustomThemeProvider(
            DarkId,
            "StreamTools Dark",
            true,
            new ThemePalette
            {
                // Exact neutral Windows 11 / WPF-UI Dark surfaces used by Streamer.bot 1.0.7
                WindowBackground = ThemePalette.Parse("#202020"),
                SidebarBackground = ThemePalette.Parse("#202020"),
                ContentBackground = ThemePalette.Parse("#272727"),
                CardBackground = ThemePalette.Parse("#323232"),
                CardAltBackground = ThemePalette.Parse("#2E2E2E"),

                ControlBackground = ThemePalette.Parse("#323232"),
                ControlHover = ThemePalette.Parse("#3B3B3B"),
                ControlPressed = ThemePalette.Parse("#2B2B2B"),
                ControlDisabled = ThemePalette.Parse("#2C2C2C"),
                InputBackground = ThemePalette.Parse("#232323"),
                InputFocusBackground = ThemePalette.Parse("#1F1F1F"),

                Border = ThemePalette.Parse("#3C3C3C"),
                SubtleBorder = ThemePalette.Parse("#313131"),
                ControlBorder = ThemePalette.Parse("#444444"),
                ControlHoverBorder = ThemePalette.Parse("#555555"),

                // Neutral-compatible Fluent accent (overridden automatically in Auto mode to match Streamer.bot / Windows accent)
                Accent = ThemePalette.Parse("#60CDFF"),
                AccentHover = ThemePalette.Parse("#74D4FF"),
                AccentPressed = ThemePalette.Parse("#4BB6E8"),
                AccentSubtle = ThemePalette.Parse("#2B3B45"),
                AccentForeground = ThemePalette.Parse("#141414"),

                TextPrimary = ThemePalette.Parse("#FFFFFF"),
                TextSecondary = ThemePalette.Parse("#CFCFCF"),
                TextMuted = ThemePalette.Parse("#9A9A9A"),
                TextDisabled = ThemePalette.Parse("#6B6B6B"),

                Success = ThemePalette.Parse("#6CCB5F"),
                SuccessBackground = ThemePalette.Parse("#223822"),
                Warning = ThemePalette.Parse("#FCE100"),
                WarningBackground = ThemePalette.Parse("#3D351A"),
                Danger = ThemePalette.Parse("#FF99A4"),
                DangerHover = ThemePalette.Parse("#E5484D"),
                DangerPressed = ThemePalette.Parse("#C9363B"),
                DangerBackground = ThemePalette.Parse("#3F2326"),
                DangerForeground = ThemePalette.Parse("#FFFFFF"),

                NavItemHover = ThemePalette.Parse("#2B2B2B"),
                NavItemSelected = ThemePalette.Parse("#2D2D2D"),
                NavIndicator = ThemePalette.Parse("#60CDFF"),

                GridHeaderBackground = ThemePalette.Parse("#2D2D2D"),
                GridRowBackground = ThemePalette.Parse("#272727"),
                GridAltRowBackground = ThemePalette.Parse("#2B2B2B"),
                GridRowHover = ThemePalette.Parse("#343434"),
                GridRowSelected = ThemePalette.Parse("#383838"),
                GridLine = ThemePalette.Parse("#353535"),

                ScrollTrack = ThemePalette.Parse("#272727"),
                ScrollThumb = ThemePalette.Parse("#4F4F4F"),
                ScrollThumbHover = ThemePalette.Parse("#686868")
            });

        public static readonly IThemeProvider StreamerBotLight = new CustomThemeProvider(
            LightId,
            "StreamTools Light",
            false,
            new ThemePalette
            {
                // Exact neutral Windows 11 / WPF-UI Light surfaces used by Streamer.bot 1.0.7
                WindowBackground = ThemePalette.Parse("#F3F3F3"),
                SidebarBackground = ThemePalette.Parse("#F3F3F3"),
                ContentBackground = ThemePalette.Parse("#F9F9F9"),
                CardBackground = ThemePalette.Parse("#FFFFFF"),
                CardAltBackground = ThemePalette.Parse("#F6F6F6"),

                ControlBackground = ThemePalette.Parse("#FFFFFF"),
                ControlHover = ThemePalette.Parse("#F5F5F5"),
                ControlPressed = ThemePalette.Parse("#EBEBEB"),
                ControlDisabled = ThemePalette.Parse("#F2F2F2"),
                InputBackground = ThemePalette.Parse("#FFFFFF"),
                InputFocusBackground = ThemePalette.Parse("#FFFFFF"),

                Border = ThemePalette.Parse("#E5E5E5"),
                SubtleBorder = ThemePalette.Parse("#EAEAEA"),
                ControlBorder = ThemePalette.Parse("#D6D6D6"),
                ControlHoverBorder = ThemePalette.Parse("#BDBDBD"),

                Accent = ThemePalette.Parse("#0067C0"),
                AccentHover = ThemePalette.Parse("#005BA8"),
                AccentPressed = ThemePalette.Parse("#004E91"),
                AccentSubtle = ThemePalette.Parse("#E3F0FC"),
                AccentForeground = ThemePalette.Parse("#FFFFFF"),

                TextPrimary = ThemePalette.Parse("#1A1A1A"),
                TextSecondary = ThemePalette.Parse("#5C5C5C"),
                TextMuted = ThemePalette.Parse("#767676"),
                TextDisabled = ThemePalette.Parse("#A6A6A6"),

                Success = ThemePalette.Parse("#0F7B0F"),
                SuccessBackground = ThemePalette.Parse("#DFF6DD"),
                Warning = ThemePalette.Parse("#9D5D00"),
                WarningBackground = ThemePalette.Parse("#FFF4CE"),
                Danger = ThemePalette.Parse("#C42B1C"),
                DangerHover = ThemePalette.Parse("#A82417"),
                DangerPressed = ThemePalette.Parse("#8E1E13"),
                DangerBackground = ThemePalette.Parse("#FDE7E9"),
                DangerForeground = ThemePalette.Parse("#FFFFFF"),

                NavItemHover = ThemePalette.Parse("#EAEAEA"),
                NavItemSelected = ThemePalette.Parse("#E6E6E6"),
                NavIndicator = ThemePalette.Parse("#0067C0"),

                GridHeaderBackground = ThemePalette.Parse("#F3F3F3"),
                GridRowBackground = ThemePalette.Parse("#FFFFFF"),
                GridAltRowBackground = ThemePalette.Parse("#FAFAFA"),
                GridRowHover = ThemePalette.Parse("#F0F0F0"),
                GridRowSelected = ThemePalette.Parse("#E3EEF9"),
                GridLine = ThemePalette.Parse("#EAEAEA"),

                ScrollTrack = ThemePalette.Parse("#F3F3F3"),
                ScrollThumb = ThemePalette.Parse("#C7C7C7"),
                ScrollThumbHover = ThemePalette.Parse("#A6A6A6")
            });
    }
}
