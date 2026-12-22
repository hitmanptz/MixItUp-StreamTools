using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using StreamTools.Core;
using StreamTools.Core.Theming;

namespace StreamTools.Modules.EarningsTracker
{
    public sealed class EarningsTrackerView : UserControl
    {
        private const string CurrentMonthSentinel = "__CURRENT__";
        private const string AllTimeSentinel = "__ALL__";

        private const string PlatformFilterAll = "All Platforms";
        private const string PlatformFilterUnmatched = "Unmatched Donations";

        private sealed class MonthFilterOption
        {
            public string Value { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private sealed class AliasListItem
        {
            public string AliasKey { get; set; }
            public string TargetName { get; set; }
            public override string ToString() => AliasKey + "  →  " + TargetName;
        }

        private sealed class ViewerRow
        {
            public string EntryId { get; set; }
            public string Viewer { get; set; }
            public string CreatedIn { get; set; }
            public string Platforms { get; set; }
            public string SubsResubs { get; set; }
            public string GiftedSubs { get; set; }
            public long Bits { get; set; }
            public long Kicks { get; set; }
            public string Donations { get; set; }
            public string SuperChats { get; set; }
            public DateTime? LastActivity { get; set; }
        }

        private readonly ToolContext context;
        private readonly EarningsStore store;

        // Overview KPI values
        private readonly TextBlock summaryViewersValue = new TextBlock();
        private readonly TextBlock summarySubsValue = new TextBlock();
        private readonly TextBlock summaryGiftedValue = new TextBlock();
        private readonly TextBlock summaryBitsValue = new TextBlock();
        private readonly TextBlock summaryDonationsValue = new TextBlock();

        // Filters
        private readonly ComboBox monthFilterCombo = new ComboBox { Width = 175 };
        private readonly ComboBox platformFilterCombo = new ComboBox { Width = 165 };
        private readonly TextBox searchBox = new TextBox { Width = 180 };
        private readonly Button refreshButton = UiFactory.SecondaryButton("Refresh");

        private readonly DataGrid grid = UiFactory.CreateDataGrid();

        private readonly Button detailsButton = UiFactory.SecondaryButton("View Details");
        private readonly Button mergeButton = UiFactory.SecondaryButton("Merge Viewer...");
        private readonly Button manualEntryButton = UiFactory.PrimaryButton("Add Manual Entry...");
        private readonly Button deleteEntryButton = UiFactory.DangerButton("Delete Entry");
        private readonly Button exportCsvButton = UiFactory.SecondaryButton("Export CSV");
        private readonly TextBlock overviewStatus = UiFactory.StatusText("Loading earnings history...");

        // Settings controls
        private readonly CheckBox ignoreTestsCheck = new CheckBox
        {
            Content = "Ignore test events (isTest = true)"
        };
        private readonly CheckBox ignoreGiftBombSubsCheck = new CheckBox
        {
            Content = "Skip individual Twitch Gift Sub events marked fromGiftBomb (prevents double-counting when Gift Bomb is connected)"
        };
        private readonly ListBox aliasesList = new ListBox { Height = 156 };
        private readonly Button removeAliasButton = UiFactory.DangerButton("Remove Selected Alias");
        private readonly Button saveSettingsButton = UiFactory.PrimaryButton("Save Settings");
        private readonly TextBlock settingsStatus = UiFactory.StatusText("");

        // State
        private EarningsData currentData = new EarningsData();
        private List<ViewerEarningEntry> activeMonthEntries = new List<ViewerEarningEntry>();
        private List<ViewerEarningEntry> visibleEntries = new List<ViewerEarningEntry>();
        private string selectedMonthValue = CurrentMonthSentinel;
        private bool suppressFilterEvents;
        private bool busy;
        private bool initialized;

        public EarningsTrackerView(ToolContext context)
        {
            this.context = context;
            store = new EarningsStore(EarningsStore.GetDefaultPath(context.DataFolder));

            AutomationProperties.SetName(monthFilterCombo, "Filter by month");
            AutomationProperties.SetName(platformFilterCombo, "Filter by platform");
            AutomationProperties.SetName(searchBox, "Find viewer");
            AutomationProperties.SetName(aliasesList, "Saved viewer aliases");

            detailsButton.IsEnabled = false;
            mergeButton.IsEnabled = false;
            deleteEntryButton.IsEnabled = false;
            removeAliasButton.IsEnabled = false;

            ConfigureGridColumns();
            InitializePlatformFilter();

            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = "Monthly Tracker", Content = BuildOverviewLayout() });
            tabs.Items.Add(new TabItem { Header = "Settings", Content = BuildSettingsLayout() });
            Content = tabs;

            WireEvents();
            Loaded += async (s, e) =>
            {
                if (initialized) return;
                initialized = true;
                await ReloadAsync();
            };
        }

        private void ConfigureGridColumns()
        {
            grid.Columns.Add(UiFactory.TextColumn("Viewer", "Viewer", new DataGridLength(1.2, DataGridLengthUnitType.Star)));
            grid.Columns.Add(UiFactory.TextColumn("Created In", "CreatedIn", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Platforms", "Platforms", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Subs / Resubs", "SubsResubs", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Gifted Subs", "GiftedSubs", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Bits", "Bits", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Kicks", "Kicks", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Donations", "Donations", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Super Chats", "SuperChats", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Last Activity", "LastActivity", DataGridLength.Auto, "g"));
        }

        private void InitializePlatformFilter()
        {
            string[] items =
            {
                PlatformFilterAll,
                EarningsPlatform.Twitch,
                EarningsPlatform.Kick,
                EarningsPlatform.YouTube,
                EarningsPlatform.Streamlabs,
                EarningsPlatform.StreamElements,
                EarningsPlatform.Kofi,
                EarningsPlatform.Patreon,
                PlatformFilterUnmatched
            };
            foreach (string item in items)
                platformFilterCombo.Items.Add(item);
            platformFilterCombo.SelectedIndex = 0;
        }

        private UIElement BuildOverviewLayout()
        {
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var subtitle = UiFactory.Subtitle(
                "Monthly viewer support ledger across Twitch, Kick, YouTube, Streamlabs, StreamElements, Ko-fi & Patreon. Previous months are never deleted. Double-click a viewer for full event breakdown.",
                new Thickness(0, 0, 0, 10));
            Grid.SetRow(subtitle, 0);
            layout.Children.Add(subtitle);

            var strip = BuildSummaryStrip();
            Grid.SetRow(strip, 1);
            layout.Children.Add(strip);

            var filterBar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 8)
            };
            filterBar.Children.Add(UiFactory.FieldLabel("Month", new Thickness(0, 0, 8, 4)));
            monthFilterCombo.Margin = new Thickness(0, 0, 14, 4);
            filterBar.Children.Add(monthFilterCombo);

            filterBar.Children.Add(UiFactory.FieldLabel("Platform", new Thickness(0, 0, 8, 4)));
            platformFilterCombo.Margin = new Thickness(0, 0, 14, 4);
            filterBar.Children.Add(platformFilterCombo);

            filterBar.Children.Add(UiFactory.FieldLabel("Find viewer", new Thickness(0, 0, 8, 4)));
            searchBox.Margin = new Thickness(0, 0, 10, 4);
            filterBar.Children.Add(searchBox);

            refreshButton.Margin = new Thickness(0, 0, 0, 4);
            filterBar.Children.Add(refreshButton);

            Grid.SetRow(filterBar, 2);
            layout.Children.Add(filterBar);

            Grid.SetRow(grid, 3);
            layout.Children.Add(grid);

            var actionBar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 10, 0, 0)
            };
            manualEntryButton.Margin = new Thickness(0, 0, 8, 0);
            detailsButton.Margin = new Thickness(0, 0, 8, 0);
            mergeButton.Margin = new Thickness(0, 0, 8, 0);
            deleteEntryButton.Margin = new Thickness(0, 0, 8, 0);
            actionBar.Children.Add(manualEntryButton);
            actionBar.Children.Add(detailsButton);
            actionBar.Children.Add(mergeButton);
            actionBar.Children.Add(deleteEntryButton);
            actionBar.Children.Add(exportCsvButton);

            Grid.SetRow(actionBar, 4);
            layout.Children.Add(actionBar);

            overviewStatus.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(overviewStatus, 5);
            layout.Children.Add(overviewStatus);

            return layout;
        }

        private UIElement BuildSummaryStrip()
        {
            var strip = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };

            strip.Children.Add(UiFactory.KpiCard("Supporters", summaryViewersValue, new Thickness(0, 0, 10, 6)));
            strip.Children.Add(UiFactory.KpiCard("Subs / Resubs", summarySubsValue, new Thickness(0, 0, 10, 6)));
            strip.Children.Add(UiFactory.KpiCard("Gifted Subs", summaryGiftedValue, new Thickness(0, 0, 10, 6)));
            strip.Children.Add(UiFactory.KpiCard("Bits & Kicks", summaryBitsValue, new Thickness(0, 0, 10, 6)));
            strip.Children.Add(UiFactory.KpiCard("Donations & Supers", summaryDonationsValue, new Thickness(0, 0, 0, 6)));

            return strip;
        }

        private UIElement BuildSettingsLayout()
        {
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };

            // Card 1: Tracking options
            var trackingStack = new StackPanel();
            trackingStack.Children.Add(UiFactory.SectionTitle("Trigger & Deduplication Options", new Thickness(0, 0, 0, 10)));
            ignoreTestsCheck.Margin = new Thickness(0, 0, 0, 8);
            trackingStack.Children.Add(ignoreTestsCheck);
            trackingStack.Children.Add(ignoreGiftBombSubsCheck);
            stack.Children.Add(UiFactory.Card(trackingStack, new Thickness(14), new Thickness(0, 0, 0, 12)));

            // Card 2: Saved aliases
            var aliasStack = new StackPanel();
            aliasStack.Children.Add(UiFactory.SectionTitle("Saved Cross-Platform / Donation Aliases", new Thickness(0, 0, 0, 6)));
            aliasStack.Children.Add(UiFactory.MutedText(
                "Aliases are created when you merge two viewers with \"Remember alias\" checked, allowing future months to link them automatically.",
                new Thickness(0, 0, 0, 10)));
            aliasStack.Children.Add(aliasesList);
            removeAliasButton.HorizontalAlignment = HorizontalAlignment.Left;
            removeAliasButton.Margin = new Thickness(0, 10, 0, 0);
            aliasStack.Children.Add(removeAliasButton);
            stack.Children.Add(UiFactory.Card(aliasStack, new Thickness(14), new Thickness(0, 0, 0, 6)));

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = stack
            };
            Grid.SetRow(scroll, 0);
            outer.Children.Add(scroll);

            var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            saveSettingsButton.HorizontalAlignment = HorizontalAlignment.Left;
            settingsStatus.Margin = new Thickness(0, 8, 0, 0);
            footer.Children.Add(saveSettingsButton);
            footer.Children.Add(settingsStatus);
            Grid.SetRow(footer, 1);
            outer.Children.Add(footer);

            return outer;
        }

        private void WireEvents()
        {
            refreshButton.Click += async (s, e) => await ReloadAsync();
            monthFilterCombo.SelectionChanged += (s, e) =>
            {
                if (suppressFilterEvents) return;
                var opt = monthFilterCombo.SelectedItem as MonthFilterOption;
                selectedMonthValue = opt == null ? CurrentMonthSentinel : opt.Value;
                RenderMonthView();
            };
            platformFilterCombo.SelectionChanged += (s, e) =>
            {
                if (suppressFilterEvents) return;
                RenderMonthView();
            };
            searchBox.TextChanged += (s, e) => RenderMonthView();

            grid.SelectionChanged += (s, e) => UpdateActionButtons();
            grid.MouseDoubleClick += (s, e) =>
            {
                if (grid.SelectedItem is ViewerRow)
                    OpenSelectedDetails();
            };

            detailsButton.Click += (s, e) => OpenSelectedDetails();
            mergeButton.Click += (s, e) => OpenMergeDialog();
            manualEntryButton.Click += (s, e) => OpenManualEntryDialog();
            deleteEntryButton.Click += (s, e) => DeleteSelectedEntry();
            exportCsvButton.Click += (s, e) => ExportVisibleToCsv();

            aliasesList.SelectionChanged += (s, e) => removeAliasButton.IsEnabled = aliasesList.SelectedItem != null;
            removeAliasButton.Click += (s, e) => RemoveSelectedAlias();
            saveSettingsButton.Click += (s, e) => SaveSettingsFromUi();
        }

        private async Task ReloadAsync()
        {
            if (busy || Dispatcher.HasShutdownStarted) return;
            busy = true;
            refreshButton.IsEnabled = false;
            UiFactory.SetStatus(overviewStatus, "Loading earnings history...", StatusTone.Normal);

            try
            {
                var loaded = await Task.Run(() => store.Load());
                if (Dispatcher.HasShutdownStarted) return;

                currentData = loaded;
                PopulateMonthDropdown();
                PopulateSettingsUi(currentData.Settings);
                RenderMonthView();
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(overviewStatus, ex.Message, StatusTone.Error);
            }
            finally
            {
                busy = false;
                if (!Dispatcher.HasShutdownStarted)
                    refreshButton.IsEnabled = true;
            }
        }

        private void PopulateMonthDropdown()
        {
            suppressFilterEvents = true;
            try
            {
                string currentMonthKey = EarningsMonth.CurrentMonthKey();
                var available = EarningsStore.GetAvailableMonthKeys(currentData.Entries);

                monthFilterCombo.Items.Clear();
                monthFilterCombo.Items.Add(new MonthFilterOption
                {
                    Value = CurrentMonthSentinel,
                    Label = "Current Month"
                });

                foreach (string monthKey in available)
                {
                    if (string.Equals(monthKey, currentMonthKey, StringComparison.OrdinalIgnoreCase))
                        continue;

                    monthFilterCombo.Items.Add(new MonthFilterOption
                    {
                        Value = monthKey,
                        Label = EarningsMonth.FormatMonthLabel(monthKey)
                    });
                }

                monthFilterCombo.Items.Add(new MonthFilterOption
                {
                    Value = AllTimeSentinel,
                    Label = "All Time"
                });

                int matchIndex = 0;
                for (int i = 0; i < monthFilterCombo.Items.Count; i++)
                {
                    var opt = monthFilterCombo.Items[i] as MonthFilterOption;
                    if (opt != null && string.Equals(opt.Value, selectedMonthValue, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIndex = i;
                        break;
                    }
                }
                monthFilterCombo.SelectedIndex = matchIndex;
                var selectedOpt = monthFilterCombo.SelectedItem as MonthFilterOption;
                selectedMonthValue = selectedOpt == null ? CurrentMonthSentinel : selectedOpt.Value;
            }
            finally
            {
                suppressFilterEvents = false;
            }
        }

        private void RenderMonthView()
        {
            var settings = currentData.Settings ?? new EarningsSettings();
            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            string effectiveMonthKey = string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase)
                ? EarningsMonth.CurrentMonthKey()
                : selectedMonthValue;

            if (isAllTime)
            {
                activeMonthEntries = EarningsStore.BuildAllTimeRollup(currentData.Entries, settings);
            }
            else
            {
                activeMonthEntries = currentData.Entries
                    .Where(e => string.Equals(e.MonthKey, effectiveMonthKey, StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Clone())
                    .ToList();
            }

            string platformFilter = Convert.ToString(platformFilterCombo.SelectedItem) ?? PlatformFilterAll;
            string search = (searchBox.Text ?? "").Trim();

            visibleEntries = activeMonthEntries
                .Where(e => MatchesPlatformFilter(e, platformFilter))
                .Where(e => MatchesSearchFilter(e, search))
                .OrderByDescending(e => e.LastAt)
                .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            UpdateSummaryCards(visibleEntries);

            var rows = new List<ViewerRow>();
            foreach (var entry in visibleEntries)
            {
                string subsText = entry.FormatSelfSubsSummary();
                string giftedText = entry.FormatGiftedSubsSummary();
                string donationsText = ViewerEarningEntry.FormatCurrencyMap(entry.DonationsByCurrency);
                string superChatsText = ViewerEarningEntry.FormatCurrencyMap(entry.SuperChatsByCurrency);

                rows.Add(new ViewerRow
                {
                    EntryId = entry.Id,
                    Viewer = entry.DisplayName,
                    CreatedIn = entry.CreatedPlatform,
                    Platforms = entry.PlatformsDisplay,
                    SubsResubs = string.IsNullOrEmpty(subsText) ? null : subsText,
                    GiftedSubs = string.IsNullOrEmpty(giftedText) ? null : giftedText,
                    Bits = entry.Bits,
                    Kicks = entry.Kicks,
                    Donations = string.IsNullOrEmpty(donationsText) ? null : donationsText,
                    SuperChats = string.IsNullOrEmpty(superChatsText) ? null : superChatsText,
                    LastActivity = entry.LastAt == default(DateTimeOffset) ? (DateTime?)null : entry.LastAt.LocalDateTime
                });
            }

            grid.ItemsSource = rows;
            UpdateActionButtons();

            string periodLabel = isAllTime
                ? "All Time"
                : EarningsMonth.FormatMonthLabel(effectiveMonthKey);

            int totalEvents = visibleEntries.Sum(e => e.Events == null ? 0 : e.Events.Count);
            int totalStoredMonths = EarningsStore.GetAvailableMonthKeys(currentData.Entries).Count;

            if (currentData.Entries.Count == 0)
            {
                UiFactory.SetStatus(
                    overviewStatus,
                    "No earnings recorded yet. Import the matching StreamTools actions into your Mix It Up event commands or click Add Manual Entry.",
                    StatusTone.Normal);
            }
            else if (visibleEntries.Count == 0)
            {
                UiFactory.SetStatus(
                    overviewStatus,
                    "No matching entries for " + periodLabel + ". (" + totalStoredMonths + " archived month" + (totalStoredMonths == 1 ? "" : "s") + " preserved.)",
                    StatusTone.Normal);
            }
            else
            {
                int unmatchedCount = visibleEntries.Count(e => e.IsUnmatchedDonation);
                string unmatchedHint = unmatchedCount > 0
                    ? " · " + unmatchedCount + " unmatched donation" + (unmatchedCount == 1 ? "" : "s") + " (use Merge Viewer to link)"
                    : "";
                UiFactory.SetStatus(
                    overviewStatus,
                    periodLabel + " · " + visibleEntries.Count + " viewer" + (visibleEntries.Count == 1 ? "" : "s") +
                    " · " + totalEvents + " event" + (totalEvents == 1 ? "" : "s") +
                    " · " + totalStoredMonths + " month" + (totalStoredMonths == 1 ? "" : "s") + " archived" + unmatchedHint,
                    StatusTone.Normal);
            }
        }

        private void UpdateSummaryCards(IList<ViewerEarningEntry> entries)
        {
            summaryViewersValue.Text = entries.Count.ToString("N0", CultureInfo.CurrentCulture);

            var totalSelfSubs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var totalGiftedSubs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var totalMoney = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            long totalBits = 0;
            long totalKicks = 0;

            foreach (var entry in entries)
            {
                foreach (var kv in entry.GetCombinedSelfSubsByTier())
                    AddInt(totalSelfSubs, kv.Key, kv.Value);
                foreach (var kv in entry.GiftedSubsByTier)
                    AddInt(totalGiftedSubs, kv.Key, kv.Value);

                totalBits += entry.Bits;
                totalKicks += entry.Kicks;

                foreach (var kv in entry.DonationsByCurrency)
                    AddDecimal(totalMoney, kv.Key, kv.Value);
                foreach (var kv in entry.SuperChatsByCurrency)
                    AddDecimal(totalMoney, kv.Key, kv.Value);
            }

            string subsSummary = ViewerEarningEntry.FormatTierBreakdown(totalSelfSubs);
            summarySubsValue.Text = string.IsNullOrEmpty(subsSummary) ? "0" : subsSummary;

            string giftedSummary = ViewerEarningEntry.FormatTierBreakdown(totalGiftedSubs);
            summaryGiftedValue.Text = string.IsNullOrEmpty(giftedSummary) ? "0" : giftedSummary;

            var bitsParts = new List<string>();
            if (totalBits > 0) bitsParts.Add(totalBits.ToString("N0", CultureInfo.CurrentCulture) + " bits");
            if (totalKicks > 0) bitsParts.Add(totalKicks.ToString("N0", CultureInfo.CurrentCulture) + " kicks");
            summaryBitsValue.Text = bitsParts.Count == 0 ? "0" : string.Join(" · ", bitsParts);

            string moneySummary = ViewerEarningEntry.FormatCurrencyMap(totalMoney);
            summaryDonationsValue.Text = string.IsNullOrEmpty(moneySummary) ? "—" : moneySummary;
        }

        private static bool MatchesPlatformFilter(ViewerEarningEntry entry, string platformFilter)
        {
            if (string.IsNullOrWhiteSpace(platformFilter) ||
                string.Equals(platformFilter, PlatformFilterAll, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(platformFilter, PlatformFilterUnmatched, StringComparison.OrdinalIgnoreCase))
                return entry.IsUnmatchedDonation;

            return string.Equals(entry.CreatedPlatform, platformFilter, StringComparison.OrdinalIgnoreCase) ||
                entry.Platforms.Any(p => string.Equals(p, platformFilter, StringComparison.OrdinalIgnoreCase));
        }

        private static bool MatchesSearchFilter(ViewerEarningEntry entry, string search)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;

            if (entry.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.CreatedPlatform.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.PlatformsDisplay.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.NormalizedNames.Any(n => n.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (entry.PlatformUserIds.Values.Any(id => id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (entry.FormatSelfSubsSummary().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (entry.FormatGiftedSubsSummary().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;

            return false;
        }

        private ViewerEarningEntry GetSelectedEntry()
        {
            var row = grid.SelectedItem as ViewerRow;
            if (row == null || string.IsNullOrWhiteSpace(row.EntryId))
                return null;

            return visibleEntries.FirstOrDefault(e => string.Equals(e.Id, row.EntryId, StringComparison.OrdinalIgnoreCase));
        }

        private void UpdateActionButtons()
        {
            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            var selected = GetSelectedEntry();

            detailsButton.IsEnabled = selected != null;
            mergeButton.IsEnabled = !isAllTime && selected != null && activeMonthEntries.Count >= 2;
            deleteEntryButton.IsEnabled = !isAllTime && selected != null;
            exportCsvButton.IsEnabled = visibleEntries.Count > 0;
        }

        private void OpenSelectedDetails()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            bool isAllTime = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase);
            var dialog = new ViewerDetailsDialog(store, selected, isAllTime);
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            dialog.ShowDialog();
            if (dialog.DataChanged)
            {
                var _ = ReloadAsync();
            }
        }

        private void OpenMergeDialog()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            var candidates = activeMonthEntries
                .Where(e => !string.Equals(e.Id, selected.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (candidates.Count == 0) return;

            var dialog = new MergeViewerDialog(selected, candidates);
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                store.MergeEntries(selected.Id, dialog.SelectedTargetEntryId, dialog.RememberAlias);
                var _ = ReloadAsync();
            }
            catch (Exception ex)
            {
                ThemedDialogs.ShowError(this, "Merge Failed", ex.Message);
            }
        }

        private void OpenManualEntryDialog()
        {
            string defaultMonth = string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase)
                ? EarningsMonth.CurrentMonthKey()
                : selectedMonthValue;

            var dialog = new ManualEarningDialog(defaultMonth, "USD");
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            if (dialog.ShowDialog() != true || dialog.Result == null)
                return;

            try
            {
                store.Record(dialog.Result);
                var _ = ReloadAsync();
            }
            catch (Exception ex)
            {
                ThemedDialogs.ShowError(this, "Save Failed", ex.Message);
            }
        }

        private void DeleteSelectedEntry()
        {
            var selected = GetSelectedEntry();
            if (selected == null) return;

            if (!ThemedDialogs.ShowConfirm(
                this,
                "Delete Monthly Entry",
                "Delete the monthly entry for \"" + selected.DisplayName + "\" (" + EarningsMonth.FormatMonthLabel(selected.MonthKey) + ")? This removes all events logged for this viewer in that month.",
                "Delete",
                "Cancel",
                true))
            {
                return;
            }

            try
            {
                store.DeleteEntry(selected.Id);
                var _ = ReloadAsync();
            }
            catch (Exception ex)
            {
                ThemedDialogs.ShowError(this, "Delete Failed", ex.Message);
            }
        }

        private void ExportVisibleToCsv()
        {
            if (visibleEntries.Count == 0) return;

            string periodSlug = string.Equals(selectedMonthValue, AllTimeSentinel, StringComparison.OrdinalIgnoreCase)
                ? "all-time"
                : string.Equals(selectedMonthValue, CurrentMonthSentinel, StringComparison.OrdinalIgnoreCase)
                    ? EarningsMonth.CurrentMonthKey()
                    : selectedMonthValue;

            var dialog = new SaveFileDialog
            {
                Title = "Export Earnings CSV",
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = "earnings-" + periodSlug + ".csv"
            };

            var owner = Window.GetWindow(this);
            if (dialog.ShowDialog(owner) != true)
                return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Month,Viewer,CreatedIn,Platforms,SubsAndResubs,GiftedSubs,Bits,Kicks,Donations,SuperChats,LastActivity");

                foreach (var e in visibleEntries)
                {
                    string monthText = string.Equals(e.MonthKey, "ALL", StringComparison.OrdinalIgnoreCase)
                        ? "All Time"
                        : EarningsMonth.FormatMonthLabel(e.MonthKey);

                    sb.Append(CsvEscape(monthText)).Append(',');
                    sb.Append(CsvEscape(e.DisplayName)).Append(',');
                    sb.Append(CsvEscape(e.CreatedPlatform)).Append(',');
                    sb.Append(CsvEscape(e.PlatformsDisplay)).Append(',');
                    sb.Append(CsvEscape(e.FormatSelfSubsSummary())).Append(',');
                    sb.Append(CsvEscape(e.FormatGiftedSubsSummary())).Append(',');
                    sb.Append(e.Bits.ToString(CultureInfo.InvariantCulture)).Append(',');
                    sb.Append(e.Kicks.ToString(CultureInfo.InvariantCulture)).Append(',');
                    sb.Append(CsvEscape(ViewerEarningEntry.FormatCurrencyMap(e.DonationsByCurrency))).Append(',');
                    sb.Append(CsvEscape(ViewerEarningEntry.FormatCurrencyMap(e.SuperChatsByCurrency))).Append(',');
                    sb.AppendLine(CsvEscape(e.LastAt == default(DateTimeOffset) ? "" : e.LastAt.ToLocalTime().ToString("s", CultureInfo.InvariantCulture)));
                }

                File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(false));
                UiFactory.SetStatus(
                    overviewStatus,
                    "Exported " + visibleEntries.Count + " rows to " + Path.GetFileName(dialog.FileName) + ".",
                    StatusTone.Success);
            }
            catch (Exception ex)
            {
                ThemedDialogs.ShowError(this, "Export Failed", ex.Message);
            }
        }

        private void PopulateSettingsUi(EarningsSettings settings)
        {
            if (settings == null) settings = new EarningsSettings();

            ignoreTestsCheck.IsChecked = settings.IgnoreTestEvents;
            ignoreGiftBombSubsCheck.IsChecked = settings.IgnoreTwitchGiftSubFromGiftBomb;

            aliasesList.Items.Clear();
            foreach (var kv in settings.ViewerAliases.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                aliasesList.Items.Add(new AliasListItem
                {
                    AliasKey = kv.Key,
                    TargetName = kv.Value
                });
            }
            removeAliasButton.IsEnabled = false;
        }

        private void SaveSettingsFromUi()
        {
            try
            {
                var updated = currentData.Settings.Clone();
                updated.IgnoreTestEvents = ignoreTestsCheck.IsChecked == true;
                updated.IgnoreTwitchGiftSubFromGiftBomb = ignoreGiftBombSubsCheck.IsChecked == true;
                updated.Normalize();

                store.SaveSettings(updated);
                currentData.Settings = updated;

                UiFactory.SetStatus(settingsStatus, "Settings saved.", StatusTone.Success);
                RenderMonthView();
            }
            catch (Exception ex)
            {
                UiFactory.SetStatus(settingsStatus, ex.Message, StatusTone.Error);
            }
        }

        private void RemoveSelectedAlias()
        {
            var item = aliasesList.SelectedItem as AliasListItem;
            if (item == null) return;

            try
            {
                if (store.RemoveAlias(item.AliasKey))
                {
                    currentData.Settings.ViewerAliases.Remove(item.AliasKey);
                    PopulateSettingsUi(currentData.Settings);
                    UiFactory.SetStatus(settingsStatus, "Removed alias \"" + item.AliasKey + "\".", StatusTone.Success);
                }
            }
            catch (Exception ex)
            {
                UiFactory.SetStatus(settingsStatus, ex.Message, StatusTone.Error);
            }
        }

        private static string CsvEscape(string value)
        {
            string text = value ?? "";
            if (text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            return text;
        }

        private static void AddInt(IDictionary<string, int> map, string key, int delta)
        {
            if (delta <= 0) return;
            int current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }

        private static void AddDecimal(IDictionary<string, decimal> map, string key, decimal delta)
        {
            if (delta <= 0m) return;
            decimal current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }
    }
}
