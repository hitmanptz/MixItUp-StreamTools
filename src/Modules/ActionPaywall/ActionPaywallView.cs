using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using StreamTools.Core;
using StreamTools.Core.Theming;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class ActionPaywallView : UserControl
    {
        private const string AllGroupsOption = "All groups";
        private const string UngroupedOption = "(Ungrouped)";

        private const int FilterConfiguredOnly = 0;
        private const int FilterAllActions = 1;
        private const int FilterUnconfiguredOnly = 2;

        private sealed class RuleRow
        {
            public string Action { get; set; }
            public string Group { get; set; }
            public string Triggers { get; set; }
            public string Wired { get; set; }
            public string PointsAccess { get; set; }
            public string FreeAccess { get; set; }
            public string RuleSummary { get; set; }
            public string Active { get; set; }
        }

        private readonly ToolContext context;
        private readonly PaywallStore store;

        // Rules editor controls
        private readonly ComboBox editorGroupFilter = new ComboBox { Width = 175 };
        private readonly ComboBox actionPicker = new ComboBox
        {
            IsEditable = true,
            IsTextSearchEnabled = true,
            StaysOpenOnEdit = false
        };
        private readonly CheckBox ruleEnabledCheck = new CheckBox
        {
            Content = "Active",
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        private readonly ComboBox pointsTierCombo = new ComboBox { Width = 225 };
        private readonly ComboBox freeTierCombo = new ComboBox { Width = 225 };
        private readonly Button saveRuleButton = UiFactory.PrimaryButton("Save rule");
        private readonly Button clearEditorButton = UiFactory.SecondaryButton("Clear");

        // Rules table & filter controls
        private readonly TextBox searchBox = new TextBox { Width = 200 };
        private readonly ComboBox showModeCombo = new ComboBox { Width = 205 };
        private readonly ComboBox tableGroupFilter = new ComboBox { Width = 175 };
        private readonly DataGrid grid = UiFactory.CreateDataGrid();
        private readonly Button toggleRuleButton = UiFactory.SecondaryButton("Pause / Enable");
        private readonly Button removeRuleButton = UiFactory.DangerButton("Remove rule");
        private readonly Button refreshButton = UiFactory.SecondaryButton("Refresh actions");
        private readonly TextBlock countLabel = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock rulesStatus = UiFactory.StatusText("Loading...");

        // Settings controls
        private readonly CheckBox enforceDefaultCheck = new CheckBox
        {
            Content = "Apply default paywall rule to unlisted actions"
        };
        private readonly ComboBox defaultPointsCombo = new ComboBox { Width = 230 };
        private readonly ComboBox defaultFreeCombo = new ComboBox { Width = 230 };
        private readonly TextBlock defaultRuleHint = UiFactory.MutedText("");
        private readonly CheckBox bypassBroadcasterCheck = new CheckBox
        {
            Content = "Broadcaster bypasses all paywalls (including Always Paid commands; rewards refunded)"
        };
        private readonly CheckBox bypassModeratorsCheck = new CheckBox
        {
            Content = "Moderators bypass all paywalls"
        };
        private readonly CheckBox bypassVipsCheck = new CheckBox
        {
            Content = "VIPs bypass all paywalls"
        };
        private readonly TextBox rewardDeniedBox = new TextBox();
        private readonly TextBox rewardDisabledBox = new TextBox();
        private readonly TextBox cmdAlwaysPaidBox = new TextBox();
        private readonly TextBox cmdPointsOrSubBox = new TextBox();
        private readonly TextBox cmdSubOnlyBox = new TextBox();
        private readonly Button saveSettingsButton = UiFactory.PrimaryButton("Save settings");
        private readonly Button resetMessagesButton = UiFactory.SecondaryButton("Reset default messages");
        private readonly TextBlock settingsStatus = UiFactory.StatusText("");

        // State
        private PaywallConfig currentConfig = new PaywallConfig();
        private List<DiscoveredAction> discoveredActions = new List<DiscoveredAction>();
        private ActionCatalogResult lastCatalogResult;
        private bool busy;
        private bool initialized;
        private bool suppressGridSelection;
        private bool suppressFilterEvents;
        private string pendingStatusMessage;

        public ActionPaywallView(ToolContext context)
        {
            this.context = context;
            store = new PaywallStore(PaywallStore.GetDefaultPath(context.DataFolder));

            ConfigureAccessibility();
            ConfigureGridColumns();
            InitializeCombos();

            toggleRuleButton.IsEnabled = false;
            removeRuleButton.IsEnabled = false;
            countLabel.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondaryBrush);
            countLabel.Margin = new Thickness(8, 0, 0, 0);

            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = "Rules", Content = BuildRulesPage() });
            tabs.Items.Add(new TabItem { Header = "Settings & Messages", Content = BuildSettingsPage() });
            Content = tabs;

            WireEvents();
        }

        private void ConfigureAccessibility()
        {
            AutomationProperties.SetName(editorGroupFilter, "Filter actions by group");
            AutomationProperties.SetName(actionPicker, "Action name");
            AutomationProperties.SetName(pointsTierCombo, "Channel Points access tier");
            AutomationProperties.SetName(freeTierCombo, "Free access tier (reward refund or command)");
            AutomationProperties.SetName(searchBox, "Search actions");
            AutomationProperties.SetName(showModeCombo, "Display mode");
            AutomationProperties.SetName(tableGroupFilter, "Table group filter");
            AutomationProperties.SetName(defaultPointsCombo, "Default points access tier");
            AutomationProperties.SetName(defaultFreeCombo, "Default free access tier");
            AutomationProperties.SetName(rewardDeniedBox, "Reward denied message");
            AutomationProperties.SetName(rewardDisabledBox, "Reward disabled message");
            AutomationProperties.SetName(cmdAlwaysPaidBox, "Command always paid message");
            AutomationProperties.SetName(cmdPointsOrSubBox, "Command points or sub message");
            AutomationProperties.SetName(cmdSubOnlyBox, "Command sub only message");
        }

        private void ConfigureGridColumns()
        {
            grid.Columns.Add(UiFactory.TextColumn("Action", "Action", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Group", "Group", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Triggers", "Triggers", DataGridLength.Auto));
            grid.Columns.Add(BuildWiredColumn());
            grid.Columns.Add(UiFactory.TextColumn("Points Access", "PointsAccess", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Free Access", "FreeAccess", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Rule Summary", "RuleSummary", new DataGridLength(1, DataGridLengthUnitType.Star)));
            grid.Columns.Add(BuildActiveColumn());
        }

        private static DataGridTextColumn BuildWiredColumn()
        {
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.TextMutedBrush)));

            var wiredTrigger = new DataTrigger { Binding = new Binding("Wired"), Value = "Wired" };
            wiredTrigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.SuccessBrush)));
            style.Triggers.Add(wiredTrigger);

            return new DataGridTextColumn
            {
                Header = "Wired",
                Binding = new Binding("Wired"),
                Width = DataGridLength.Auto,
                IsReadOnly = true,
                ElementStyle = style
            };
        }

        private static DataGridTextColumn BuildActiveColumn()
        {
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.TextMutedBrush)));

            var yesTrigger = new DataTrigger { Binding = new Binding("Active"), Value = "Yes" };
            yesTrigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.SuccessBrush)));
            style.Triggers.Add(yesTrigger);

            var pausedTrigger = new DataTrigger { Binding = new Binding("Active"), Value = "Paused" };
            pausedTrigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.WarningBrush)));
            style.Triggers.Add(pausedTrigger);

            return new DataGridTextColumn
            {
                Header = "Active",
                Binding = new Binding("Active"),
                Width = DataGridLength.Auto,
                IsReadOnly = true,
                ElementStyle = style
            };
        }

        private void InitializeCombos()
        {
            BindTierCombo(pointsTierCombo, PaywallTier.CreatePointsOptions(), PaywallTier.Everyone);
            BindTierCombo(freeTierCombo, PaywallTier.CreateFreeOptions(), PaywallTier.Tier1);
            BindTierCombo(defaultPointsCombo, PaywallTier.CreatePointsOptions(), PaywallTier.Everyone);
            BindTierCombo(defaultFreeCombo, PaywallTier.CreateFreeOptions(), PaywallTier.Tier1);

            showModeCombo.Items.Add("Configured rules");
            showModeCombo.Items.Add("All Mix It Up commands");
            showModeCombo.Items.Add("Unconfigured actions");
            showModeCombo.SelectedIndex = FilterConfiguredOnly;

            editorGroupFilter.Items.Add(AllGroupsOption);
            editorGroupFilter.SelectedIndex = 0;

            tableGroupFilter.Items.Add(AllGroupsOption);
            tableGroupFilter.SelectedIndex = 0;
        }

        private UIElement BuildRulesPage()
        {
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var subtitle = UiFactory.Subtitle(
                "Import the paywall group into each protected command or reward. Wired means a check was received this session. Changes save immediately.",
                new Thickness(0, 0, 0, 10));
            Grid.SetRow(subtitle, 0);
            layout.Children.Add(subtitle);

            var editorCard = BuildRuleEditorCard();
            Grid.SetRow(editorCard, 1);
            layout.Children.Add(editorCard);

            var filterBar = BuildFilterBar();
            Grid.SetRow(filterBar, 2);
            layout.Children.Add(filterBar);

            Grid.SetRow(grid, 3);
            layout.Children.Add(grid);

            var footer = BuildRulesFooter();
            Grid.SetRow(footer, 4);
            layout.Children.Add(footer);

            return layout;
        }

        private UIElement BuildRuleEditorCard()
        {
            var stack = new StackPanel();
            stack.Children.Add(UiFactory.SectionTitle("Add or Edit Paywall Rule", new Thickness(0, 0, 0, 10)));

            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var groupLbl = UiFactory.FieldLabel("Group", new Thickness(0, 0, 8, 0));
            editorGroupFilter.Margin = new Thickness(0, 0, 14, 0);
            var actionLbl = UiFactory.FieldLabel("Action", new Thickness(0, 0, 8, 0));
            actionPicker.Margin = new Thickness(0, 0, 14, 0);

            Grid.SetColumn(groupLbl, 0);
            Grid.SetColumn(editorGroupFilter, 1);
            Grid.SetColumn(actionLbl, 2);
            Grid.SetColumn(actionPicker, 3);
            Grid.SetColumn(ruleEnabledCheck, 4);

            topRow.Children.Add(groupLbl);
            topRow.Children.Add(editorGroupFilter);
            topRow.Children.Add(actionLbl);
            topRow.Children.Add(actionPicker);
            topRow.Children.Add(ruleEnabledCheck);
            stack.Children.Add(topRow);

            var bottomRow = new WrapPanel { Orientation = Orientation.Horizontal };
            bottomRow.Children.Add(UiFactory.FieldLabel("Points access", new Thickness(0, 0, 8, 4)));
            pointsTierCombo.Margin = new Thickness(0, 0, 14, 4);
            bottomRow.Children.Add(pointsTierCombo);

            bottomRow.Children.Add(UiFactory.FieldLabel("Free access", new Thickness(0, 0, 8, 4)));
            freeTierCombo.Margin = new Thickness(0, 0, 14, 4);
            bottomRow.Children.Add(freeTierCombo);

            saveRuleButton.Margin = new Thickness(0, 0, 8, 4);
            clearEditorButton.Margin = new Thickness(0, 0, 0, 4);
            bottomRow.Children.Add(saveRuleButton);
            bottomRow.Children.Add(clearEditorButton);
            stack.Children.Add(bottomRow);

            return UiFactory.Card(stack, new Thickness(14, 12, 14, 10), new Thickness(0, 0, 0, 10));
        }

        private UIElement BuildFilterBar()
        {
            var bar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };

            bar.Children.Add(UiFactory.FieldLabel("Search", new Thickness(0, 0, 8, 4)));
            searchBox.Margin = new Thickness(0, 0, 14, 4);
            bar.Children.Add(searchBox);

            bar.Children.Add(UiFactory.FieldLabel("Show", new Thickness(0, 0, 8, 4)));
            showModeCombo.Margin = new Thickness(0, 0, 14, 4);
            bar.Children.Add(showModeCombo);

            bar.Children.Add(UiFactory.FieldLabel("Group", new Thickness(0, 0, 8, 4)));
            tableGroupFilter.Margin = new Thickness(0, 0, 0, 4);
            bar.Children.Add(tableGroupFilter);

            return bar;
        }

        private UIElement BuildRulesFooter()
        {
            var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };

            var actions = new WrapPanel { Orientation = Orientation.Horizontal };
            toggleRuleButton.Margin = new Thickness(0, 0, 8, 0);
            removeRuleButton.Margin = new Thickness(0, 0, 8, 0);
            refreshButton.Margin = new Thickness(0, 0, 8, 0);
            actions.Children.Add(toggleRuleButton);
            actions.Children.Add(removeRuleButton);
            actions.Children.Add(refreshButton);
            actions.Children.Add(countLabel);

            rulesStatus.Margin = new Thickness(0, 8, 0, 0);
            footer.Children.Add(actions);
            footer.Children.Add(rulesStatus);
            return footer;
        }

        private UIElement BuildSettingsPage()
        {
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };

            // 1. Default Behavior Card
            var defaultStack = new StackPanel();
            defaultStack.Children.Add(UiFactory.SectionTitle("Default Behavior (Unlisted Actions)", new Thickness(0, 0, 0, 10)));
            enforceDefaultCheck.Margin = new Thickness(0, 0, 0, 10);
            defaultStack.Children.Add(enforceDefaultCheck);

            var defaultTierRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            defaultTierRow.Children.Add(UiFactory.FieldLabel("Default Points access", new Thickness(0, 0, 8, 4)));
            defaultPointsCombo.Margin = new Thickness(0, 0, 16, 4);
            defaultTierRow.Children.Add(defaultPointsCombo);
            defaultTierRow.Children.Add(UiFactory.FieldLabel("Default Free access", new Thickness(0, 0, 8, 4)));
            defaultFreeCombo.Margin = new Thickness(0, 0, 0, 4);
            defaultTierRow.Children.Add(defaultFreeCombo);
            defaultStack.Children.Add(defaultTierRow);
            defaultStack.Children.Add(defaultRuleHint);

            stack.Children.Add(UiFactory.Card(defaultStack, new Thickness(14), new Thickness(0, 0, 0, 12)));

            // 2. Role Bypasses Card
            var bypassStack = new StackPanel();
            bypassStack.Children.Add(UiFactory.SectionTitle("Role Bypasses", new Thickness(0, 0, 0, 10)));
            bypassBroadcasterCheck.Margin = new Thickness(0, 0, 0, 8);
            bypassModeratorsCheck.Margin = new Thickness(0, 0, 0, 8);
            bypassStack.Children.Add(bypassBroadcasterCheck);
            bypassStack.Children.Add(bypassModeratorsCheck);
            bypassStack.Children.Add(bypassVipsCheck);

            stack.Children.Add(UiFactory.Card(bypassStack, new Thickness(14), new Thickness(0, 0, 0, 12)));

            // 3. Chat Denial Messages Card
            var msgStack = new StackPanel();
            msgStack.Children.Add(UiFactory.SectionTitle("Chat Denial Messages", new Thickness(0, 0, 0, 6)));
            msgStack.Children.Add(UiFactory.MutedText(
                "Placeholders: {user}, {action}, {tier}, {pointsTier}, {freeTier}. Leave a field empty to deny without sending a chat message.",
                new Thickness(0, 0, 0, 12)));

            var msgGrid = new Grid();
            msgGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            msgGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            AddMessageRow(msgGrid, 0, "Reward denied (tier too low)", rewardDeniedBox);
            AddMessageRow(msgGrid, 1, "Reward disabled (points blocked)", rewardDisabledBox);
            AddMessageRow(msgGrid, 2, "Command denied (always paid)", cmdAlwaysPaidBox);
            AddMessageRow(msgGrid, 3, "Command denied (points or sub)", cmdPointsOrSubBox);
            AddMessageRow(msgGrid, 4, "Command denied (sub only)", cmdSubOnlyBox);
            msgStack.Children.Add(msgGrid);

            stack.Children.Add(UiFactory.Card(msgStack, new Thickness(14), new Thickness(0, 0, 0, 6)));

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = stack
            };
            Grid.SetRow(scroll, 0);
            outer.Children.Add(scroll);

            var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            saveSettingsButton.Margin = new Thickness(0, 0, 8, 0);
            btnRow.Children.Add(saveSettingsButton);
            btnRow.Children.Add(resetMessagesButton);
            settingsStatus.Margin = new Thickness(0, 8, 0, 0);
            footer.Children.Add(btnRow);
            footer.Children.Add(settingsStatus);

            Grid.SetRow(footer, 1);
            outer.Children.Add(footer);

            return outer;
        }

        private static void AddMessageRow(Grid grid, int row, string labelText, TextBox textBox)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = UiFactory.FieldLabel(labelText, new Thickness(0, 0, 12, 8));
            textBox.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(label, row);
            Grid.SetColumn(label, 0);
            Grid.SetRow(textBox, row);
            Grid.SetColumn(textBox, 1);
            grid.Children.Add(label);
            grid.Children.Add(textBox);
        }

        private void WireEvents()
        {
            Loaded += async (sender, e) =>
            {
                if (initialized) return;
                initialized = true;
                await RunRulesOperationAsync(() => ReloadAllAsync(), "Loading rules and Mix It Up commands...");
            };

            refreshButton.Click += async (sender, e) => await RunRulesOperationAsync(() => ReloadAllAsync(), "Refreshing...");

            editorGroupFilter.SelectionChanged += (sender, e) =>
            {
                if (!suppressFilterEvents)
                    PopulateActionPicker(actionPicker.Text);
            };

            searchBox.TextChanged += (sender, e) => RenderGrid();
            showModeCombo.SelectionChanged += (sender, e) =>
            {
                if (!suppressFilterEvents) RenderGrid();
            };
            tableGroupFilter.SelectionChanged += (sender, e) =>
            {
                if (!suppressFilterEvents) RenderGrid();
            };

            saveRuleButton.Click += async (sender, e) => await SaveRuleAsync();
            clearEditorButton.Click += (sender, e) => ClearEditor();

            actionPicker.SelectionChanged += (sender, e) =>
            {
                if (suppressFilterEvents) return;
                var chosen = actionPicker.SelectedItem as string;
                if (string.IsNullOrWhiteSpace(chosen)) return;
                var discovered = FindDiscoveredAction(chosen);
                var existing = FindRuleForAction(chosen, discovered != null ? discovered.Id : "");
                if (existing != null)
                {
                    SelectTier(pointsTierCombo, existing.MinPointsTier);
                    SelectTier(freeTierCombo, existing.MinFreeTier);
                    ruleEnabledCheck.IsChecked = existing.Enabled;
                }
            };
            actionPicker.PreviewKeyDown += async (sender, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if (!busy) await SaveRuleAsync();
            };

            grid.SelectionChanged += (sender, e) =>
            {
                if (suppressGridSelection) return;
                SyncSelectionToEditor();
            };
            grid.MouseDoubleClick += (sender, e) =>
            {
                if (grid.SelectedItem is RuleRow)
                {
                    SyncSelectionToEditor();
                    pointsTierCombo.Focus();
                }
            };

            toggleRuleButton.Click += async (sender, e) => await ToggleSelectedRuleAsync();
            removeRuleButton.Click += async (sender, e) => await RemoveSelectedRuleAsync();

            enforceDefaultCheck.Checked += (sender, e) => UpdateDefaultRuleControls();
            enforceDefaultCheck.Unchecked += (sender, e) => UpdateDefaultRuleControls();
            defaultPointsCombo.SelectionChanged += (sender, e) => UpdateDefaultRuleControls();
            defaultFreeCombo.SelectionChanged += (sender, e) => UpdateDefaultRuleControls();

            saveSettingsButton.Click += async (sender, e) => await SaveSettingsAsync();
            resetMessagesButton.Click += (sender, e) => ResetDefaultMessages();
        }

        private async Task ReloadAllAsync()
        {
            var loaded = await Task.Run(() =>
            {
                var config = store.Load();
                var catalog = context.GetActions();
                return new Tuple<PaywallConfig, ActionCatalogResult>(config, catalog);
            });

            if (Dispatcher.HasShutdownStarted) return;

            currentConfig = loaded.Item1;
            lastCatalogResult = loaded.Item2;
            discoveredActions = lastCatalogResult.Actions;

            PopulateGroupFilters();
            PopulateActionPicker(actionPicker.Text);
            PopulateSettingsControls(currentConfig.Settings);
            RenderGrid();

            int ruleCount = currentConfig.Rules.Count;
            int actionCount = discoveredActions.Count;
            countLabel.Text = ruleCount + (ruleCount == 1 ? " rule" : " rules") +
                " · " + actionCount + (actionCount == 1 ? " action found" : " actions found");

            if (!string.IsNullOrWhiteSpace(lastCatalogResult.Warning))
            {
                pendingStatusMessage = lastCatalogResult.Warning;
            }
            else if (actionCount == 0)
            {
                pendingStatusMessage = "No Mix It Up commands detected. You can still type command names above.";
            }
            else if (ruleCount == 0)
            {
                pendingStatusMessage = "No paywall rules yet. Pick a command above or switch 'Show' to 'All Mix It Up commands' to add one.";
            }
            else
            {
                pendingStatusMessage = "Rules and actions are up to date.";
            }
        }

        private void PopulateGroupFilters()
        {
            suppressFilterEvents = true;
            try
            {
                string prevEditorGroup = editorGroupFilter.SelectedItem as string ?? AllGroupsOption;
                string prevTableGroup = tableGroupFilter.SelectedItem as string ?? AllGroupsOption;

                var groups = discoveredActions
                    .Select(a => a.Group)
                    .Where(g => !string.IsNullOrWhiteSpace(g))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                bool hasUngrouped = discoveredActions.Any(a => string.IsNullOrWhiteSpace(a.Group));

                FillGroupCombo(editorGroupFilter, groups, hasUngrouped, prevEditorGroup);
                FillGroupCombo(tableGroupFilter, groups, hasUngrouped, prevTableGroup);
            }
            finally
            {
                suppressFilterEvents = false;
            }
        }

        private static void FillGroupCombo(ComboBox combo, List<string> groups, bool hasUngrouped, string previous)
        {
            combo.Items.Clear();
            combo.Items.Add(AllGroupsOption);
            if (hasUngrouped)
                combo.Items.Add(UngroupedOption);
            foreach (var g in groups)
                combo.Items.Add(g);

            int idx = combo.Items.IndexOf(previous);
            combo.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private void PopulateActionPicker(string preserveText)
        {
            suppressFilterEvents = true;
            try
            {
                string selectedGroup = editorGroupFilter.SelectedItem as string ?? AllGroupsOption;
                var names = discoveredActions
                    .Where(a => MatchesGroup(a.Group, selectedGroup))
                    .Select(a => a.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                actionPicker.Items.Clear();
                foreach (var name in names)
                    actionPicker.Items.Add(name);

                actionPicker.Text = preserveText ?? "";
            }
            finally
            {
                suppressFilterEvents = false;
            }
        }

        private void RenderGrid()
        {
            string previousSelectedAction = GetSelectedActionName();

            var discoveredById = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);
            var discoveredByName = new Dictionary<string, DiscoveredAction>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in discoveredActions)
            {
                if (!string.IsNullOrWhiteSpace(action.Id) && !discoveredById.ContainsKey(action.Id))
                    discoveredById[action.Id] = action;
                if (!string.IsNullOrWhiteSpace(action.Name) && !discoveredByName.ContainsKey(action.Name))
                    discoveredByName[action.Name] = action;
            }

            var rulesById = new Dictionary<string, PaywallRule>(StringComparer.OrdinalIgnoreCase);
            var rulesByName = new Dictionary<string, PaywallRule>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in currentConfig.Rules)
            {
                if (!string.IsNullOrWhiteSpace(rule.ActionId) && !rulesById.ContainsKey(rule.ActionId))
                    rulesById[rule.ActionId] = rule;
                if (!string.IsNullOrWhiteSpace(rule.ActionName) && !rulesByName.ContainsKey(rule.ActionName))
                    rulesByName[rule.ActionName] = rule;
            }

            int mode = showModeCombo.SelectedIndex;
            string groupFilter = tableGroupFilter.SelectedItem as string ?? AllGroupsOption;
            string query = (searchBox.Text ?? "").Trim();

            var rows = new List<Tuple<string, DiscoveredAction, PaywallRule>>();
            var addedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (mode == FilterConfiguredOnly || mode == FilterAllActions)
            {
                foreach (var rule in currentConfig.Rules)
                {
                    DiscoveredAction discovered = null;
                    if (!string.IsNullOrWhiteSpace(rule.ActionId))
                        discoveredById.TryGetValue(rule.ActionId, out discovered);
                    if (discovered == null)
                        discoveredByName.TryGetValue(rule.ActionName, out discovered);

                    string displayName = discovered != null ? discovered.Name : rule.ActionName;
                    addedNames.Add(displayName);
                    addedNames.Add(rule.ActionName);
                    rows.Add(new Tuple<string, DiscoveredAction, PaywallRule>(displayName, discovered, rule));
                }
            }

            if (mode == FilterAllActions || mode == FilterUnconfiguredOnly)
            {
                foreach (var action in discoveredActions)
                {
                    if (addedNames.Contains(action.Name))
                        continue;

                    PaywallRule rule = null;
                    if (!string.IsNullOrWhiteSpace(action.Id))
                        rulesById.TryGetValue(action.Id, out rule);
                    if (rule == null)
                        rulesByName.TryGetValue(action.Name, out rule);

                    if (mode == FilterUnconfiguredOnly && rule != null)
                        continue;

                    addedNames.Add(action.Name);
                    rows.Add(new Tuple<string, DiscoveredAction, PaywallRule>(action.Name, action, rule));
                }
            }

            var ordered = rows
                .OrderBy(r => r.Item2 != null ? r.Item2.Group : "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Item1, StringComparer.OrdinalIgnoreCase);

            var displayRows = new List<RuleRow>();
            foreach (var item in ordered)
            {
                string actionName = item.Item1;
                var discovered = item.Item2;
                var rule = item.Item3;

                string group = discovered != null ? discovered.Group : "";
                if (!MatchesGroup(group, groupFilter))
                    continue;

                string triggers = discovered != null ? discovered.TriggersLabel : "—";
                string wired = discovered != null ? discovered.WiringLabel : "Unknown";
                string pointsCol = rule != null ? PaywallTier.FormatShortPoints(rule.MinPointsTier) : "—";
                string freeCol = rule != null ? PaywallTier.FormatShortFree(rule.MinFreeTier) : "—";
                string summaryCol = rule != null
                    ? PaywallTier.DescribeRule(rule.MinPointsTier, rule.MinFreeTier)
                    : (currentConfig.Settings.EnforceDefaultRule
                        ? "Default: " + PaywallTier.DescribeRule(currentConfig.Settings.DefaultMinPointsTier, currentConfig.Settings.DefaultMinFreeTier)
                        : "No rule (allowed)");
                string activeCol = rule != null ? (rule.Enabled ? "Yes" : "Paused") : "—";

                if (!string.IsNullOrEmpty(query) &&
                    actionName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    group.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    summaryCol.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    wired.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                displayRows.Add(new RuleRow
                {
                    Action = actionName,
                    Group = string.IsNullOrWhiteSpace(group) ? "—" : group,
                    Triggers = triggers,
                    Wired = wired,
                    PointsAccess = pointsCol,
                    FreeAccess = freeCol,
                    RuleSummary = summaryCol,
                    Active = activeCol
                });
            }

            suppressGridSelection = true;
            try
            {
                grid.ItemsSource = displayRows;
                grid.SelectedItem = null;

                if (!string.IsNullOrEmpty(previousSelectedAction))
                {
                    var match = displayRows.FirstOrDefault(r =>
                        string.Equals(r.Action, previousSelectedAction, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                        grid.SelectedItem = match;
                }
            }
            finally
            {
                suppressGridSelection = false;
            }

            UpdateRowActionButtons();
        }

        private void SyncSelectionToEditor()
        {
            UpdateRowActionButtons();

            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName))
                return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");

            actionPicker.Text = actionName;
            if (rule != null)
            {
                SelectTier(pointsTierCombo, rule.MinPointsTier);
                SelectTier(freeTierCombo, rule.MinFreeTier);
                ruleEnabledCheck.IsChecked = rule.Enabled;
            }
            else
            {
                SelectTier(pointsTierCombo, currentConfig.Settings.DefaultMinPointsTier);
                SelectTier(freeTierCombo, currentConfig.Settings.DefaultMinFreeTier);
                ruleEnabledCheck.IsChecked = true;
            }
        }

        private void UpdateRowActionButtons()
        {
            string selected = GetSelectedActionName();
            var discovered = FindDiscoveredAction(selected);
            var rule = FindRuleForAction(selected, discovered != null ? discovered.Id : "");

            bool hasRule = !busy && rule != null;
            toggleRuleButton.IsEnabled = hasRule;
            removeRuleButton.IsEnabled = hasRule;
            toggleRuleButton.Content = rule != null
                ? (rule.Enabled ? "Pause rule" : "Enable rule")
                : "Pause / Enable";
        }

        private async Task SaveRuleAsync()
        {
            string actionName = (actionPicker.Text ?? "").Trim();
            int minPoints = GetSelectedTier(pointsTierCombo, PaywallTier.Everyone);
            int minFree = GetSelectedTier(freeTierCombo, PaywallTier.Tier1);
            bool enabled = ruleEnabledCheck.IsChecked == true;

            await RunRulesOperationAsync(async () =>
            {
                if (string.IsNullOrWhiteSpace(actionName))
                    throw new InvalidOperationException("Select or enter a Mix It Up command name.");

                var discovered = FindDiscoveredAction(actionName);
                var rule = new PaywallRule
                {
                    ActionName = discovered != null ? discovered.Name : actionName,
                    ActionId = discovered != null ? discovered.Id : "",
                    MinPointsTier = minPoints,
                    MinFreeTier = minFree,
                    Enabled = enabled
                };

                bool updated = await Task.Run(() => store.UpsertRule(rule));
                await ReloadAllAsync();
                pendingStatusMessage = (updated ? "Updated rule for " : "Added paywall rule for ") + rule.ActionName + ".";
            }, "Saving rule...");
        }

        private async Task ToggleSelectedRuleAsync()
        {
            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName)) return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");
            if (rule == null) return;

            bool nextState = !rule.Enabled;
            await RunRulesOperationAsync(async () =>
            {
                await Task.Run(() => store.SetRuleEnabled(rule.ActionName, rule.ActionId, nextState));
                await ReloadAllAsync();
                pendingStatusMessage = (nextState ? "Enabled" : "Paused") + " paywall rule for " + rule.ActionName + ".";
            }, nextState ? "Enabling rule..." : "Pausing rule...");
        }

        private async Task RemoveSelectedRuleAsync()
        {
            string actionName = GetSelectedActionName();
            if (string.IsNullOrWhiteSpace(actionName)) return;

            var discovered = FindDiscoveredAction(actionName);
            var rule = FindRuleForAction(actionName, discovered != null ? discovered.Id : "");
            if (rule == null) return;

            if (!ThemedDialogs.ShowConfirm(
                this,
                "Remove paywall rule",
                "Remove paywall rule for \"" + rule.ActionName + "\"?",
                "Remove",
                "Cancel",
                true))
            {
                return;
            }

            await RunRulesOperationAsync(async () =>
            {
                bool removed = await Task.Run(() => store.RemoveRule(rule.ActionName, rule.ActionId));
                await ReloadAllAsync();
                pendingStatusMessage = removed
                    ? "Removed paywall rule for " + rule.ActionName + "."
                    : "Rule was already removed.";
            }, "Removing rule...");
        }

        private void ClearEditor()
        {
            actionPicker.Text = "";
            SelectTier(pointsTierCombo, PaywallTier.Everyone);
            SelectTier(freeTierCombo, PaywallTier.Tier1);
            ruleEnabledCheck.IsChecked = true;
            grid.SelectedItem = null;
            UpdateRowActionButtons();
            actionPicker.Focus();
        }

        private void PopulateSettingsControls(PaywallSettings settings)
        {
            enforceDefaultCheck.IsChecked = settings.EnforceDefaultRule;
            SelectTier(defaultPointsCombo, settings.DefaultMinPointsTier);
            SelectTier(defaultFreeCombo, settings.DefaultMinFreeTier);
            bypassBroadcasterCheck.IsChecked = settings.BypassBroadcaster;
            bypassModeratorsCheck.IsChecked = settings.BypassModerators;
            bypassVipsCheck.IsChecked = settings.BypassVips;
            rewardDeniedBox.Text = settings.RewardDeniedMessage ?? "";
            rewardDisabledBox.Text = settings.RewardDisabledMessage ?? "";
            cmdAlwaysPaidBox.Text = settings.CommandAlwaysPaidMessage ?? "";
            cmdPointsOrSubBox.Text = settings.CommandPointsOrSubMessage ?? "";
            cmdSubOnlyBox.Text = settings.CommandSubOnlyMessage ?? "";
            UpdateDefaultRuleControls();
        }

        private void UpdateDefaultRuleControls()
        {
            bool enforce = enforceDefaultCheck.IsChecked == true;
            defaultPointsCombo.IsEnabled = enforce && !busy;
            defaultFreeCombo.IsEnabled = enforce && !busy;

            if (enforce)
            {
                int pts = GetSelectedTier(defaultPointsCombo, PaywallTier.Everyone);
                int free = GetSelectedTier(defaultFreeCombo, PaywallTier.Tier1);
                defaultRuleHint.Text = "Unlisted actions will enforce: " + PaywallTier.DescribeRule(pts, free) + ".";
            }
            else
            {
                defaultRuleHint.Text = "Unlisted actions run normally without paywall checks.";
            }
        }

        private void ResetDefaultMessages()
        {
            rewardDeniedBox.Text = PaywallSettings.DefaultRewardDeniedMessage;
            rewardDisabledBox.Text = PaywallSettings.DefaultRewardDisabledMessage;
            cmdAlwaysPaidBox.Text = PaywallSettings.DefaultCommandAlwaysPaidMessage;
            cmdPointsOrSubBox.Text = PaywallSettings.DefaultCommandPointsOrSubMessage;
            cmdSubOnlyBox.Text = PaywallSettings.DefaultCommandSubOnlyMessage;
            UiFactory.SetStatus(settingsStatus, "Default message templates restored. Click Save settings to apply.", StatusTone.Normal);
        }

        private async Task SaveSettingsAsync()
        {
            var nextSettings = new PaywallSettings
            {
                EnforceDefaultRule = enforceDefaultCheck.IsChecked == true,
                DefaultMinPointsTier = GetSelectedTier(defaultPointsCombo, PaywallTier.Everyone),
                DefaultMinFreeTier = GetSelectedTier(defaultFreeCombo, PaywallTier.Tier1),
                BypassBroadcaster = bypassBroadcasterCheck.IsChecked == true,
                BypassModerators = bypassModeratorsCheck.IsChecked == true,
                BypassVips = bypassVipsCheck.IsChecked == true,
                RewardDeniedMessage = (rewardDeniedBox.Text ?? "").Trim(),
                RewardDisabledMessage = (rewardDisabledBox.Text ?? "").Trim(),
                CommandAlwaysPaidMessage = (cmdAlwaysPaidBox.Text ?? "").Trim(),
                CommandPointsOrSubMessage = (cmdPointsOrSubBox.Text ?? "").Trim(),
                CommandSubOnlyMessage = (cmdSubOnlyBox.Text ?? "").Trim()
            };

            if (busy || Dispatcher.HasShutdownStarted) return;
            busy = true;
            SetBusyControls(false);
            UiFactory.SetStatus(settingsStatus, "Saving settings...", StatusTone.Normal);
            try
            {
                await Task.Run(() => store.SaveSettings(nextSettings));
                await ReloadAllAsync();
                if (!Dispatcher.HasShutdownStarted)
                {
                    UiFactory.SetStatus(settingsStatus, "Settings saved.", StatusTone.Success);
                    UiFactory.SetStatus(rulesStatus, "Settings updated.", StatusTone.Normal);
                }
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(settingsStatus, ex.Message, StatusTone.Error);
            }
            finally
            {
                busy = false;
                if (!Dispatcher.HasShutdownStarted) SetBusyControls(true);
            }
        }

        private async Task RunRulesOperationAsync(Func<Task> operation, string message)
        {
            if (busy || Dispatcher.HasShutdownStarted) return;
            busy = true;
            SetBusyControls(false);
            UiFactory.SetStatus(rulesStatus, message, StatusTone.Normal);
            pendingStatusMessage = "Done.";
            try
            {
                await operation();
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(rulesStatus, pendingStatusMessage, StatusTone.Normal);
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(rulesStatus, ex.Message, StatusTone.Error);
            }
            finally
            {
                busy = false;
                if (!Dispatcher.HasShutdownStarted) SetBusyControls(true);
            }
        }

        private void SetBusyControls(bool enabled)
        {
            editorGroupFilter.IsEnabled = enabled;
            actionPicker.IsEnabled = enabled;
            ruleEnabledCheck.IsEnabled = enabled;
            pointsTierCombo.IsEnabled = enabled;
            freeTierCombo.IsEnabled = enabled;
            saveRuleButton.IsEnabled = enabled;
            clearEditorButton.IsEnabled = enabled;
            refreshButton.IsEnabled = enabled;
            saveSettingsButton.IsEnabled = enabled;
            resetMessagesButton.IsEnabled = enabled;
            enforceDefaultCheck.IsEnabled = enabled;
            bypassBroadcasterCheck.IsEnabled = enabled;
            bypassModeratorsCheck.IsEnabled = enabled;
            bypassVipsCheck.IsEnabled = enabled;
            rewardDeniedBox.IsEnabled = enabled;
            rewardDisabledBox.IsEnabled = enabled;
            cmdAlwaysPaidBox.IsEnabled = enabled;
            cmdPointsOrSubBox.IsEnabled = enabled;
            cmdSubOnlyBox.IsEnabled = enabled;
            UpdateDefaultRuleControls();
            UpdateRowActionButtons();
        }

        private string GetSelectedActionName()
        {
            var row = grid.SelectedItem as RuleRow;
            return row == null ? "" : (row.Action ?? "");
        }

        private DiscoveredAction FindDiscoveredAction(string actionName)
        {
            if (string.IsNullOrWhiteSpace(actionName))
                return null;
            return discoveredActions.FirstOrDefault(a =>
                string.Equals(a.Name, actionName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private PaywallRule FindRuleForAction(string actionName, string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionName) && string.IsNullOrWhiteSpace(actionId))
                return null;
            return currentConfig.FindRule(actionId, actionName, "");
        }

        private static bool MatchesGroup(string actionGroup, string filter)
        {
            if (string.IsNullOrEmpty(filter) || filter == AllGroupsOption)
                return true;
            if (filter == UngroupedOption)
                return string.IsNullOrWhiteSpace(actionGroup);
            return string.Equals(actionGroup ?? "", filter, StringComparison.OrdinalIgnoreCase);
        }

        private static void BindTierCombo(ComboBox combo, IList<TierOption> options, int defaultValue)
        {
            combo.Items.Clear();
            foreach (var option in options)
                combo.Items.Add(option);
            SelectTier(combo, defaultValue);
        }

        private static void SelectTier(ComboBox combo, int value)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                var option = combo.Items[i] as TierOption;
                if (option != null && option.Value == value)
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }

        private static int GetSelectedTier(ComboBox combo, int fallback)
        {
            var option = combo.SelectedItem as TierOption;
            return option != null ? option.Value : fallback;
        }
    }
}
