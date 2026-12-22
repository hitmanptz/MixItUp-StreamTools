using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using StreamTools.Core.Theming;

namespace StreamTools.Core
{
    public sealed class AboutModulesView : UserControl
    {
        private sealed class ModuleRow
        {
            public string Module { get; set; }
            public string Version { get; set; }
            public string Author { get; set; }
            public string Collaborators { get; set; }
        }

        private readonly TextBlock activeThemeValue = new TextBlock();

        public AboutModulesView(IEnumerable<IToolModule> modules)
        {
            var moduleList = modules.ToList();

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top summary KPI cards
            var hostVersion = Assembly.GetExecutingAssembly().GetName().Version;
            var kpiStrip = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };

            var hostVersionBlock = new TextBlock { Text = hostVersion != null ? "v" + hostVersion.ToString(3) : "v2.0.0" };
            var modulesCountBlock = new TextBlock { Text = moduleList.Count.ToString() };
            activeThemeValue.Text = ThemeEngine.Instance.ActiveTheme.DisplayName;

            kpiStrip.Children.Add(UiFactory.KpiCard("Host Version", hostVersionBlock, new Thickness(0, 0, 10, 6)));
            kpiStrip.Children.Add(UiFactory.KpiCard("Loaded Modules", modulesCountBlock, new Thickness(0, 0, 10, 6)));
            kpiStrip.Children.Add(UiFactory.KpiCard("Active Theme", activeThemeValue, new Thickness(0, 0, 10, 6)));

            Grid.SetRow(kpiStrip, 0);
            root.Children.Add(kpiStrip);

            // Modules table card
            var grid = UiFactory.CreateDataGrid();
            grid.Columns.Add(UiFactory.TextColumn("Module", "Module", new DataGridLength(1.4, DataGridLengthUnitType.Star)));
            grid.Columns.Add(UiFactory.TextColumn("Version", "Version", new DataGridLength(96)));
            grid.Columns.Add(UiFactory.TextColumn("Author", "Author", new DataGridLength(1.1, DataGridLengthUnitType.Star)));
            grid.Columns.Add(UiFactory.TextColumn("Collaborators", "Collaborators", new DataGridLength(1.5, DataGridLengthUnitType.Star)));
            grid.ItemsSource = BuildRows(moduleList);

            Grid.SetRow(grid, 1);
            root.Children.Add(grid);

            // Footer info
            var footer = UiFactory.MutedText(
                string.Format(
                    "StreamTools Host v{0} · {1} module(s) loaded · WPF Fluent Theme Engine ({2} registered theme(s))",
                    hostVersion,
                    moduleList.Count,
                    ThemeEngine.Instance.AvailableThemes.Count),
                new Thickness(0, 12, 0, 0));

            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;

            EventHandler<IThemeProvider> onThemeChanged = (sender, theme) =>
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke((Action)(() =>
                {
                    activeThemeValue.Text = theme.DisplayName;
                }));
            };

            Loaded += (s, e) => ThemeEngine.Instance.ThemeChanged += onThemeChanged;
            Unloaded += (s, e) => ThemeEngine.Instance.ThemeChanged -= onThemeChanged;
        }

        private static List<ModuleRow> BuildRows(IEnumerable<IToolModule> modules)
        {
            var rows = new List<ModuleRow>();
            foreach (var module in modules)
            {
                var manifest = module.Manifest ?? new ModuleManifest { Name = module.Title };
                var collaborators = manifest.Collaborators != null && manifest.Collaborators.Count > 0
                    ? string.Join(", ", manifest.Collaborators)
                    : "—";

                rows.Add(new ModuleRow
                {
                    Module = string.IsNullOrWhiteSpace(manifest.Name) ? module.Title : manifest.Name,
                    Version = string.IsNullOrWhiteSpace(manifest.Version) ? "—" : manifest.Version,
                    Author = string.IsNullOrWhiteSpace(manifest.Author) ? "—" : manifest.Author,
                    Collaborators = collaborators
                });
            }
            return rows;
        }
    }
}
