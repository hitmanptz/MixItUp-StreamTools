namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Well-known WPF resource keys populated by <see cref="ThemeEngine"/>.
    /// Module authors can reference these via DynamicResource in XAML or
    /// <c>SetResourceReference(..., ThemeKeys.CardBackgroundBrush)</c> in C#.
    /// </summary>
    public static class ThemeKeys
    {
        // Surface & background brushes
        public const string WindowBackgroundBrush = "StWindowBackgroundBrush";
        public const string SidebarBackgroundBrush = "StSidebarBackgroundBrush";
        public const string ContentBackgroundBrush = "StContentBackgroundBrush";
        public const string CardBackgroundBrush = "StCardBackgroundBrush";
        public const string CardAltBackgroundBrush = "StCardAltBackgroundBrush";
        public const string ControlBackgroundBrush = "StControlBackgroundBrush";
        public const string ControlHoverBrush = "StControlHoverBrush";
        public const string ControlPressedBrush = "StControlPressedBrush";
        public const string ControlDisabledBrush = "StControlDisabledBrush";
        public const string InputBackgroundBrush = "StInputBackgroundBrush";
        public const string InputFocusBackgroundBrush = "StInputFocusBackgroundBrush";

        // Borders & dividers
        public const string BorderBrush = "StBorderBrush";
        public const string SubtleBorderBrush = "StSubtleBorderBrush";
        public const string ControlBorderBrush = "StControlBorderBrush";
        public const string ControlHoverBorderBrush = "StControlHoverBorderBrush";

        // Accent
        public const string AccentBrush = "StAccentBrush";
        public const string AccentHoverBrush = "StAccentHoverBrush";
        public const string AccentPressedBrush = "StAccentPressedBrush";
        public const string AccentSubtleBrush = "StAccentSubtleBrush";
        public const string AccentForegroundBrush = "StAccentForegroundBrush";

        // Typography
        public const string TextPrimaryBrush = "StTextPrimaryBrush";
        public const string TextSecondaryBrush = "StTextSecondaryBrush";
        public const string TextMutedBrush = "StTextMutedBrush";
        public const string TextDisabledBrush = "StTextDisabledBrush";

        // Semantic status
        public const string SuccessBrush = "StSuccessBrush";
        public const string SuccessBackgroundBrush = "StSuccessBackgroundBrush";
        public const string WarningBrush = "StWarningBrush";
        public const string WarningBackgroundBrush = "StWarningBackgroundBrush";
        public const string DangerBrush = "StDangerBrush";
        public const string DangerHoverBrush = "StDangerHoverBrush";
        public const string DangerPressedBrush = "StDangerPressedBrush";
        public const string DangerBackgroundBrush = "StDangerBackgroundBrush";
        public const string DangerForegroundBrush = "StDangerForegroundBrush";

        // Navigation sidebar
        public const string NavItemHoverBrush = "StNavItemHoverBrush";
        public const string NavItemSelectedBrush = "StNavItemSelectedBrush";
        public const string NavIndicatorBrush = "StNavIndicatorBrush";

        // DataGrid & list controls
        public const string GridHeaderBackgroundBrush = "StGridHeaderBackgroundBrush";
        public const string GridRowBackgroundBrush = "StGridRowBackgroundBrush";
        public const string GridAltRowBackgroundBrush = "StGridAltRowBackgroundBrush";
        public const string GridRowHoverBrush = "StGridRowHoverBrush";
        public const string GridRowSelectedBrush = "StGridRowSelectedBrush";
        public const string GridLineBrush = "StGridLineBrush";

        // Scrollbars
        public const string ScrollTrackBrush = "StScrollTrackBrush";
        public const string ScrollThumbBrush = "StScrollThumbBrush";
        public const string ScrollThumbHoverBrush = "StScrollThumbHoverBrush";

        // Named control styles
        public const string PrimaryButtonStyle = "StPrimaryButtonStyle";
        public const string SecondaryButtonStyle = "StSecondaryButtonStyle";
        public const string DangerButtonStyle = "StDangerButtonStyle";
        public const string SubtleButtonStyle = "StSubtleButtonStyle";
        public const string NavButtonStyle = "StNavButtonStyle";
        public const string CardBorderStyle = "StCardBorderStyle";
        public const string KpiCardBorderStyle = "StKpiCardBorderStyle";
        public const string BadgeBorderStyle = "StBadgeBorderStyle";
        public const string SectionTitleStyle = "StSectionTitleStyle";
        public const string PageTitleStyle = "StPageTitleStyle";
        public const string SubtitleTextStyle = "StSubtitleTextStyle";
        public const string FieldLabelStyle = "StFieldLabelStyle";
        public const string MutedTextStyle = "StMutedTextStyle";
        public const string DataGridStyle = "StDataGridStyle";
        public const string ModernTabControlStyle = "StModernTabControlStyle";
    }
}
