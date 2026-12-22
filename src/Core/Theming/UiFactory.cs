using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Ergonomic UI factory helpers for module authors. Every element created here binds
    /// dynamically to <see cref="ThemeKeys"/> so themes update instantaneously at runtime.
    /// </summary>
    public static class UiFactory
    {
        public static Border Card(UIElement child, Thickness? padding = null, Thickness? margin = null)
        {
            var border = new Border { Child = child };
            border.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.CardBorderStyle);
            if (padding.HasValue)
                border.Padding = padding.Value;
            if (margin.HasValue)
                border.Margin = margin.Value;
            return border;
        }

        public static Border KpiCard(string title, TextBlock valueBlock, Thickness? margin = null)
        {
            var stack = new StackPanel();
            var label = new TextBlock
            {
                Text = title,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 4)
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextMutedBrush);

            valueBlock.FontSize = 15;
            valueBlock.FontWeight = FontWeights.SemiBold;
            valueBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextPrimaryBrush);
            if (string.IsNullOrEmpty(valueBlock.Text))
                valueBlock.Text = "—";

            stack.Children.Add(label);
            stack.Children.Add(valueBlock);

            var border = new Border { Child = stack };
            border.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.KpiCardBorderStyle);
            if (margin.HasValue)
                border.Margin = margin.Value;
            return border;
        }

        public static Border Badge(string text, string backgroundKey = null, string foregroundKey = null)
        {
            var border = new Border();
            border.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.BadgeBorderStyle);
            if (!string.IsNullOrEmpty(backgroundKey))
                border.SetResourceReference(Border.BackgroundProperty, backgroundKey);

            var label = new TextBlock
            {
                Text = text ?? "",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            label.SetResourceReference(
                TextBlock.ForegroundProperty,
                string.IsNullOrEmpty(foregroundKey) ? ThemeKeys.AccentBrush : foregroundKey);

            border.Child = label;
            return border;
        }

        public static TextBlock SectionTitle(string text, Thickness? margin = null)
        {
            var block = new TextBlock { Text = text ?? "" };
            block.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.SectionTitleStyle);
            if (margin.HasValue)
                block.Margin = margin.Value;
            return block;
        }

        public static TextBlock Subtitle(string text, Thickness? margin = null)
        {
            var block = new TextBlock { Text = text ?? "" };
            block.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.SubtitleTextStyle);
            if (margin.HasValue)
                block.Margin = margin.Value;
            return block;
        }

        public static TextBlock FieldLabel(string text, Thickness? margin = null)
        {
            var block = new TextBlock { Text = text ?? "" };
            block.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.FieldLabelStyle);
            if (margin.HasValue)
                block.Margin = margin.Value;
            return block;
        }

        public static TextBlock MutedText(string text, Thickness? margin = null)
        {
            var block = new TextBlock { Text = text ?? "" };
            block.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.MutedTextStyle);
            if (margin.HasValue)
                block.Margin = margin.Value;
            return block;
        }

        public static TextBlock StatusText(string initialText = "")
        {
            var block = new TextBlock
            {
                Text = initialText ?? "",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            block.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondaryBrush);
            return block;
        }

        public static void SetStatus(TextBlock statusBlock, string message, StatusTone tone = StatusTone.Normal)
        {
            if (statusBlock == null)
                return;

            statusBlock.Text = message ?? "";
            switch (tone)
            {
                case StatusTone.Success:
                    statusBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.SuccessBrush);
                    break;
                case StatusTone.Warning:
                    statusBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.WarningBrush);
                    break;
                case StatusTone.Error:
                    statusBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.DangerBrush);
                    break;
                default:
                    statusBlock.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondaryBrush);
                    break;
            }
        }

        public static Button PrimaryButton(string text)
        {
            var btn = new Button { Content = text };
            btn.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.PrimaryButtonStyle);
            return btn;
        }

        public static Button SecondaryButton(string text)
        {
            var btn = new Button { Content = text };
            btn.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.SecondaryButtonStyle);
            return btn;
        }

        public static Button DangerButton(string text)
        {
            var btn = new Button { Content = text };
            btn.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.DangerButtonStyle);
            return btn;
        }

        public static Button SubtleButton(string text)
        {
            var btn = new Button { Content = text };
            btn.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.SubtleButtonStyle);
            return btn;
        }

        public static TextBlock IconGlyph(string glyph, double size = 15)
        {
            return new TextBlock
            {
                Text = glyph ?? "\uE71D",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = size,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
        }

        public static DataGrid CreateDataGrid()
        {
            var grid = new DataGrid();
            grid.SetResourceReference(FrameworkElement.StyleProperty, ThemeKeys.DataGridStyle);
            return grid;
        }

        public static DataGridTextColumn TextColumn(
            string header,
            string bindingPath,
            DataGridLength? width = null,
            string stringFormat = null,
            bool rightAlign = false,
            string nullValue = "—")
        {
            var binding = new Binding(bindingPath)
            {
                TargetNullValue = nullValue
            };
            if (!string.IsNullOrEmpty(stringFormat))
                binding.StringFormat = stringFormat;

            var col = new DataGridTextColumn
            {
                Header = header,
                Binding = binding,
                IsReadOnly = true
            };

            if (width.HasValue)
                col.Width = width.Value;

            if (rightAlign)
            {
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
                style.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
                col.ElementStyle = style;
            }

            return col;
        }
    }

    public enum StatusTone
    {
        Normal,
        Success,
        Warning,
        Error
    }
}
