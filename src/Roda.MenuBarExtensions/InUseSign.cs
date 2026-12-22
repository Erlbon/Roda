// Roda addition (22 Dec 2026, 935A, 1303). Licensed under the Apache License 2.0.
// The sign that the microphone or the camera is in use: an icon each, shown only while some program uses it, slowly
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
        private readonly Button _mic = Sign("ms-settings:privacy-microphone",
            "M6,4 A3,3 0 0 1 12,4 L12,8 A3,3 0 0 1 6,8 Z", "M3.5,8 A5.5,5.5 0 0 0 14.5,8 M9,13.5 L9,17 M6,17 L12,17");
        private readonly Button _camera = Sign("ms-settings:privacy-webcam",
            "M1.5,5 L11.5,5 L11.5,13 L1.5,13 Z", "M11.5,8 L16.5,5.5 L16.5,12.5 L11.5,10 Z");
        private bool _listening;

        public InUseSign()
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _mic, _camera } };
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
            };
        }

        private void Changed() => Dispatcher.BeginInvoke(new Action(Update));

        private void Update()
        {
            bool mic = Show(_mic, AutoTranslate.Text("Microphone in use by {0}"), PrivacyUse.Microphone);
            bool camera = Show(_camera, AutoTranslate.Text("Camera in use by {0}"), PrivacyUse.Camera);
            Visibility = mic || camera ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool Show(Button sign, string format, string device)
        {
            var programs = PrivacyUse.InUse(device).Select(PrivacyUse.ProgramName).ToList();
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
            icon.BeginAnimation(OpacityProperty, pulse);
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
