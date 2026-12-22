using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StreamTools.Core.Theming
{
    public enum DialogTone
    {
        Info,
        Question,
        Warning,
        Error
    }

    /// <summary>
    /// Theme-aware Fluent WPF dialogs that match Streamer.bot 1.0+ instead of legacy Win32 MessageBox popups.
    /// </summary>
    public static class ThemedDialogs
    {
        public static bool ShowConfirm(
            DependencyObject ownerContext,
            string title,
            string message,
            string confirmLabel = "Confirm",
            string cancelLabel = "Cancel",
            bool destructive = false)
        {
            var dialog = BuildDialog(
                ownerContext,
                title,
                message,
                destructive ? DialogTone.Warning : DialogTone.Question,
                confirmLabel,
                cancelLabel,
                destructive);

            return dialog.ShowDialog() == true;
        }

        public static void ShowInfo(DependencyObject ownerContext, string title, string message)
        {
            var dialog = BuildDialog(ownerContext, title, message, DialogTone.Info, "OK", null, false);
            dialog.ShowDialog();
        }

        public static void ShowError(DependencyObject ownerContext, string title, string message)
        {
            var dialog = BuildDialog(ownerContext, title, message, DialogTone.Error, "Close", null, true);
            dialog.ShowDialog();
        }

        private static ThemedWindow BuildDialog(
            DependencyObject ownerContext,
            string title,
            string message,
            DialogTone tone,
            string primaryLabel,
            string cancelLabel,
            bool destructivePrimary)
        {
            var owner = ownerContext as Window ?? (ownerContext != null ? Window.GetWindow(ownerContext) : null);

            var dialog = new ThemedWindow
            {
                Title = title ?? "Stream Tools",
                Width = 440,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
            };

            if (owner != null && owner.IsLoaded)
                dialog.Owner = owner;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Body
            var body = new Grid { Margin = new Thickness(20, 20, 20, 18) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var iconBadge = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top
            };

            string glyph;
            string bgKey;
            string fgKey;
            switch (tone)
            {
                case DialogTone.Error:
                    glyph = "\uEA39"; // ErrorBadge
                    bgKey = ThemeKeys.DangerBackgroundBrush;
                    fgKey = ThemeKeys.DangerBrush;
                    break;
                case DialogTone.Warning:
                    glyph = "\uE7BA"; // Warning
                    bgKey = ThemeKeys.WarningBackgroundBrush;
                    fgKey = ThemeKeys.WarningBrush;
                    break;
                case DialogTone.Question:
                    glyph = "\uE9CE"; // Unknown / Question
                    bgKey = ThemeKeys.AccentSubtleBrush;
                    fgKey = ThemeKeys.AccentBrush;
                    break;
                default:
                    glyph = "\uE946"; // Info
                    bgKey = ThemeKeys.AccentSubtleBrush;
                    fgKey = ThemeKeys.AccentBrush;
                    break;
            }

            iconBadge.SetResourceReference(Border.BackgroundProperty, bgKey);
            var glyphText = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            glyphText.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
            iconBadge.Child = glyphText;

            var textStack = new StackPanel();
            var titleBlock = new TextBlock
            {
                Text = title ?? "Stream Tools",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            titleBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextPrimaryBrush);

            var msgBlock = new TextBlock
            {
                Text = message ?? "",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            msgBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondaryBrush);

            textStack.Children.Add(titleBlock);
            textStack.Children.Add(msgBlock);

            Grid.SetColumn(iconBadge, 0);
            Grid.SetColumn(textStack, 1);
            body.Children.Add(iconBadge);
            body.Children.Add(textStack);
            Grid.SetRow(body, 0);
            root.Children.Add(body);

            // Footer bar
            var footer = new Border
            {
                Padding = new Thickness(20, 12, 20, 12),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            footer.SetResourceReference(Border.BackgroundProperty, ThemeKeys.SidebarBackgroundBrush);
            footer.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.SubtleBorderBrush);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            if (!string.IsNullOrEmpty(cancelLabel))
            {
                var cancelBtn = UiFactory.SecondaryButton(cancelLabel);
                cancelBtn.MinWidth = 84;
                cancelBtn.IsCancel = true;
                cancelBtn.Margin = new Thickness(0, 0, 8, 0);
                cancelBtn.Click += (s, e) =>
                {
                    dialog.DialogResult = false;
                    dialog.Close();
                };
                btnPanel.Children.Add(cancelBtn);
            }

            var primaryBtn = destructivePrimary
                ? UiFactory.DangerButton(primaryLabel)
                : UiFactory.PrimaryButton(primaryLabel);
            primaryBtn.MinWidth = 88;
            primaryBtn.IsDefault = true;
            primaryBtn.Click += (s, e) =>
            {
                dialog.DialogResult = true;
                dialog.Close();
            };
            btnPanel.Children.Add(primaryBtn);

            footer.Child = btnPanel;
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            dialog.Content = root;
            return dialog;
        }
    }
}
