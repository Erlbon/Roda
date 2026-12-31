using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>
    /// Roda's own messages and questions: the shared message window (Roda-Look, RodaQuestion) on top of every window, not waited for.
    /// The answer comes to the callback: true for the first button, false for the second, null for Cancel and for a window that was closed.
    /// </summary>
    public static class RodaMessage
    {
        public delegate void DialogResultDelegate(bool? result);

        public static void Show(string message, string title, RodaMessageImage image) => Show(message, title, MessageBoxButton.OK, image);

        /// <param name="toFront">Roda addition: for the one question put by a program that was started from outside (a
        /// double-click on an APK), which came up behind the window in front. Every other message keeps coming up as before:
        /// a background job's message takes the focus from nobody.</param>
        public static void Show(string message, string title, MessageBoxButton buttons, RodaMessageImage image, DialogResultDelegate resultCallback = null, bool toFront = false)
        {
            RodaQuestion window = Make(message, title, image);
            if (buttons is MessageBoxButton.OK or MessageBoxButton.OKCancel)
                window.Add(DisplayString.sInterface_OK, true, isDefault: true, isCancel: buttons == MessageBoxButton.OK);
            else
            {
                window.Add(DisplayString.sInterface_Yes, true, isDefault: true);
                window.Add(DisplayString.sInterface_No, false);
            }
            if (buttons is MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel) window.Add(DisplayString.sInterface_Cancel, null, isCancel: true);
            Answers(window, resultCallback);
            window.Show();
            if (toFront) window.Activate();
        }

        /// <param name="useShadow">Enable a drop shadow if the image may blend with the background.</param>
        public static void Show(string message, string title, ImageSource imageSource, bool useShadow)
        {
            RodaQuestion window = Make(message, title, Picture(imageSource, useShadow));
            window.Add(DisplayString.sInterface_OK, true, isDefault: true, isCancel: true);
            window.Show();
        }

        public static void ShowOkCancel(string message, string title, RodaMessageImage image, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback) =>
            ShowOkCancel(null, message, title, image, OkButtonText, CancelButtonText, resultCallback);

        /// <summary>
        /// Roda addition (7 Dec 2026): centred over <paramref name="owner"/> (CenterScreen put the update question on
        /// whichever screen held the mouse, away from the Settings window that asked).
        /// </summary>
        public static void ShowOkCancel(Window owner, string message, string title, RodaMessageImage image, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback) =>
            Ask(owner, Make(message, title, image), OkButtonText, CancelButtonText, resultCallback);

        /// <summary>Roda addition (13 Dec 2026): two answers and Cancel; the first answers true, the second false,
        /// Cancel null (Exit Roda's "Restart Roda", in place of holding Shift).</summary>
        public static void ShowChoice(string message, string title, RodaMessageImage image, string firstText, string secondText, DialogResultDelegate resultCallback)
        {
            RodaQuestion window = Make(message, title, image);
            window.Add(firstText, true, isDefault: true);
            window.Add(secondText, false);
            window.Add(DisplayString.sInterface_Cancel, null, isCancel: true);
            Answers(window, resultCallback);
            ShowInFront(window);
        }

        /// <summary>Roda addition (24 Dec 2026): ShowOkCancel as a question to await. True for the OK button only.</summary>
        /// <param name="cancelIsDefault">Enter presses Cancel: for what cannot be undone.</param>
        public static Task<bool> AskAsync(Window owner, string message, string title, RodaMessageImage image, string okButtonText, bool cancelIsDefault = false)
        {
            var answer = new TaskCompletionSource<bool>();
            Ask(owner, Make(message, title, image), okButtonText, null, result => answer.TrySetResult(result == true), cancelIsDefault);
            return answer.Task;
        }

        /// <summary>ShowOkCancel with a control under the text.</summary>
        public static void ShowControl(string message, string title, RodaMessageImage image, UserControl control, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback) =>
            ShowControl(Make(message, title, image), control, OkButtonText, CancelButtonText, resultCallback);

        /// <param name="useShadow">Enable a drop shadow if the image may blend with the background.</param>
        public static void ShowControl(string message, string title, ImageSource imageSource, bool useShadow, UserControl control, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback)
        {
            ShowControl(Make(message, title, Picture(imageSource, useShadow)), control, OkButtonText, CancelButtonText, resultCallback);
        }

        private static UIElement Picture(ImageSource source, bool useShadow)
        {
            var picture = new Image { Source = source, Width = 32, Height = 32, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
            if (useShadow) picture.Effect = new DropShadowEffect { Color = Colors.Black, Direction = 270, ShadowDepth = 2, BlurRadius = 10, Opacity = 0.5 };
            return picture;
        }

        private static void ShowControl(RodaQuestion window, UserControl control, string okText, string cancelText, DialogResultDelegate resultCallback)
        {
            control.MinWidth = 300;
            window.Body.Children.Add(control);
            control.Focus();
            Ask(null, window, okText, cancelText, resultCallback);
        }

        private static void Ask(Window owner, RodaQuestion window, string okText, string cancelText, DialogResultDelegate resultCallback, bool cancelIsDefault = false)
        {
            window.Add(string.IsNullOrEmpty(okText) ? DisplayString.sInterface_OK : okText, true, isDefault: !cancelIsDefault);
            window.Add(string.IsNullOrEmpty(cancelText) ? DisplayString.sInterface_Cancel : cancelText, null, isDefault: cancelIsDefault, isCancel: true);
            if (owner != null && owner.IsVisible)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            Answers(window, resultCallback);
            ShowInFront(window);
        }

        internal static RodaQuestion Make(string message, string title, RodaMessageImage image) => Make(message, title, image switch
        {
            RodaMessageImage.Information => RodaQuestion.Sign(RodaQuestion.Information),
            RodaMessageImage.Warning => RodaQuestion.Sign(RodaQuestion.Warning),
            RodaMessageImage.Error => RodaQuestion.Sign(RodaQuestion.Error),
            RodaMessageImage.LogOff => Picture("LogOff"),
            RodaMessageImage.Restart => Picture("Restart"),
            RodaMessageImage.ShutDown => Picture("ShutDown"),
            _ => Picture("Roda"),
        });

        private static RodaQuestion Make(string message, string title, UIElement sign) => new RodaQuestion(message, title, sign) { Topmost = true };

        /// <summary>Only the shape of a picture is used, in the colour of the other signs.</summary>
        private static UIElement Picture(string name)
        {
            var shape = new BitmapImage(new Uri("pack://application:,,,/Roda.Common;component/Resources/dialogIcon" + name + ".png"));
            var sign = new Rectangle { Width = 28, Height = 28, OpacityMask = new ImageBrush(shape), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
            sign.SetResourceReference(Shape.FillProperty, "RodaAccent");
            return sign;
        }

        private static void Answers(RodaQuestion window, DialogResultDelegate resultCallback) => window.Closed += (s, e) => resultCallback?.Invoke(window.Answer);

        /// <summary>For a question the user's own click asked for: it takes the keyboard, also after the menu that opened it
        /// gave the keyboard back to a program (3153A).</summary>
        private static void ShowInFront(Window window)
        {
            window.Show();
            window.Activate();
        }
    }
}
