using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using StreamTools.Core.Theming;

namespace StreamTools.Core
{
    public sealed class StreamToolsWindow : ThemedWindow
    {
        private sealed class NavEntry
        {
            public string Key { get; set; }
            public string Title { get; set; }
            public string Version { get; set; }
            public string Description { get; set; }
            public string IconGlyph { get; set; }
            public Func<FrameworkElement> ViewFactory { get; set; }
            public FrameworkElement CachedView { get; set; }
            public RadioButton NavButton { get; set; }
        }

        private sealed class ThemeOption
        {
            public string Id { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private readonly List<NavEntry> navEntries = new List<NavEntry>();
        private readonly TextBlock headerIcon = UiFactory.IconGlyph("\uE71D", 18);
        private readonly TextBlock headerTitle = new TextBlock();
        private readonly Border headerVersionBadge = UiFactory.Badge("");
        private readonly TextBlock headerDescription = UiFactory.Subtitle("");
        private readonly ContentControl contentHost = new ContentControl();
        private readonly ComboBox themeCombo = new ComboBox();
        private bool suppressThemeSelection;

        public StreamToolsWindow(ToolContext context, IEnumerable<IToolModule> modules)
        {
            Title = "Stream Tools";
            var workArea = SystemParameters.WorkArea;
            Width = workArea.Width > 0 ? Math.Min(1340, Math.Max(780, workArea.Width - 40)) : 1340;
            Height = workArea.Height > 0 ? Math.Min(820, Math.Max(520, workArea.Height - 40)) : 820;
            MinWidth = 780;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var moduleList = modules.ToList();
            BuildNavEntries(context, moduleList);

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var sidebar = BuildSidebar();
            var contentArea = BuildContentArea();

            Grid.SetColumn(sidebar, 0);
            Grid.SetColumn(contentArea, 1);
            root.Children.Add(sidebar);
            root.Children.Add(contentArea);

            Content = root;

            if (navEntries.Count > 0)
            {
                navEntries[0].NavButton.IsChecked = true;
                SelectEntry(navEntries[0]);
            }

            EventHandler<IThemeProvider> onThemeChanged = (sender, theme) =>
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke((Action)(() => PopulateThemeCombo()));
            };
            ThemeEngine.Instance.ThemeChanged += onThemeChanged;
            Closed += (sender, e) => ThemeEngine.Instance.ThemeChanged -= onThemeChanged;
        }

        private void BuildNavEntries(ToolContext context, IList<IToolModule> moduleList)
        {
            foreach (var module in moduleList)
            {
                var captured = module;
                var manifest = captured.Manifest;
                string title = captured.Title;
                string glyph = ResolveModuleIcon(title, manifest);
                string version = manifest != null && !string.IsNullOrWhiteSpace(manifest.Version)
                    ? "v" + manifest.Version
                    : "";
                string description = manifest != null ? (manifest.Description ?? "") : "";

                navEntries.Add(new NavEntry
                {
                    Key = title,
                    Title = title,
                    Version = version,
                    Description = description,
                    IconGlyph = glyph,
                    ViewFactory = () => captured.CreateView(context)
                });
            }

            var hostVersion = Assembly.GetExecutingAssembly().GetName().Version;
            navEntries.Add(new NavEntry
            {
                Key = "__ABOUT__",
                Title = "About",
                Version = hostVersion != null ? "v" + hostVersion.ToString(3) : "",
                Description = "Loaded modules, theme engine status, and contributor credits.",
                IconGlyph = "\uE946", // Info
                ViewFactory = () => new AboutModulesView(moduleList)
            });
        }

        private UIElement BuildSidebar()
        {
            var container = new Border();
            container.SetResourceReference(Border.BackgroundProperty, ThemeKeys.SidebarBackgroundBrush);

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Brand Header
            var brandPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(16, 16, 14, 14)
            };

            var brandMark = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 11, 0)
            };
            brandMark.SetResourceReference(Border.BackgroundProperty, ThemeKeys.AccentBrush);
            var brandGlyph = UiFactory.IconGlyph("\uE90F", 16); // Repair / Toolkit
            brandGlyph.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.AccentForegroundBrush);
            brandMark.Child = brandGlyph;

            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var appTitle = new TextBlock
            {
                Text = "Stream Tools",
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold
            };
            appTitle.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextPrimaryBrush);

            var appSubtitle = new TextBlock
            {
                Text = "Mix It Up Toolkit",
                FontSize = 11.5
            };
            appSubtitle.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextMutedBrush);

            brandText.Children.Add(appTitle);
            brandText.Children.Add(appSubtitle);
            brandPanel.Children.Add(brandMark);
            brandPanel.Children.Add(brandText);

            Grid.SetRow(brandPanel, 0);
            layout.Children.Add(brandPanel);

            // Module Navigation List
            var navList = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            var navSectionLabel = new TextBlock
            {
                Text = "MODULES",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(18, 2, 12, 6)
            };
            navSectionLabel.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextMutedBrush);
            navList.Children.Add(navSectionLabel);

            NavEntry aboutEntry = null;
            foreach (var entry in navEntries)
            {
                if (entry.Key == "__ABOUT__")
                {
                    aboutEntry = entry;
                    continue;
                }

                var btn = CreateNavButton(entry);
                entry.NavButton = btn;
                navList.Children.Add(btn);
            }

            var navScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = navList
            };
            Grid.SetRow(navScroll, 1);
            layout.Children.Add(navScroll);

            // Bottom Pinned Footer (About + Theme Selector)
            var footer = new StackPanel { Margin = new Thickness(0, 4, 0, 12) };
            footer.Children.Add(new Separator { Margin = new Thickness(14, 4, 14, 8) });

            if (aboutEntry != null)
            {
                var aboutBtn = CreateNavButton(aboutEntry);
                aboutEntry.NavButton = aboutBtn;
                footer.Children.Add(aboutBtn);
            }

            var themeBox = new StackPanel { Margin = new Thickness(14, 10, 14, 0) };
            var themeLabel = new TextBlock
            {
                Text = "Appearance",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2, 0, 0, 5)
            };
            themeLabel.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextMutedBrush);

            PopulateThemeCombo();
            themeCombo.SelectionChanged += (s, e) =>
            {
                if (suppressThemeSelection) return;
                var opt = themeCombo.SelectedItem as ThemeOption;
                if (opt != null)
                    ThemeEngine.Instance.SetTheme(opt.Id, true);
            };

            themeBox.Children.Add(themeLabel);
            themeBox.Children.Add(themeCombo);
            footer.Children.Add(themeBox);

            Grid.SetRow(footer, 2);
            layout.Children.Add(footer);

            container.Child = layout;
            return container;
        }

        private RadioButton CreateNavButton(NavEntry entry)
        {
            var inner = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = UiFactory.IconGlyph(entry.IconGlyph, 14);
            icon.Width = 20;
            icon.Margin = new Thickness(0, 0, 10, 0);

            var label = new TextBlock
            {
                Text = entry.Title,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            inner.Children.Add(icon);
            inner.Children.Add(label);

            var radio = new RadioButton
            {
                GroupName = "StreamToolsSidebarNav",
                Content = inner
            };
            radio.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.NavButtonStyle);

            var captured = entry;
            radio.Checked += (s, e) => SelectEntry(captured);
            return radio;
        }

        private UIElement BuildContentArea()
        {
            // Matches Streamer.bot 1.0+ WPF-UI NavigationView content surface:
            // slightly lighter neutral pane with a rounded top-left corner inside the #202020 shell.
            var surface = new Border
            {
                CornerRadius = new CornerRadius(8, 0, 0, 0),
                BorderThickness = new Thickness(1, 1, 0, 0)
            };
            surface.SetResourceReference(Border.BackgroundProperty, ThemeKeys.ContentBackgroundBrush);
            surface.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top Page Header
            var headerBorder = new Border
            {
                Padding = new Thickness(24, 16, 24, 14),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            headerBorder.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var headerStack = new StackPanel();

            var titleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            var iconPill = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 10, 0)
            };
            iconPill.SetResourceReference(Border.BackgroundProperty, ThemeKeys.AccentSubtleBrush);
            headerIcon.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.AccentBrush);
            iconPill.Child = headerIcon;

            headerTitle.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.PageTitleStyle);
            headerTitle.VerticalAlignment = VerticalAlignment.Center;

            headerVersionBadge.Margin = new Thickness(10, 0, 0, 0);

            titleRow.Children.Add(iconPill);
            titleRow.Children.Add(headerTitle);
            titleRow.Children.Add(headerVersionBadge);

            headerDescription.Margin = new Thickness(40, 4, 0, 0);

            headerStack.Children.Add(titleRow);
            headerStack.Children.Add(headerDescription);
            headerBorder.Child = headerStack;

            Grid.SetRow(headerBorder, 0);
            grid.Children.Add(headerBorder);

            // Module View Host
            contentHost.Margin = new Thickness(24, 16, 24, 18);
            Grid.SetRow(contentHost, 1);
            grid.Children.Add(contentHost);

            surface.Child = grid;
            return surface;
        }

        private void SelectEntry(NavEntry entry)
        {
            if (entry == null)
                return;

            headerIcon.Text = entry.IconGlyph;
            headerTitle.Text = entry.Title;

            var badgeLabel = headerVersionBadge.Child as TextBlock;
            if (!string.IsNullOrWhiteSpace(entry.Version))
            {
                if (badgeLabel != null) badgeLabel.Text = entry.Version;
                headerVersionBadge.Visibility = Visibility.Visible;
            }
            else
            {
                headerVersionBadge.Visibility = Visibility.Collapsed;
            }

            if (!string.IsNullOrWhiteSpace(entry.Description))
            {
                headerDescription.Text = entry.Description;
                headerDescription.Visibility = Visibility.Visible;
            }
            else
            {
                headerDescription.Visibility = Visibility.Collapsed;
            }

            if (entry.CachedView == null)
                entry.CachedView = entry.ViewFactory();

            contentHost.Content = entry.CachedView;
        }

        private void PopulateThemeCombo()
        {
            suppressThemeSelection = true;
            try
            {
                themeCombo.Items.Clear();
                themeCombo.Items.Add(new ThemeOption
                {
                    Id = BuiltInThemes.AutoId,
                    Label = "Auto (Windows)"
                });

                foreach (var provider in ThemeEngine.Instance.AvailableThemes)
                {
                    themeCombo.Items.Add(new ThemeOption
                    {
                        Id = provider.Id,
                        Label = provider.DisplayName
                    });
                }

                string selectedId = ThemeEngine.Instance.SelectedThemeId;
                int matchIndex = 0;
                for (int i = 0; i < themeCombo.Items.Count; i++)
                {
                    var opt = themeCombo.Items[i] as ThemeOption;
                    if (opt != null && string.Equals(opt.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIndex = i;
                        break;
                    }
                }
                themeCombo.SelectedIndex = matchIndex;
            }
            finally
            {
                suppressThemeSelection = false;
            }
        }

        private static string ResolveModuleIcon(string title, ModuleManifest manifest)
        {
            if (manifest != null && !string.IsNullOrWhiteSpace(manifest.Icon))
                return manifest.Icon;

            string name = (title ?? "").ToLowerInvariant();
            if (name.Contains("paywall")) return "\uE72E"; // Lock
            if (name.Contains("shout")) return "\uE789";   // Megaphone
            if (name.Contains("earn")) return "\uE8C7";    // PaymentCard / Ledger
            if (name.Contains("raid")) return "\uE716";    // People
            return "\uE74C";                               // AllApps / Module
        }
    }
}
