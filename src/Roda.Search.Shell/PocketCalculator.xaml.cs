using Roda.Common;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Roda.Search.Shell
{
    /// <summary>
    /// The pocket calculator in the centre search (1629B, 11 Dec 2026). The search field is its tape: a key clicked
    /// here changes the field (CalculatorKeys), and the display shows what the field comes to. Keys pressed on the
    /// keyboard press the same key here (Flash). Like the real thing it turns itself off after a while without a key,
    /// and the next key turns it on.
    /// </summary>
    public partial class PocketCalculator : UserControl
    {
        private static readonly TimeSpan PowerOff = TimeSpan.FromMinutes(3);

        private readonly CalculatorKeys _keys = new CalculatorKeys(CultureInfo.CurrentCulture);
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        private readonly DispatcherTimer _powerOff;
        private TextBox _field;

        public PocketCalculator()
        {
            InitializeComponent();
            foreach (UIElement child in keys.Children)
            {
                if (child is Button b && b.CommandParameter is string id) _buttons[id] = b;
            }
            _powerOff = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = PowerOff };
            _powerOff.Tick += (s, e) =>
            {
                _powerOff.Stop();
                _keys.TurnOff();
                Refresh(_field?.Text);
            };
        }

        /// <summary>The field the calculator types into and reads from.</summary>
        public void Attach(TextBox field)
        {
            _field = field;
        }

        /// <summary>The field changed: show what it comes to.</summary>
        public void Update(string text)
        {
            if (!string.IsNullOrEmpty(text)) _keys.TurnOn();   // typing turns it on, as a key does
            Refresh(text);
            Wake();
        }

        /// <summary>Applies a key to the field (a click here, or % and = typed while the calculator is shown).</summary>
        public void Press(string id)
        {
            if (_field == null) return;
            string text = _keys.Press(_field.Text, id);
            if (text != _field.Text)
            {
                _field.Text = text;   // TextChanged calls Update
                _field.CaretIndex = text.Length;
            }
            Refresh(text);
            Wake();
        }

        /// <summary>Shows a key going down and up, for a key pressed on the keyboard.</summary>
        public void Flash(string id)
        {
            if (id == null || !_buttons.TryGetValue(id, out Button b)) return;
            b.Tag = "down";
            var up = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(110) };
            up.Tick += (s, e) =>
            {
                up.Stop();
                b.Tag = null;
            };
            up.Start();
        }

        private void Key_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.CommandParameter is string id)
            {
                Press(id);
                _field?.Focus();
            }
        }

        private void Refresh(string text)
        {
            lcd.IsOn = !_keys.IsOff;
            lcd.Text = CalculatorKeys.DisplayText(_keys.Shown(text ?? ""));
            txtMemory.Visibility = _keys.HasMemory && !_keys.IsOff ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Wake()
        {
            _powerOff.Stop();
            if (!_keys.IsOff) _powerOff.Start();
        }
    }
}
