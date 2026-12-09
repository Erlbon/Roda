using Roda.ActionCentre;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Roda addition (5 Dec 2026, 1761): the volume item for the action centre and, when moved there, the menu bar.
    /// The icon opens a small popup with a slider and a mute switch; the mouse wheel over the icon changes the volume.
    /// If the audio service cannot be read, the icon is dimmed and nothing else happens.
    /// </summary>
    public sealed class VolumePanelItem : UserControl
    {
        private readonly Border _hit;
        private readonly Path _icon;
        private readonly Popup _popup;
        private readonly Slider _slider;
        private readonly CheckBox _mute;
        private readonly TextBlock _percent;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private bool _updating;
        private bool _failed;

        public VolumePanelItem()
        {
            _icon = BarObjectUi.CreateIcon(BarObject.Volume, 22, "MenuItemForeground");
            _hit = new Border { Background = Brushes.Transparent, Child = _icon, Cursor = Cursors.Hand, MinWidth = 38, Height = 30, Padding = new Thickness(8, 4, 8, 4) };
            _hit.MouseLeftButtonUp += (s, e) => { if (!_failed) { Refresh(); _popup.IsOpen = !_popup.IsOpen; } };
            _hit.MouseWheel += (s, e) => Nudge(e.Delta > 0 ? 0.05f : -0.05f);

            _slider = new Slider { Minimum = 0, Maximum = 100, Width = 160, SmallChange = 2, LargeChange = 10, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _slider.ValueChanged += (s, e) =>
            {
                if (_updating) return;
                Try(() => AudioEndpoint.SetVolume((float)(_slider.Value / 100.0)));
                _percent.Text = (int)_slider.Value + " %";
            };
            _percent = new TextBlock { Width = 40, VerticalAlignment = VerticalAlignment.Center };
            _percent.SetResourceReference(TextBlock.ForegroundProperty, "MenuItemForeground");
            _mute = new CheckBox { Content = "Mute", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _mute.SetResourceReference(Control.ForegroundProperty, "MenuItemForeground");
            _mute.Click += (s, e) => { Try(() => AudioEndpoint.SetMute(_mute.IsChecked == true)); UpdateIcon(); };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(_slider);
            row.Children.Add(_percent);
            row.Children.Add(_mute);
            var box = new Border { Padding = new Thickness(12), BorderThickness = new Thickness(1), Child = row };
            box.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");

            _popup = new Popup { PlacementTarget = _hit, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = false, Child = box };
            Roda.Common.PanelColumn.Fit(_popup, _hit);   // 2360A (7 Dec 2026): in the action centre's column

            Content = _hit;
            ToolTip = "Volume";
            Loaded += (s, e) => { Refresh(); _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
            _timer.Tick += (s, e) => { if (!_popup.IsOpen) Refresh(); };
        }

        private void Nudge(float delta)
        {
            Try(() =>
            {
                float v = AudioEndpoint.GetVolume() + delta;
                AudioEndpoint.SetVolume(v);
            });
            Refresh();
        }

        private void Try(Action a)
        {
            try { a(); }
            catch (Exception ex)
            {
                _failed = true;
                _hit.Opacity = 0.45;
                ToolTip = "Volume (the audio service could not be read)";
                System.Diagnostics.Debug.WriteLine("Volume item: " + ex.Message);
            }
        }

        private void Refresh()
        {
            if (_failed) return;
            Try(() =>
            {
                float v = AudioEndpoint.GetVolume();
                bool muted = AudioEndpoint.GetMute();
                _updating = true;
                _slider.Value = v * 100;
                _percent.Text = (int)Math.Round(v * 100) + " %";
                _mute.IsChecked = muted;
                _updating = false;
                ToolTip = muted ? "Volume: muted" : "Volume: " + (int)Math.Round(v * 100) + " %";
                _hit.Opacity = 1;
                UpdateIcon();
            });
        }

        private void UpdateIcon()
        {
            bool muted = _mute.IsChecked == true;
            _icon.Opacity = muted ? 0.45 : 1;
        }
    }
}
