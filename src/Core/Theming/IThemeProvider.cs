using System;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Contract for supplying a theme to <see cref="ThemeEngine"/>.
    /// Contributors or external modules can implement this interface and call
    /// <see cref="ThemeEngine.RegisterTheme(IThemeProvider)"/> to add custom themes.
    /// </summary>
    public interface IThemeProvider
    {
        /// <summary>Unique identifier persisted in user settings (e.g., "dark", "light", "midnight").</summary>
        string Id { get; }

        /// <summary>Human-readable name shown in the theme selector.</summary>
        string DisplayName { get; }

        /// <summary>Whether the theme uses dark window chrome (dark title bar and dark scrollbars).</summary>
        bool IsDark { get; }

        /// <summary>Color tokens for all surfaces, text, controls, and semantic indicators.</summary>
        ThemePalette Palette { get; }
    }

    /// <summary>
    /// Convenience <see cref="IThemeProvider"/> implementation for registering custom themes without subclassing.
    /// </summary>
    public sealed class CustomThemeProvider : IThemeProvider
    {
        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsDark { get; private set; }
        public ThemePalette Palette { get; private set; }

        public CustomThemeProvider(string id, string displayName, bool isDark, ThemePalette palette)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Theme Id is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("Theme DisplayName is required.", nameof(displayName));
            if (palette == null)
                throw new ArgumentNullException(nameof(palette));

            Id = id.Trim();
            DisplayName = displayName.Trim();
            IsDark = isDark;
            Palette = palette;
        }
    }
}
