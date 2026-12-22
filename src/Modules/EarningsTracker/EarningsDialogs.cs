using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using StreamTools.Core.Theming;

namespace StreamTools.Modules.EarningsTracker
{
    internal sealed class ViewerDetailsDialog : ThemedWindow
    {
        private sealed class EventRow
        {
            public string EventId { get; set; }
            public DateTime DateTimeLocal { get; set; }
            public string Platform { get; set; }
            public string Event { get; set; }
            public string Tier { get; set; }
            public int? Quantity { get; set; }
            public string BitsKicks { get; set; }
            public string Amount { get; set; }
            public string SourceName { get; set; }
            public string Note { get; set; }
        }

        private readonly EarningsStore store;
        private readonly string entryId;
        private readonly bool readOnlyMode;
        private readonly TextBlock headerLabel = new TextBlock { FontSize = 17, FontWeight = FontWeights.SemiBold };
        private readonly TextBlock metaLabel = UiFactory.MutedText("");
        private readonly DataGrid grid = UiFactory.CreateDataGrid();
        private readonly Button deleteEventButton = UiFactory.DangerButton("Delete Selected Event");
        private readonly Button closeButton = UiFactory.SecondaryButton("Close");

        private ViewerEarningEntry entry;

        public bool DataChanged { get; private set; }

        public ViewerDetailsDialog(EarningsStore store, ViewerEarningEntry entry, bool readOnlyMode)
        {
            this.store = store;
            this.entry = entry.Clone();
            this.entryId = entry.Id;
            this.readOnlyMode = readOnlyMode;

            Title = "Viewer Details — " + entry.DisplayName;
            Width = 920;
            Height = 520;
            MinWidth = 680;
            MinHeight = 380;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            headerLabel.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextPrimaryBrush);
            deleteEventButton.IsEnabled = false;
            closeButton.IsDefault = true;
            closeButton.IsCancel = true;

            grid.Columns.Add(UiFactory.TextColumn("Date / Time", "DateTimeLocal", DataGridLength.Auto, "g"));
            grid.Columns.Add(UiFactory.TextColumn("Platform", "Platform", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Event", "Event", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Tier", "Tier", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Qty / Months", "Quantity", DataGridLength.Auto, "N0", true));
            grid.Columns.Add(UiFactory.TextColumn("Bits / Kicks", "BitsKicks", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Amount", "Amount", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Source Name", "SourceName", DataGridLength.Auto));
            grid.Columns.Add(UiFactory.TextColumn("Note", "Note", new DataGridLength(1, DataGridLengthUnitType.Star)));

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var body = new Grid { Margin = new Thickness(20, 18, 20, 16) };
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            headerLabel.Margin = new Thickness(0, 0, 0, 4);
            metaLabel.Margin = new Thickness(0, 0, 0, 14);
            Grid.SetRow(headerLabel, 0);
            Grid.SetRow(metaLabel, 1);
            Grid.SetRow(grid, 2);
            body.Children.Add(headerLabel);
            body.Children.Add(metaLabel);
            body.Children.Add(grid);

            Grid.SetRow(body, 0);
            root.Children.Add(body);

            // Footer
            var footer = new Border
            {
                Padding = new Thickness(20, 12, 20, 12),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            footer.SetResourceReference(Border.BackgroundProperty, ThemeKeys.SidebarBackgroundBrush);
            footer.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            if (!readOnlyMode)
            {
                deleteEventButton.Margin = new Thickness(0, 0, 8, 0);
                buttons.Children.Add(deleteEventButton);
            }
            closeButton.MinWidth = 84;
            buttons.Children.Add(closeButton);
            footer.Child = buttons;

            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            Content = root;

            grid.SelectionChanged += (s, e) => UpdateButtons();
            deleteEventButton.Click += (s, e) => DeleteSelectedEvent();
            closeButton.Click += (s, e) =>
            {
                DialogResult = true;
                Close();
            };

            BindEntry();
        }

        private void BindEntry()
        {
            string monthLabel = string.Equals(entry.MonthKey, "ALL", StringComparison.OrdinalIgnoreCase)
                ? "All Time"
                : EarningsMonth.FormatMonthLabel(entry.MonthKey);

            headerLabel.Text = entry.DisplayName + "  (" + monthLabel + ")";

            var metaParts = new List<string>
            {
                "Created in: " + entry.CreatedPlatform,
                "Platforms: " + entry.PlatformsDisplay
            };

            if (entry.PlatformUserIds != null && entry.PlatformUserIds.Count > 0)
            {
                string ids = string.Join(", ", entry.PlatformUserIds.Select(kv => kv.Key + "=" + kv.Value));
                metaParts.Add("IDs: " + ids);
            }

            if (entry.NormalizedNames != null && entry.NormalizedNames.Count > 1)
            {
                metaParts.Add("Matched names: " + string.Join(", ", entry.NormalizedNames));
            }

            metaLabel.Text = string.Join("   |   ", metaParts);

            var rows = new List<EventRow>();
            foreach (var ev in entry.Events.OrderByDescending(e => e.At))
            {
                string currencyBits = null;
                if (ev.Bits > 0) currencyBits = ev.Bits.ToString("N0", CultureInfo.CurrentCulture) + " bits";
                else if (ev.Kicks > 0) currencyBits = ev.Kicks.ToString("N0", CultureInfo.CurrentCulture) + " kicks";

                string amountText = ev.Amount > 0m
                    ? ViewerEarningEntry.FormatCurrencyAmount(ev.Amount, ev.Currency)
                    : null;

                rows.Add(new EventRow
                {
                    EventId = ev.Id,
                    DateTimeLocal = ev.At.LocalDateTime,
                    Platform = ev.Platform,
                    Event = FormatKindLabel(ev.Kind),
                    Tier = string.IsNullOrWhiteSpace(ev.Tier) ? null : ev.Tier,
                    Quantity = ev.Quantity > 0 ? (int?)ev.Quantity : null,
                    BitsKicks = currencyBits,
                    Amount = amountText,
                    SourceName = string.IsNullOrWhiteSpace(ev.SourceUserName) ? null : ev.SourceUserName,
                    Note = string.IsNullOrWhiteSpace(ev.Note) ? null : ev.Note
                });
            }

            grid.ItemsSource = rows;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            deleteEventButton.IsEnabled = !readOnlyMode && grid.SelectedItem is EventRow;
        }

        private void DeleteSelectedEvent()
        {
            var selected = grid.SelectedItem as EventRow;
            if (readOnlyMode || selected == null || string.IsNullOrWhiteSpace(selected.EventId))
                return;

            if (!ThemedDialogs.ShowConfirm(
                this,
                "Delete Event",
                "Delete this recorded event and recalculate the viewer's monthly totals?",
                "Delete",
                "Cancel",
                true))
            {
                return;
            }

            try
            {
                if (!store.DeleteEvent(entryId, selected.EventId))
                    return;

                DataChanged = true;
                var refreshed = store.Load();
                var updated = refreshed.Entries.FirstOrDefault(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
                if (updated == null)
                {
                    DialogResult = true;
                    Close();
                    return;
                }

                entry = updated;
                BindEntry();
            }
            catch (Exception ex)
            {
                ThemedDialogs.ShowError(this, "Delete Failed", ex.Message);
            }
        }

        private static string FormatKindLabel(string kind)
        {
            if (string.Equals(kind, EarningsEventKind.Sub, StringComparison.OrdinalIgnoreCase)) return "Sub";
            if (string.Equals(kind, EarningsEventKind.Resub, StringComparison.OrdinalIgnoreCase)) return "Resub";
            if (string.Equals(kind, EarningsEventKind.GiftedSub, StringComparison.OrdinalIgnoreCase)) return "Gifted Sub";
            if (string.Equals(kind, EarningsEventKind.Bits, StringComparison.OrdinalIgnoreCase)) return "Bits";
            if (string.Equals(kind, EarningsEventKind.Kicks, StringComparison.OrdinalIgnoreCase)) return "Kicks";
            if (string.Equals(kind, EarningsEventKind.Donation, StringComparison.OrdinalIgnoreCase)) return "Donation";
            if (string.Equals(kind, EarningsEventKind.SuperChat, StringComparison.OrdinalIgnoreCase)) return "Super Chat";
            if (string.Equals(kind, EarningsEventKind.SuperSticker, StringComparison.OrdinalIgnoreCase)) return "Super Sticker";
            return kind ?? "";
        }
    }

    internal sealed class MergeViewerDialog : ThemedWindow
    {
        private sealed class TargetOption
        {
            public string EntryId { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private readonly ComboBox targetCombo = new ComboBox();
        private readonly CheckBox rememberAliasCheck = new CheckBox
        {
            Content = "Remember this username alias so future months auto-merge automatically",
            IsChecked = true
        };
        private readonly Button mergeButton = UiFactory.PrimaryButton("Merge");
        private readonly Button cancelButton = UiFactory.SecondaryButton("Cancel");

        public string SelectedTargetEntryId
        {
            get
            {
                var item = targetCombo.SelectedItem as TargetOption;
                return item == null ? "" : item.EntryId;
            }
        }

        public bool RememberAlias => rememberAliasCheck.IsChecked == true;

        public MergeViewerDialog(ViewerEarningEntry source, IList<ViewerEarningEntry> candidates)
        {
            Title = "Merge Viewer Entry";
            Width = 540;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            mergeButton.IsDefault = true;
            cancelButton.IsCancel = true;

            foreach (var candidate in candidates
                .OrderBy(c => c.IsUnmatchedDonation ? 1 : 0)
                .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase))
            {
                targetCombo.Items.Add(new TargetOption
                {
                    EntryId = candidate.Id,
                    Label = candidate.DisplayName + "  [" + candidate.PlatformsDisplay + "]"
                });
            }
            if (targetCombo.Items.Count > 0)
                targetCombo.SelectedIndex = 0;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var body = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
            var intro = new TextBlock
            {
                Text = "Merge \"" + source.DisplayName + "\" (" + source.PlatformsDisplay + ") into an existing viewer for " +
                    EarningsMonth.FormatMonthLabel(source.MonthKey) + ":",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 12)
            };
            intro.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextPrimaryBrush);
            body.Children.Add(intro);

            targetCombo.Margin = new Thickness(0, 0, 0, 14);
            body.Children.Add(targetCombo);

            rememberAliasCheck.Margin = new Thickness(0, 0, 0, 10);
            body.Children.Add(rememberAliasCheck);

            body.Children.Add(UiFactory.MutedText(
                "The target viewer keeps its display name and original creation platform. All subs, gifted subs, bits, kicks, donations, and events will be combined."));

            Grid.SetRow(body, 0);
            root.Children.Add(body);

            var footer = new Border
            {
                Padding = new Thickness(20, 12, 20, 12),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            footer.SetResourceReference(Border.BackgroundProperty, ThemeKeys.SidebarBackgroundBrush);
            footer.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            cancelButton.MinWidth = 84;
            cancelButton.Margin = new Thickness(0, 0, 8, 0);
            mergeButton.MinWidth = 88;
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(mergeButton);
            footer.Child = buttons;

            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            Content = root;

            mergeButton.Click += (s, e) =>
            {
                DialogResult = true;
                Close();
            };
            cancelButton.Click += (s, e) =>
            {
                DialogResult = false;
                Close();
            };
        }
    }

    internal sealed class ManualEarningDialog : ThemedWindow
    {
        private readonly TextBox viewerBox = new TextBox();
        private readonly ComboBox platformCombo = new ComboBox();
        private readonly ComboBox kindCombo = new ComboBox();
        private readonly ComboBox tierCombo = new ComboBox { IsEditable = true };
        private readonly NumericStepper quantityStepper = new NumericStepper
        {
            Minimum = 1m,
            Maximum = 1000000m,
            DecimalPlaces = 0,
            Step = 1m,
            Value = 1m
        };
        private readonly NumericStepper amountStepper = new NumericStepper
        {
            Minimum = 0.01m,
            Maximum = 1000000m,
            DecimalPlaces = 2,
            Step = 1m,
            Value = 5.00m
        };
        private readonly TextBox currencyBox = new TextBox { Text = "USD", Width = 96, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly DatePicker datePicker = new DatePicker { SelectedDate = DateTime.Today };
        private readonly TextBox noteBox = new TextBox();

        private readonly TextBlock tierLabel = UiFactory.FieldLabel("Tier / Level");
        private readonly TextBlock quantityLabel = UiFactory.FieldLabel("Quantity / Months");
        private readonly TextBlock amountLabel = UiFactory.FieldLabel("Amount");
        private readonly TextBlock currencyLabel = UiFactory.FieldLabel("Currency");

        private readonly Button saveButton = UiFactory.PrimaryButton("Record Entry");
        private readonly Button cancelButton = UiFactory.SecondaryButton("Cancel");

        public IncomingEarning Result { get; private set; }

        public ManualEarningDialog(string defaultMonthKey, string defaultCurrency)
        {
            Title = "Add Manual Earning Entry";
            Width = 500;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            saveButton.IsDefault = true;
            cancelButton.IsCancel = true;

            if (!string.IsNullOrWhiteSpace(defaultCurrency))
                currencyBox.Text = defaultCurrency.Trim().ToUpperInvariant();

            DateTime parsedMonth;
            if (EarningsMonth.TryParseMonthKey(defaultMonthKey, out parsedMonth))
            {
                var today = DateTime.Today;
                if (today.Year == parsedMonth.Year && today.Month == parsedMonth.Month)
                    datePicker.SelectedDate = today;
                else
                    datePicker.SelectedDate = new DateTime(parsedMonth.Year, parsedMonth.Month, 1);
            }

            string[] platforms =
            {
                EarningsPlatform.Twitch,
                EarningsPlatform.Kick,
                EarningsPlatform.YouTube,
                EarningsPlatform.Streamlabs,
                EarningsPlatform.StreamElements,
                EarningsPlatform.Kofi,
                EarningsPlatform.Patreon
            };
            foreach (string p in platforms)
                platformCombo.Items.Add(p);
            platformCombo.SelectedIndex = 0;

            string[] kinds =
            {
                EarningsEventKind.Sub,
                EarningsEventKind.Resub,
                EarningsEventKind.GiftedSub,
                EarningsEventKind.Bits,
                EarningsEventKind.Kicks,
                EarningsEventKind.Donation,
                EarningsEventKind.SuperChat,
                EarningsEventKind.SuperSticker
            };
            foreach (string k in kinds)
                kindCombo.Items.Add(k);
            kindCombo.SelectedIndex = 0;

            string[] tiers =
            {
                EarningsTier.Prime,
                EarningsTier.Tier1,
                EarningsTier.Tier2,
                EarningsTier.Tier3,
                EarningsTier.KickSub,
                EarningsTier.YouTubeMember,
                EarningsTier.KofiSub,
                EarningsTier.PatreonTier
            };
            foreach (string t in tiers)
                tierCombo.Items.Add(t);
            tierCombo.Text = EarningsTier.Tier1;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var form = new Grid { Margin = new Thickness(20, 18, 20, 16) };
            form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            AddRow(form, 0, UiFactory.FieldLabel("Viewer name"), viewerBox);
            AddRow(form, 1, UiFactory.FieldLabel("Platform / Source"), platformCombo);
            AddRow(form, 2, UiFactory.FieldLabel("Event type"), kindCombo);
            AddRow(form, 3, tierLabel, tierCombo);
            AddRow(form, 4, quantityLabel, quantityStepper);
            AddRow(form, 5, amountLabel, amountStepper);
            AddRow(form, 6, currencyLabel, currencyBox);
            AddRow(form, 7, UiFactory.FieldLabel("Date"), datePicker);
            AddRow(form, 8, UiFactory.FieldLabel("Note (optional)"), noteBox);

            Grid.SetRow(form, 0);
            root.Children.Add(form);

            var footer = new Border
            {
                Padding = new Thickness(20, 12, 20, 12),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            footer.SetResourceReference(Border.BackgroundProperty, ThemeKeys.SidebarBackgroundBrush);
            footer.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            cancelButton.MinWidth = 84;
            cancelButton.Margin = new Thickness(0, 0, 8, 0);
            saveButton.MinWidth = 112;
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(saveButton);
            footer.Child = buttons;

            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            Content = root;

            platformCombo.SelectionChanged += (s, e) => SyncDefaultsForPlatform();
            kindCombo.SelectionChanged += (s, e) => UpdateFieldStates();
            saveButton.Click += (s, e) => OnSave();
            cancelButton.Click += (s, e) =>
            {
                DialogResult = false;
                Close();
            };

            UpdateFieldStates();
        }

        private static void AddRow(Grid layout, int row, FrameworkElement label, FrameworkElement input)
        {
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            label.Margin = new Thickness(0, 0, 12, 10);
            input.Margin = new Thickness(0, 0, 0, 10);
            Grid.SetRow(label, row);
            Grid.SetColumn(label, 0);
            Grid.SetRow(input, row);
            Grid.SetColumn(input, 1);
            layout.Children.Add(label);
            layout.Children.Add(input);
        }

        private void SyncDefaultsForPlatform()
        {
            string platform = Convert.ToString(platformCombo.SelectedItem);
            if (string.Equals(platform, EarningsPlatform.Streamlabs, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, EarningsPlatform.StreamElements, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Donation;
            }
            else if (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Donation;
                tierCombo.Text = EarningsTier.KofiSub;
            }
            else if (string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase))
            {
                kindCombo.SelectedItem = EarningsEventKind.Sub;
                tierCombo.Text = EarningsTier.PatreonTier;
            }
            else if (string.Equals(platform, EarningsPlatform.Kick, StringComparison.OrdinalIgnoreCase))
            {
                tierCombo.Text = EarningsTier.KickSub;
            }
            else if (string.Equals(platform, EarningsPlatform.YouTube, StringComparison.OrdinalIgnoreCase))
            {
                tierCombo.Text = EarningsTier.YouTubeMember;
            }
            else if (string.Equals(platform, EarningsPlatform.Twitch, StringComparison.OrdinalIgnoreCase))
            {
                if (tierCombo.Text == EarningsTier.KickSub || tierCombo.Text == EarningsTier.YouTubeMember)
                    tierCombo.Text = EarningsTier.Tier1;
            }

            UpdateFieldStates();
        }

        private void UpdateFieldStates()
        {
            string platform = Convert.ToString(platformCombo.SelectedItem);
            string kind = Convert.ToString(kindCombo.SelectedItem);
            bool isSubKind = kind == EarningsEventKind.Sub || kind == EarningsEventKind.Resub || kind == EarningsEventKind.GiftedSub;
            bool isBitsOrKicks = kind == EarningsEventKind.Bits || kind == EarningsEventKind.Kicks;
            bool isPricedSub = isSubKind && (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase));
            bool isMoney = isPricedSub || kind == EarningsEventKind.Donation || kind == EarningsEventKind.SuperChat || kind == EarningsEventKind.SuperSticker;

            tierLabel.IsEnabled = isSubKind;
            tierCombo.IsEnabled = isSubKind;

            quantityLabel.Text = kind == EarningsEventKind.Bits
                ? "Bits amount"
                : kind == EarningsEventKind.Kicks
                    ? "Kicks amount"
                    : "Subs / Months";
            quantityLabel.IsEnabled = isSubKind || isBitsOrKicks;
            quantityStepper.IsEnabled = isSubKind || isBitsOrKicks;
            if (isBitsOrKicks && quantityStepper.Value < 10m)
                quantityStepper.Value = 100m;

            amountLabel.IsEnabled = isMoney;
            amountStepper.IsEnabled = isMoney;
            currencyLabel.IsEnabled = isMoney;
            currencyBox.IsEnabled = isMoney;
        }

        private void OnSave()
        {
            quantityStepper.CommitText();
            amountStepper.CommitText();

            string viewer = (viewerBox.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(viewer))
            {
                ThemedDialogs.ShowInfo(this, "Validation", "Enter a viewer or donor username.");
                viewerBox.Focus();
                return;
            }

            string platform = Convert.ToString(platformCombo.SelectedItem);
            string kind = Convert.ToString(kindCombo.SelectedItem);
            bool isAnon = string.Equals(viewer, "anonymous", StringComparison.OrdinalIgnoreCase);

            var selectedDate = datePicker.SelectedDate ?? DateTime.Today;
            var localDate = selectedDate.Date.Add(DateTime.Now.TimeOfDay);
            var timestamp = new DateTimeOffset(localDate, TimeZoneInfo.Local.GetUtcOffset(localDate));

            var incoming = new IncomingEarning
            {
                Platform = platform,
                Kind = kind,
                DisplayName = isAnon ? "Anonymous" : viewer,
                UserLogin = isAnon ? "" : viewer,
                Note = (noteBox.Text ?? "").Trim(),
                At = timestamp,
                IsAnonymous = isAnon
            };

            if (kind == EarningsEventKind.Sub || kind == EarningsEventKind.Resub || kind == EarningsEventKind.GiftedSub)
            {
                incoming.Tier = EarningsTier.Normalize(platform, tierCombo.Text);
                incoming.Quantity = (int)quantityStepper.Value;
                if (string.Equals(platform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(platform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase))
                {
                    incoming.Amount = amountStepper.Value;
                    incoming.Currency = string.IsNullOrWhiteSpace(currencyBox.Text) ? "USD" : currencyBox.Text.Trim().ToUpperInvariant();
                }
            }
            else if (kind == EarningsEventKind.Bits)
            {
                incoming.Bits = (long)quantityStepper.Value;
            }
            else if (kind == EarningsEventKind.Kicks)
            {
                incoming.Kicks = (long)quantityStepper.Value;
            }
            else
            {
                incoming.Amount = amountStepper.Value;
                incoming.Currency = string.IsNullOrWhiteSpace(currencyBox.Text) ? "USD" : currencyBox.Text.Trim().ToUpperInvariant();
            }

            Result = incoming;
            DialogResult = true;
            Close();
        }
    }
}
