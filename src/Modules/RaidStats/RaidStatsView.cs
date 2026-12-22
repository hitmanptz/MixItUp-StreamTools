using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using StreamTools.Core;
using StreamTools.Core.Theming;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidStatsView : UserControl
    {
        private sealed class RaidRow
        {
            public string Streamer { get; set; }
            public long RaidsSent { get; set; }
            public long RaidsReceived { get; set; }
            public long ViewersSent { get; set; }
            public long ViewersReceived { get; set; }
            public DateTime? LastSent { get; set; }
            public DateTime? LastReceived { get; set; }
            public string TwitchId { get; set; }
        }

        private readonly ToolContext context;
        private readonly RaidHistoryStore store;
        private readonly Button refresh = UiFactory.SecondaryButton("Refresh");
        private readonly TextBox search = new TextBox { Width = 240 };
        private readonly TextBlock status = UiFactory.StatusText("Loading raid history...");
        private readonly DataGrid grid = UiFactory.CreateDataGrid();

        private List<RaidSummary> summaries = new List<RaidSummary>();
        private bool busy;
        private bool initialized;

        public RaidStatsView(ToolContext context)
        {
            this.context = context;
            store = new RaidHistoryStore(Path.Combine(context.DataFolder, "raid_history.json"));

            AutomationProperties.SetName(search, "Find streamer");

            grid.Columns.Add(UiFactory.TextColumn("Streamer", "Streamer", new DataGridLength(1.4, DataGridLengthUnitType.Star)));
            grid.Columns.Add(UiFactory.TextColumn("Raids Sent", "RaidsSent", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Raids Received", "RaidsReceived", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Viewers Sent", "ViewersSent", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Viewers Received", "ViewersReceived", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Last Sent", "LastSent", DataGridLength.Auto, "g"));
            grid.Columns.Add(UiFactory.TextColumn("Last Received", "LastReceived", DataGridLength.Auto, "g"));
            grid.Columns.Add(UiFactory.TextColumn("Twitch ID", "TwitchId", DataGridLength.Auto));

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var subtitle = UiFactory.Subtitle(
                "Lifetime raid history · private to this window. Click a column heading to sort.",
                new Thickness(0, 0, 0, 12));
            Grid.SetRow(subtitle, 0);
            root.Children.Add(subtitle);

            var toolbar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 12)
            };
            toolbar.Children.Add(UiFactory.FieldLabel("Find streamer", new Thickness(0, 0, 10, 0)));
            search.Margin = new Thickness(0, 0, 10, 0);
            toolbar.Children.Add(search);
            toolbar.Children.Add(refresh);

            Grid.SetRow(toolbar, 1);
            root.Children.Add(toolbar);

            Grid.SetRow(grid, 2);
            root.Children.Add(grid);

            status.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(status, 3);
            root.Children.Add(status);

            Content = root;

            Loaded += async (sender, e) =>
            {
                if (initialized) return;
                initialized = true;
                await ReloadAsync();
            };
            refresh.Click += async (sender, e) => await ReloadAsync();
            search.TextChanged += (sender, e) => RenderRows();
        }

        private async Task ReloadAsync()
        {
            if (busy || Dispatcher.HasShutdownStarted) return;
            busy = true;
            refresh.IsEnabled = false;
            UiFactory.SetStatus(status, "Loading raid history...", StatusTone.Normal);
            try
            {
                var records = await Task.Run(() => store.Load());
                if (Dispatcher.HasShutdownStarted) return;
                summaries = RaidSummary.FromRecords(records);
                RenderRows();

                string msg = records.Count == 0
                    ? "No raids recorded yet. Connect your Incoming Raid and Raid Ended actions to start tracking."
                    : summaries.Count + " streamers · " + records.Count + " raids recorded since " +
                        records.Min(record => record.At).ToLocalTime().ToString("g") + ". Viewers are totals, not unique people.";
                UiFactory.SetStatus(status, msg, StatusTone.Normal);
            }
            catch (Exception ex)
            {
                context.LogError(ex.ToString());
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(status, ex.Message, StatusTone.Error);
            }
            finally
            {
                busy = false;
                if (!Dispatcher.HasShutdownStarted)
                    refresh.IsEnabled = true;
            }
        }

        private void RenderRows()
        {
            string filter = (search.Text ?? "").Trim();
            var rows = summaries
                .Where(row =>
                    row.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    row.UserId.IndexOf(filter, StringComparison.Ordinal) >= 0)
                .Select(row => new RaidRow
                {
                    Streamer = row.Name,
                    RaidsSent = row.Sent,
                    RaidsReceived = row.Received,
                    ViewersSent = row.ViewersSent,
                    ViewersReceived = row.ViewersReceived,
                    LastSent = row.LastSent.HasValue ? (DateTime?)row.LastSent.Value.LocalDateTime : null,
                    LastReceived = row.LastReceived.HasValue ? (DateTime?)row.LastReceived.Value.LocalDateTime : null,
                    TwitchId = row.UserId
                })
                .ToList();

            grid.ItemsSource = rows;
        }
    }
}
