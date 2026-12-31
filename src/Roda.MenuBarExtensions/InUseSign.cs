// Roda addition (22 Dec 2026, 935A, 1303). Licensed under the Apache License 2.0.
// The sign that the microphone, the camera or location is in use or the screen is captured (1926B): an icon each, shown only while some program uses it, slowly
// pulsing in recording red (4200B), drawn in the bar's thin line (4201B). The tooltip names the programs; a click opens Windows' privacy page for the
// device. The camera is drawn as a film camera, so it is not taken for the screen grabber's camera. Desktop build only.

using ManagedShell.Common.Helpers;
using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Infrastructure.ObjectModel;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Roda.MenuBarExtensions
{
    class InUseSignMenuBarExtension : UserControlMenuBarExtension
    {
        public override string ItemId => MenuBarItemOrder.InUse;

        public override UserControl StartControl(IMenuBar host) =>
            Settings.Instance.EnableMenuExtraInUse ? new InUseSign() : null;
    }

    sealed class InUseSign : UserControl
    {
        private readonly (Button Button, string Format, string[] Devices)[] _signs =
        {
            (Sign("ms-settings:privacy-microphone",
                "M6,4 A3,3 0 0 1 12,4 L12,8 A3,3 0 0 1 6,8 Z", "M3.5,8 A5.5,5.5 0 0 0 14.5,8 M9,13.5 L9,17 M6,17 L12,17"),
             "Microphone in use by {0}", new[] { PrivacyUse.Microphone }),
            (Sign("ms-settings:privacy-webcam",
                "M1.5,5 L11.5,5 L11.5,13 L1.5,13 Z", "M11.5,8 L16.5,5.5 L16.5,12.5 L11.5,10 Z"),
             "Camera in use by {0}", new[] { PrivacyUse.Camera }),
            (Sign("ms-settings:privacy-location",
                "M9,17 C9,17 3.5,10.5 3.5,7 A5.5,5.5 0 0 1 14.5,7 C14.5,10.5 9,17 9,17 Z", "M7,7 A2,2 0 1 0 11,7 A2,2 0 1 0 7,7 Z"),
             "Location in use by {0}", new[] { PrivacyUse.Location }),
            (Sign("ms-settings:privacy-graphicscaptureprogrammatic",
                "M1.5,3 L16.5,3 L16.5,13 L1.5,13 Z M9,13 L9,16 M6,16 L12,16", "M7,8 A2,2 0 1 0 11,8 A2,2 0 1 0 7,8 Z"),
             "Screen captured by {0}", new[] { PrivacyUse.ScreenCapture, PrivacyUse.BorderlessScreenCapture })
        };
        private bool _listening;

        public InUseSign()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var sign in _signs) row.Children.Add(sign.Button);
            Content = row;
            Visibility = Visibility.Collapsed;
            Loaded += (s, e) =>
            {
                if (_listening) return;
                _listening = true;
                PrivacyUse.Changed += Changed;
                PrivacyUse.StartWatching();
                Update();
            };
            Unloaded += (s, e) =>
            {
                _listening = false;
                PrivacyUse.Changed -= Changed;
                foreach (var sign in _signs)
                {
                    sign.Button.Visibility = Visibility.Collapsed;   // so that Update lights it again
                    Pulse((UIElement)sign.Button.Content, false);
                }
            };
        }

        private void Changed() => Dispatcher.BeginInvoke(new Action(Update));

        private void Update()
        {
            bool any = false;
            foreach (var sign in _signs) any |= Show(sign.Button, AutoTranslate.Text(sign.Format), sign.Devices);
            Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool Show(Button sign, string format, string[] devices)
        {
            var programs = PrivacyUse.InUse(devices).Select(PrivacyUse.ProgramName).Distinct().ToList();
            bool used = programs.Count > 0;
            if (used)
            {
                string text = string.Format(format, string.Join(", ", programs));
                sign.ToolTip = text;
                AutomationProperties.SetName(sign, text);
            }
            if (used == (sign.Visibility == Visibility.Visible)) return used;
            sign.Visibility = used ? Visibility.Visible : Visibility.Collapsed;
            Pulse((UIElement)sign.Content, used);
            return used;
        }

        // no pulse where the person has turned Windows' animations off: the icon then stays lit
        private static void Pulse(UIElement icon, bool on)
        {
            DoubleAnimation pulse = null;
            if (on && SystemParameters.ClientAreaAnimation)
            {
                pulse = new DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(1.2))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Timeline.SetDesiredFrameRate(pulse, 20);
            }
            EndlessAnimation.Run(icon, OpacityProperty, pulse);
        }

        private static Button Sign(string settingsPage, string body, string rest)
        {
            var icon = new Grid
            {
                Width = 18, Height = 18,
                Children = { Line(body), Line(rest) }
            };
            var button = new Button { Content = icon, Padding = new Thickness(6, 3, 6, 3), Visibility = Visibility.Collapsed };
            BarObjectUi.UseStripStyle(button);
            button.Height = StatusColumn.MenuBarHeight;   // the style's 40 is for the edge panels: taller than the bar, it hangs from the top
            button.Click += (s, e) => ShellHelper.StartProcess(settingsPage);
            return button;
        }

        private static Path Line(string data)
        {
            var path = new Path { Data = Geometry.Parse(data), StrokeLineJoin = PenLineJoin.Round };
            path.SetResourceReference(Shape.StrokeProperty, "RodaRecording");
            IconLine.SetThin(path, true);
            return path;
        }
    }
}
