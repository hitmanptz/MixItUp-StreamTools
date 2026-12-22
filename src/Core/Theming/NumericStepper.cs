using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Reusable Fluent numeric stepper control supporting integer or decimal values,
    /// min/max clamping, increment/decrement buttons, and keyboard arrow keys.
    /// </summary>
    public sealed class NumericStepper : UserControl
    {
        private readonly TextBox inputBox;
        private readonly Button minusButton;
        private readonly Button plusButton;

        private decimal minimum = 0m;
        private decimal maximum = 1000000m;
        private decimal step = 1m;
        private int decimalPlaces;
        private decimal value = 1m;
        private bool updatingText;

        public event EventHandler ValueChanged;

        public decimal Minimum
        {
            get { return minimum; }
            set
            {
                minimum = value;
                if (this.value < minimum)
                    Value = minimum;
            }
        }

        public decimal Maximum
        {
            get { return maximum; }
            set
            {
                maximum = value;
                if (this.value > maximum)
                    Value = maximum;
            }
        }

        public decimal Step
        {
            get { return step; }
            set { step = value > 0m ? value : 1m; }
        }

        public int DecimalPlaces
        {
            get { return decimalPlaces; }
            set
            {
                decimalPlaces = value < 0 ? 0 : value;
                SyncText();
            }
        }

        public decimal Value
        {
            get { return value; }
            set
            {
                decimal clamped = Clamp(value);
                if (decimalPlaces == 0)
                    clamped = Math.Round(clamped, 0, MidpointRounding.AwayFromZero);
                else
                    clamped = Math.Round(clamped, decimalPlaces, MidpointRounding.AwayFromZero);

                bool changed = this.value != clamped;
                this.value = clamped;
                SyncText();

                if (changed && ValueChanged != null)
                    ValueChanged(this, EventArgs.Empty);
            }
        }

        public NumericStepper()
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            inputBox = new TextBox
            {
                Margin = new Thickness(0, 0, 4, 0)
            };
            minusButton = UiFactory.SecondaryButton("−");
            minusButton.Width = 32;
            minusButton.Padding = new Thickness(0);
            minusButton.Margin = new Thickness(0, 0, 4, 0);

            plusButton = UiFactory.SecondaryButton("+");
            plusButton.Width = 32;
            plusButton.Padding = new Thickness(0);

            Grid.SetColumn(inputBox, 0);
            Grid.SetColumn(minusButton, 1);
            Grid.SetColumn(plusButton, 2);

            grid.Children.Add(inputBox);
            grid.Children.Add(minusButton);
            grid.Children.Add(plusButton);

            Content = grid;
            SyncText();

            minusButton.Click += (s, e) => Value = Value - step;
            plusButton.Click += (s, e) => Value = Value + step;
            inputBox.LostFocus += (s, e) => CommitText();
            inputBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Up)
                {
                    e.Handled = true;
                    Value = Value + step;
                }
                else if (e.Key == Key.Down)
                {
                    e.Handled = true;
                    Value = Value - step;
                }
            };
            inputBox.TextChanged += (s, e) =>
            {
                if (updatingText) return;
                decimal parsed;
                if (TryParseDecimal(inputBox.Text, out parsed))
                {
                    decimal clamped = Clamp(parsed);
                    if (clamped != value)
                    {
                        value = clamped;
                        if (ValueChanged != null)
                            ValueChanged(this, EventArgs.Empty);
                    }
                }
            };
        }

        public void CommitText()
        {
            decimal parsed;
            if (TryParseDecimal(inputBox.Text, out parsed))
                Value = parsed;
            else
                SyncText();
        }

        private decimal Clamp(decimal candidate)
        {
            if (candidate < minimum) return minimum;
            if (candidate > maximum) return maximum;
            return candidate;
        }

        private void SyncText()
        {
            updatingText = true;
            try
            {
                string fmt = decimalPlaces > 0 ? "F" + decimalPlaces : "F0";
                inputBox.Text = value.ToString(fmt, CultureInfo.CurrentCulture);
            }
            finally
            {
                updatingText = false;
            }
        }

        private static bool TryParseDecimal(string text, out decimal result)
        {
            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out result))
                return true;
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
        }
    }
}
