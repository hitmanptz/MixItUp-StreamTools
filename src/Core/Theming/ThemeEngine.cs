using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Central theme engine for StreamTools. Manages registered <see cref="IThemeProvider"/>s,
    /// persists theme preference, auto-detects Streamer.bot / Windows Dark vs Light mode, and
    /// dynamically updates attached WPF windows and dialogs in real time.
    /// </summary>
    public sealed class ThemeEngine
    {
        private const string EmbeddedStylesResourceName = "StreamTools.Core.Theming.FluentStyles.xaml";
        private const string PreferenceFileName = "streamtools_theme.json";

        private sealed class ThemePreferenceFile
        {
            [JsonProperty("themeId")]
            public string ThemeId { get; set; }
        }

        private sealed class AttachedWindowEntry
        {
            public WeakReference WindowRef;
            public Dispatcher Dispatcher;
            public ResourceDictionary PaletteDictionary;
        }

        private static readonly ThemeEngine DefaultInstance = new ThemeEngine();

        private readonly object syncLock = new object();
        private readonly List<IThemeProvider> providers = new List<IThemeProvider>();
        private readonly List<AttachedWindowEntry> attachedWindows = new List<AttachedWindowEntry>();

        private string selectedThemeId = BuiltInThemes.AutoId;
        private string preferenceDataFolder;
        private IThemeProvider activeTheme;

        public static ThemeEngine Instance => DefaultInstance;

        public event EventHandler<IThemeProvider> ThemeChanged;

        private ThemeEngine()
        {
            providers.Add(BuiltInThemes.StreamerBotDark);
            providers.Add(BuiltInThemes.StreamerBotLight);
            activeTheme = ResolveTheme(BuiltInThemes.AutoId);
        }

        /// <summary>Currently active resolved theme provider.</summary>
        public IThemeProvider ActiveTheme
        {
            get
            {
                lock (syncLock)
                    return activeTheme;
            }
        }

        /// <summary>Selected theme ID ("auto", "dark", "light", or a custom provider ID).</summary>
        public string SelectedThemeId
        {
            get
            {
                lock (syncLock)
                    return selectedThemeId;
            }
        }

        /// <summary>Snapshot of all registered <see cref="IThemeProvider"/>s.</summary>
        public IReadOnlyList<IThemeProvider> AvailableThemes
        {
            get
            {
                lock (syncLock)
                    return providers.ToList();
            }
        }

        /// <summary>
        /// Registers a custom <see cref="IThemeProvider"/> (or replaces one with the same Id).
        /// </summary>
        public void RegisterTheme(IThemeProvider provider)
        {
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));

            IThemeProvider notifyTheme = null;
            lock (syncLock)
            {
                int existingIndex = providers.FindIndex(p =>
                    string.Equals(p.Id, provider.Id, StringComparison.OrdinalIgnoreCase));
                if (existingIndex >= 0)
                    providers[existingIndex] = provider;
                else
                    providers.Add(provider);

                if (string.Equals(selectedThemeId, provider.Id, StringComparison.OrdinalIgnoreCase))
                {
                    activeTheme = provider;
                    notifyTheme = provider;
                }
            }

            if (notifyTheme != null)
                BroadcastThemeChange(notifyTheme);
        }

        /// <summary>
        /// Loads the persisted theme preference from <paramref name="dataFolder"/> (if present)
        /// and resolves the active theme.
        /// </summary>
        public void Initialize(string dataFolder)
        {
            string savedId = BuiltInThemes.AutoId;
            if (!string.IsNullOrWhiteSpace(dataFolder))
            {
                lock (syncLock)
                    preferenceDataFolder = dataFolder;

                string path = Path.Combine(dataFolder, PreferenceFileName);
                try
                {
                    if (File.Exists(path))
                    {
                        var pref = JsonConvert.DeserializeObject<ThemePreferenceFile>(File.ReadAllText(path));
                        if (pref != null && !string.IsNullOrWhiteSpace(pref.ThemeId))
                            savedId = pref.ThemeId.Trim();
                    }
                }
                catch
                {
                    // Ignore malformed preference files and fall back to Auto.
                }
            }

            SetTheme(savedId, false);
        }

        /// <summary>
        /// Switches the active theme immediately across all attached StreamTools windows.
        /// Pass <see cref="BuiltInThemes.AutoId"/> to match Streamer.bot / Windows automatically.
        /// </summary>
        public void SetTheme(string themeId, bool persist = true)
        {
            string normalized = string.IsNullOrWhiteSpace(themeId) ? BuiltInThemes.AutoId : themeId.Trim();
            IThemeProvider resolved;
            string folderToSave;

            lock (syncLock)
            {
                selectedThemeId = normalized;
                resolved = ResolveTheme(normalized);
                activeTheme = resolved;
                folderToSave = preferenceDataFolder;
            }

            if (persist && !string.IsNullOrWhiteSpace(folderToSave))
            {
                SavePreference(folderToSave, normalized);
            }

            BroadcastThemeChange(resolved);
        }

        /// <summary>
        /// Attaches the live Fluent styles and current theme palette to a WPF <see cref="Window"/>.
        /// Automatically applies Windows 10/11 DWM title bar theming and unsubscribes when closed.
        /// </summary>
        public void Attach(Window window)
        {
            if (window == null)
                throw new ArgumentNullException(nameof(window));

            IThemeProvider current = ActiveTheme;

            var paletteDictionary = new ResourceDictionary();
            current.Palette.PopulateResources(paletteDictionary);

            var stylesDictionary = LoadEmbeddedStyles();

            window.Resources.MergedDictionaries.Add(paletteDictionary);
            window.Resources.MergedDictionaries.Add(stylesDictionary);

            window.SetResourceReference(Window.BackgroundProperty, ThemeKeys.WindowBackgroundBrush);
            window.SetResourceReference(Window.ForegroundProperty, ThemeKeys.TextPrimaryBrush);
            window.FontFamily = new FontFamily("Segoe UI");
            window.FontSize = 12.5;
            window.UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);

            var entry = new AttachedWindowEntry
            {
                WindowRef = new WeakReference(window),
                Dispatcher = window.Dispatcher,
                PaletteDictionary = paletteDictionary
            };

            lock (syncLock)
                attachedWindows.Add(entry);

            window.SourceInitialized += (sender, e) =>
            {
                WindowChromeHelper.ApplyToWindow(window, ActiveTheme);
            };

            if (window.IsLoaded)
            {
                WindowChromeHelper.ApplyToWindow(window, current);
            }

            window.Closed += (sender, e) =>
            {
                lock (syncLock)
                    attachedWindows.Remove(entry);
            };
        }

        /// <summary>
        /// Attempts to detect whether the hosting Streamer.bot 1.0+ instance (or Windows) is currently in Dark Mode.
        /// Defaults to <c>true</c> (Dark) to match Streamer.bot 1.0's default theme.
        /// </summary>
        public static bool DetectHostIsDark()
        {
            var snapshot = TryCaptureHostColors();
            if (snapshot != null && snapshot.IsDark.HasValue)
                return snapshot.IsDark.Value;

            // Inspect Windows Personalize AppsUseLightTheme registry setting.
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        var val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                            return ((int)val) == 0;
                    }
                }
            }
            catch
            {
                // Registry unavailable; fall back to Streamer.bot 1.0 default (Dark).
            }

            return true;
        }

        private sealed class HostColorSnapshot
        {
            public bool? IsDark;
            public Color? WindowBackground;
            public Color? ContentBackground;
            public Color? CardBackground;
            public Color? Accent;
        }

        private static HostColorSnapshot TryCaptureHostColors()
        {
            try
            {
                var app = Application.Current;
                if (app == null)
                    return null;

                Func<HostColorSnapshot> readAction = () => ReadHostColorsOnAppThread(app);

                var appDispatcher = app.Dispatcher;
                if (appDispatcher == null || appDispatcher.HasShutdownStarted)
                    return null;

                if (appDispatcher.CheckAccess())
                    return readAction();

                return appDispatcher.Invoke(readAction, DispatcherPriority.Send, System.Threading.CancellationToken.None, TimeSpan.FromMilliseconds(250));
            }
            catch
            {
                return null;
            }
        }

        private static HostColorSnapshot ReadHostColorsOnAppThread(Application app)
        {
            if (app == null || app.Resources == null)
                return null;

            var resources = app.Resources;
            var snapshot = new HostColorSnapshot();

            // 1. Base window / application background (WPF-UI / Fluent standard keys)
            Color? bg = TryGetResourceColor(resources,
                "ApplicationBackgroundBrush",
                "ApplicationBackgroundColor",
                "SolidBackgroundFillColorBaseBrush",
                "SolidBackgroundFillColorBase",
                "WindowBackgroundBrush");

            if (bg.HasValue && bg.Value.A > 0)
            {
                Color opaqueBg = Color.FromRgb(bg.Value.R, bg.Value.G, bg.Value.B);
                snapshot.WindowBackground = opaqueBg;
                snapshot.IsDark = ThemePalette.GetLuminance(opaqueBg) < 0.5;
            }

            // 2. Content layer background (e.g. #272727 in WPF-UI Dark)
            Color? layer = TryGetResourceColor(resources,
                "LayerFillColorDefaultBrush",
                "LayerFillColorDefault",
                "SolidBackgroundFillColorSecondaryBrush",
                "SolidBackgroundFillColorSecondary");
            if (layer.HasValue && layer.Value.A > 0)
            {
                Color baseRef = snapshot.WindowBackground ?? ((snapshot.IsDark ?? true)
                    ? BuiltInThemes.StreamerBotDark.Palette.WindowBackground
                    : BuiltInThemes.StreamerBotLight.Palette.WindowBackground);
                snapshot.ContentBackground = ThemePalette.CompositeOver(layer.Value, baseRef);
            }

            // 3. Card surface background (e.g. #323232 in WPF-UI Dark)
            Color? card = TryGetResourceColor(resources,
                "CardBackgroundFillColorDefaultBrush",
                "CardBackgroundFillColorDefault",
                "ControlFillColorDefaultBrush",
                "ControlFillColorDefault");
            if (card.HasValue && card.Value.A > 0)
            {
                Color contentRef = snapshot.ContentBackground ?? ((snapshot.IsDark ?? true)
                    ? BuiltInThemes.StreamerBotDark.Palette.ContentBackground
                    : BuiltInThemes.StreamerBotLight.Palette.ContentBackground);
                snapshot.CardBackground = ThemePalette.CompositeOver(card.Value, contentRef);
            }

            // 4. Accent color (WPF-UI SystemAccentColor / AccentFillColorDefault)
            bool isDark = snapshot.IsDark ?? true;
            Color? accent = isDark
                ? TryGetResourceColor(resources,
                    "AccentFillColorDefaultBrush",
                    "SystemAccentColorSecondaryBrush",
                    "SystemAccentColorPrimaryBrush",
                    "SystemAccentColorLight2Brush",
                    "SystemAccentColorSecondary",
                    "SystemAccentColorPrimary",
                    "ControlAccentBrush")
                : TryGetResourceColor(resources,
                    "AccentFillColorDefaultBrush",
                    "SystemAccentColorPrimaryBrush",
                    "SystemAccentColorDark1Brush",
                    "SystemAccentColorPrimary",
                    "ControlAccentBrush");

            if (accent.HasValue && accent.Value.A > 180)
                snapshot.Accent = Color.FromRgb(accent.Value.R, accent.Value.G, accent.Value.B);

            return snapshot;
        }

        private static Color? TryGetResourceColor(ResourceDictionary resources, params string[] keys)
        {
            foreach (string key in keys)
            {
                object value = null;
                try
                {
                    if (resources.Contains(key))
                        value = resources[key];
                }
                catch
                {
                    continue;
                }

                if (value == null)
                    continue;

                if (value is SolidColorBrush)
                {
                    var brush = (SolidColorBrush)value;
                    byte a = (byte)Math.Round(brush.Color.A * brush.Opacity);
                    return Color.FromArgb(a, brush.Color.R, brush.Color.G, brush.Color.B);
                }

                if (value is Color)
                    return (Color)value;
            }

            return null;
        }

        private static Color? TryGetWindowsAccentColor()
        {
            try
            {
                Color glass = SystemParameters.WindowGlassColor;
                if (glass.A > 0)
                    return Color.FromRgb(glass.R, glass.G, glass.B);
            }
            catch
            {
                // SystemParameters unavailable in headless/restricted contexts.
            }

            return null;
        }

        private IThemeProvider ResolveTheme(string themeId)
        {
            if (string.Equals(themeId, BuiltInThemes.AutoId, StringComparison.OrdinalIgnoreCase))
            {
                return BuildAutoMatchedHostTheme();
            }

            var match = providers.FirstOrDefault(p =>
                string.Equals(p.Id, themeId, StringComparison.OrdinalIgnoreCase));
            return match ?? BuiltInThemes.StreamerBotDark;
        }

        private static IThemeProvider BuildAutoMatchedHostTheme()
        {
            var host = TryCaptureHostColors();
            bool isDark = host != null && host.IsDark.HasValue
                ? host.IsDark.Value
                : DetectHostIsDark();

            var baseProvider = isDark ? BuiltInThemes.StreamerBotDark : BuiltInThemes.StreamerBotLight;
            var palette = baseProvider.Palette.Clone();

            if (host != null)
            {
                if (host.WindowBackground.HasValue)
                {
                    palette.WindowBackground = host.WindowBackground.Value;
                    palette.SidebarBackground = host.WindowBackground.Value;
                }

                if (host.ContentBackground.HasValue)
                {
                    palette.ContentBackground = host.ContentBackground.Value;
                    palette.ScrollTrack = host.ContentBackground.Value;
                    palette.GridRowBackground = host.ContentBackground.Value;
                }

                if (host.CardBackground.HasValue)
                {
                    palette.CardBackground = host.CardBackground.Value;
                }
            }

            // Use Streamer.bot's live WPF-UI accent if available, otherwise Windows accent color.
            Color? accent = (host != null && host.Accent.HasValue)
                ? host.Accent
                : TryGetWindowsAccentColor();

            if (accent.HasValue)
            {
                Color adjustedAccent = accent.Value;
                // Keep dark-mode accent legible if Windows accent is very dark
                if (isDark && ThemePalette.GetLuminance(adjustedAccent) < 0.32)
                    adjustedAccent = ThemePalette.Blend(adjustedAccent, Colors.White, 0.35);
                else if (!isDark && ThemePalette.GetLuminance(adjustedAccent) > 0.72)
                    adjustedAccent = ThemePalette.Blend(adjustedAccent, Colors.Black, 0.28);

                palette.ApplyAccent(adjustedAccent, isDark);
            }

            return new CustomThemeProvider(
                BuiltInThemes.AutoId,
                isDark ? "StreamTools Dark (Auto)" : "StreamTools Light (Auto)",
                isDark,
                palette);
        }

        private void BroadcastThemeChange(IThemeProvider theme)
        {
            List<AttachedWindowEntry> snapshot;
            lock (syncLock)
            {
                attachedWindows.RemoveAll(e => !e.WindowRef.IsAlive);
                snapshot = attachedWindows.ToList();
            }

            foreach (var entry in snapshot)
            {
                var win = entry.WindowRef.Target as Window;
                if (win == null || entry.Dispatcher == null || entry.Dispatcher.HasShutdownStarted)
                    continue;

                var localEntry = entry;
                entry.Dispatcher.BeginInvoke((Action)(() =>
                {
                    var targetWin = localEntry.WindowRef.Target as Window;
                    if (targetWin == null)
                        return;

                    theme.Palette.PopulateResources(localEntry.PaletteDictionary);
                    WindowChromeHelper.ApplyToWindow(targetWin, theme);
                }));
            }

            var handler = ThemeChanged;
            if (handler != null)
                handler(this, theme);
        }

        private static ResourceDictionary LoadEmbeddedStyles()
        {
            var asm = typeof(ThemeEngine).Assembly;
            using (var stream = asm.GetManifestResourceStream(EmbeddedStylesResourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("Embedded theme resource not found: " + EmbeddedStylesResourceName);

                var loaded = XamlReader.Load(stream) as ResourceDictionary;
                if (loaded == null)
                    throw new InvalidOperationException("Embedded theme resource did not produce a ResourceDictionary.");

                return loaded;
            }
        }

        private static void SavePreference(string dataFolder, string themeId)
        {
            try
            {
                Directory.CreateDirectory(dataFolder);
                string path = Path.Combine(dataFolder, PreferenceFileName);
                string json = JsonConvert.SerializeObject(new ThemePreferenceFile { ThemeId = themeId }, Formatting.Indented);
                File.WriteAllText(path, json);
            }
            catch
            {
                // Preference persistence is best-effort.
            }
        }
    }
}
