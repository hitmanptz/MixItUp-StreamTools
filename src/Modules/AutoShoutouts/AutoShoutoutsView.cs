using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using StreamTools.Core;
using StreamTools.Core.Theming;

namespace StreamTools.Modules.AutoShoutouts
{
    public sealed class AutoShoutoutsView : UserControl
    {
        private readonly ToolContext context;
        private readonly AutoShoutoutsStore store;
        private readonly TextBox login = new TextBox { MaxLength = 26 };
        private readonly Button add = UiFactory.PrimaryButton("Add");
        private readonly Button remove = UiFactory.DangerButton("Remove selected");
        private readonly Button refresh = UiFactory.SecondaryButton("Refresh");
        private readonly TextBlock count = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock status = UiFactory.StatusText("Loading...");
        private readonly DataGrid grid = UiFactory.CreateDataGrid();

        private bool busy;
        private bool initialized;
        private string successMessage;

        public AutoShoutoutsView(ToolContext context)
        {
            this.context = context;
            store = new AutoShoutoutsStore(Path.Combine(context.DataFolder, "PeterTTX_Data", "auto_shoutout.json"));

            remove.IsEnabled = false;
            AutomationProperties.SetName(login, "Twitch username");
            count.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondaryBrush);
            count.Margin = new Thickness(8, 0, 0, 0);

            grid.Columns.Add(UiFactory.TextColumn("Streamer", "Name", new DataGridLength(1.6, DataGridLengthUnitType.Star)));
            grid.Columns.Add(UiFactory.TextColumn("Twitch User ID", "Id", new DataGridLength(1, DataGridLengthUnitType.Star)));

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var subtitle = UiFactory.Subtitle(
                "Give your regulars an automatic shoutout. Changes save immediately.",
                new Thickness(0, 0, 0, 12));
            Grid.SetRow(subtitle, 0);
            root.Children.Add(subtitle);

            // Add streamer card
            var entryGrid = new Grid();
            entryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            entryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            entryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var userLabel = UiFactory.FieldLabel("Twitch username", new Thickness(0, 0, 12, 0));
            login.Margin = new Thickness(0, 0, 10, 0);
            add.MinWidth = 84;

            Grid.SetColumn(userLabel, 0);
            Grid.SetColumn(login, 1);
            Grid.SetColumn(add, 2);
            entryGrid.Children.Add(userLabel);
            entryGrid.Children.Add(login);
            entryGrid.Children.Add(add);

            var entryCard = UiFactory.Card(entryGrid, new Thickness(14, 12, 14, 12), new Thickness(0, 0, 0, 12));
            Grid.SetRow(entryCard, 1);
            root.Children.Add(entryCard);

            Grid.SetRow(grid, 2);
            root.Children.Add(grid);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 12, 0, 0)
            };
            remove.Margin = new Thickness(0, 0, 8, 0);
            refresh.Margin = new Thickness(0, 0, 8, 0);
            actions.Children.Add(remove);
            actions.Children.Add(refresh);
            actions.Children.Add(count);
            Grid.SetRow(actions, 3);
            root.Children.Add(actions);

            status.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(status, 4);
            root.Children.Add(status);

            Content = root;

            Loaded += async (sender, e) =>
            {
                if (initialized) return;
                initialized = true;
                await RunAsync(() => ReloadAsync(), "Loading...");
            };
            refresh.Click += async (sender, e) => await RunAsync(() => ReloadAsync(), "Refreshing...");
            add.Click += async (sender, e) => await AddAsync();
            login.KeyDown += async (sender, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                if (!busy) await AddAsync();
            };
            grid.SelectionChanged += (sender, e) => remove.IsEnabled = !busy && grid.SelectedItem is ToolUser;
            remove.Click += async (sender, e) =>
            {
                var selected = grid.SelectedItem as ToolUser;
                if (selected == null) return;

                if (!ThemedDialogs.ShowConfirm(
                    this,
                    "Remove streamer",
                    "Remove " + selected.Name + " from Auto Shoutouts?",
                    "Remove",
                    "Cancel",
                    true))
                {
                    return;
                }

                string id = selected.Id;
                await RunAsync(async () =>
                {
                    bool changed = await Task.Run(() => store.Remove(id));
                    await ReloadAsync();
                    successMessage = changed ? "Streamer removed." : "Streamer was already removed.";
                }, "Removing...");
            };
        }

        private async Task AddAsync()
        {
            string input = (login.Text ?? "").Trim().TrimStart('@').ToLowerInvariant();
            await RunAsync(async () =>
            {
                if (!Regex.IsMatch(input, "^[a-z0-9_]{1,25}$"))
                    throw new InvalidOperationException("Enter a Twitch username, such as PeterTTX (not a URL).");

                var user = await Task.Run(() => context.FindByLogin(input));
                if (user == null || string.IsNullOrWhiteSpace(user.Id))
                    throw new InvalidOperationException("Twitch user not found in Mix It Up. Check the name and Developer API connection.");

                bool changed = await Task.Run(() => store.Add(user.Id));
                if (!Dispatcher.HasShutdownStarted)
                    login.Clear();

                await ReloadAsync();
                successMessage = changed ? "Added " + user.Name + "." : user.Name + " is already on the list.";
            }, "Adding...");

            if (!Dispatcher.HasShutdownStarted)
                login.Focus();
        }

        private async Task ReloadAsync()
        {
            var rows = await Task.Run(() =>
            {
                var users = new List<ToolUser>();
                foreach (string id in store.Load())
                {
                    ToolUser user = null;
                    try { user = context.FindById(id); }
                    catch (Exception ex) { context.LogError("Name lookup failed for " + id + ": " + ex.Message); }
                    users.Add(new ToolUser(id, user == null || string.IsNullOrWhiteSpace(user.Name)
                        ? "[Name unavailable]" : user.Name));
                }
                return users.OrderBy(user => user.Name, StringComparer.OrdinalIgnoreCase).ToList();
            });

            if (Dispatcher.HasShutdownStarted)
                return;

            grid.ItemsSource = rows;
            count.Text = rows.Count + (rows.Count == 1 ? " streamer" : " streamers");
            successMessage = rows.Count == 0
                ? "Your list is empty. Add a streamer above."
                : "List is up to date.";
        }

        private async Task RunAsync(Func<Task> operation, string message)
        {
            if (busy || Dispatcher.HasShutdownStarted) return;
            busy = true;
            add.IsEnabled = remove.IsEnabled = refresh.IsEnabled = login.IsEnabled = false;
            UiFactory.SetStatus(status, message, StatusTone.Normal);
            successMessage = "Done.";
            try
            {
                await operation();
                if (!Dispatcher.HasShutdownStarted)
                    UiFactory.SetStatus(status, successMessage, StatusTone.Normal);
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
                {
                    add.IsEnabled = refresh.IsEnabled = login.IsEnabled = true;
                    remove.IsEnabled = grid.SelectedItem is ToolUser;
                }
            }
        }
    }
}
