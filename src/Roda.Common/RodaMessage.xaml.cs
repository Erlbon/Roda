using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Roda.Common
{
    /// <summary>
    /// Provides a custom message dialog for Roda.
    /// </summary>
    public partial class RodaMessage : Window
    {
        public delegate void DialogResultDelegate(bool? result);

        private static DependencyProperty buttonsProperty = DependencyProperty.Register("Buttons", typeof(MessageBoxButton), typeof(RodaMessage));
        private static DependencyProperty imageProperty = DependencyProperty.Register("Image", typeof(RodaMessageImage), typeof(RodaMessage));
        private static DependencyProperty messageProperty = DependencyProperty.Register("Message", typeof(string), typeof(RodaMessage));

        /// <summary>
        /// Initializes a new instance of the RodaMessage class.
        /// </summary>
        public RodaMessage()
        {
            InitializeComponent();
        }

        #region Public Properties
        /// <summary>
        /// Gets or sets the content of the message.
        /// </summary>
        /// <value>The contents of the message.</value>
        public string Message
        {
            get
            {
                return (string)GetValue(messageProperty);
            }

            set
            {
                SetValue(messageProperty, value);
            }
        }

        /// <summary>
        /// Gets or sets the type of image to display in the dialog.
        /// </summary>
        /// <value>The type of image to display.</value>
        public RodaMessageImage Image
        {
            get
            {
                return (RodaMessageImage)GetValue(imageProperty);
            }

            set
            {
                SetValue(imageProperty, value);
            }
        }

        /// <summary>
        /// Gets or sets the type of buttons to display.
        /// </summary>
        /// <value>The button combination to use.</value>
        public MessageBoxButton Buttons
        {
            get
            {
                return (MessageBoxButton)GetValue(buttonsProperty);
            }

            set
            {
                SetValue(buttonsProperty, value);
            }
        }

        public DialogResultDelegate ResultCallback;
        #endregion

        #region Static Methods
        /// <summary>
        /// Displays the Roda message as an alert with implicit settings.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="image">The image to display.</param>
        /// <returns>void</returns>
        [STAThread]
        public static void Show(string message, string title, RodaMessageImage image)
        {
            Show(message, title, MessageBoxButton.OK, image, null);
        }

        /// <summary>
        /// Displays the Roda message Dialog with implicit settings.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="buttons">The buttons configuration to use.</param>
        /// <param name="image">The image to display.</param>
        /// <returns>void</returns>
        public static void Show(string message, string title, MessageBoxButton buttons, RodaMessageImage image)
        {
            Show(message, title, buttons, image, null);
        }

        /// <summary>
        /// Displays the Roda message Dialog with implicit settings.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="buttons">The buttons configuration to use.</param>
        /// <param name="image">The image to display.</param>
        /// <param name="resultCallback">The delegate to execute upon user action.</param>
        /// <param name="toFront">Roda addition: for the one question put by a program that was started from outside (a
        /// double-click on an APK), which came up behind the window in front. Every other message keeps coming up as before:
        /// a background job's message takes the focus from nobody.</param>
        /// <returns>void</returns>
        public static void Show(string message, string title, MessageBoxButton buttons, RodaMessageImage image, DialogResultDelegate resultCallback, bool toFront = false)
        {
            RodaMessage msgDialog = new RodaMessage
            {
                Message = message,
                Title = title,
                Image = image,
                Buttons = buttons,
                ResultCallback = resultCallback
            };

            if (toFront) msgDialog.ShowInFront();
            else msgDialog.Show();
        }

        /// <summary>
        /// Displays the Roda message as an alert with implicit settings.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="imageSource">The image source to display.</param>
        /// <param name="useShadow">Enable a drop shadow if the image may blend with the background.</param>
        /// <returns>void</returns>
        [STAThread]
        public static void Show(string message, string title, ImageSource imageSource, bool useShadow)
        {
            RodaMessage msgDialog = new RodaMessage
            {
                Message = message,
                Title = title,
                Buttons = MessageBoxButton.OK
            };

            msgDialog.MessageIconImage.Source = imageSource;

            if (useShadow)
            {
                msgDialog.MessageIconImage.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 270,
                    ShadowDepth = 2,
                    BlurRadius = 10,
                    Opacity = 0.5
                };
            }

            msgDialog.Show();
        }

        /// <summary>
        /// Displays the Roda message Dialog with OK/Cancel buttons, implicit settings, custom image and button text.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="image">The path to the image for the dialog.</param>
        /// <param name="OkButtonText">The text for the OK button.</param>
        /// <param name="CancelButtonText">The text for the cancel button.</param>
        /// <param name="resultCallback">The delegate to execute upon user action.</param>
        /// <returns>void</returns>
        public static void ShowOkCancel(string message, string title, RodaMessageImage image, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback)
        {
            if (string.IsNullOrEmpty(CancelButtonText))
            {
                CancelButtonText = Localization.DisplayString.sInterface_Cancel;
            }

            if(string.IsNullOrEmpty(OkButtonText))
            {
                OkButtonText = Localization.DisplayString.sInterface_OK;
            }

            RodaMessage msgDialog = new RodaMessage();
            msgDialog.Message = message;
            msgDialog.Title = title;
            msgDialog.Buttons = MessageBoxButton.OKCancel;
            msgDialog.Image = image;
            msgDialog.ResultCallback = resultCallback;
            msgDialog.OkButton.Content = OkButtonText;
            msgDialog.CancelButton.Content = CancelButtonText;

            msgDialog.ShowInFront();
        }

        /// <summary>Roda addition (13 Dec 2026): two answers and Cancel; the first answers true, the second false,
        /// Cancel null (Exit Roda's "Restart Roda", in place of holding Shift).</summary>
        public static void ShowChoice(string message, string title, RodaMessageImage image, string firstText, string secondText, DialogResultDelegate resultCallback)
        {
            RodaMessage msgDialog = new RodaMessage();
            msgDialog.Message = message;
            msgDialog.Title = title;
            msgDialog.Buttons = MessageBoxButton.YesNoCancel;
            msgDialog.Image = image;
            msgDialog.ResultCallback = resultCallback;
            msgDialog.YesButton.Content = firstText;
            msgDialog.NoButton.Content = secondText;
            msgDialog.CancelButton.Content = Localization.DisplayString.sInterface_Cancel;

            msgDialog.ShowInFront();
        }

        /// <summary>
        /// Roda addition (7 Dec 2026): as ShowOkCancel, but centred over <paramref name="owner"/> (CenterScreen put the
        /// update question on whichever screen held the mouse, away from the Settings window that asked).
        /// </summary>
        public static RodaMessage ShowOkCancel(Window owner, string message, string title, RodaMessageImage image, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback)
        {
            RodaMessage msgDialog = new RodaMessage();
            msgDialog.Message = message;
            msgDialog.Title = title;
            msgDialog.Buttons = MessageBoxButton.OKCancel;
            msgDialog.Image = image;
            msgDialog.ResultCallback = resultCallback;
            msgDialog.OkButton.Content = string.IsNullOrEmpty(OkButtonText) ? Localization.DisplayString.sInterface_OK : OkButtonText;
            msgDialog.CancelButton.Content = string.IsNullOrEmpty(CancelButtonText) ? Localization.DisplayString.sInterface_Cancel : CancelButtonText;
            if (owner != null && owner.IsVisible)
            {
                msgDialog.Owner = owner;
                msgDialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            msgDialog.ShowInFront();
            return msgDialog;
        }

        /// <summary>
        /// Roda addition (24 Dec 2026): ShowOkCancel as a question to await. True for the OK button; false for Cancel and
        /// for a question that was closed without an answer (Alt+F4, or its owner closed).
        /// </summary>
        /// <param name="cancelIsDefault">Enter presses Cancel: for what cannot be undone.</param>
        public static Task<bool> AskAsync(Window owner, string message, string title, RodaMessageImage image, string okButtonText, bool cancelIsDefault = false)
        {
            var answer = new TaskCompletionSource<bool>();
            RodaMessage dialog = ShowOkCancel(owner, message, title, image, okButtonText, null, result => answer.TrySetResult(result == true));
            dialog.OkButton.IsDefault = !cancelIsDefault;
            dialog.CancelButton.IsDefault = cancelIsDefault;
            // a button closes the dialog before it answers, so "closed" waits its turn behind the button
            dialog.Closed += (s, e) => dialog.Dispatcher.BeginInvoke(new Action(() => answer.TrySetResult(false)));
            return answer.Task;
        }

        /// <summary>
        /// Displays the Roda message Dialog with custom control, OK/Cancel buttons, implicit settings, custom image and button text.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="image">The path to the image for the dialog.</param>
        /// <param name="control">The custom control to embed within the dialog.</param>
        /// <param name="OkButtonText">The text for the OK button.</param>
        /// <param name="CancelButtonText">The text for the cancel button.</param>
        /// <param name="resultCallback">The delegate to execute upon user action.</param>
        /// <returns>void</returns>
        public static void ShowControl(string message, string title, RodaMessageImage image, UserControl control, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback)
        {
            if (string.IsNullOrEmpty(CancelButtonText))
            {
                CancelButtonText = Localization.DisplayString.sInterface_Cancel;
            }

            if (string.IsNullOrEmpty(OkButtonText))
            {
                OkButtonText = Localization.DisplayString.sInterface_OK;
            }

            RodaMessage msgDialog = new RodaMessage();
            msgDialog.Message = message;
            msgDialog.Title = title;
            msgDialog.Buttons = MessageBoxButton.OKCancel;
            msgDialog.Image = image;
            msgDialog.ResultCallback = resultCallback;
            msgDialog.OkButton.Content = OkButtonText;
            msgDialog.CancelButton.Content = CancelButtonText;

            msgDialog.ContentPanel.Children.Add(control);
            control.Focus();

            msgDialog.ShowInFront();
        }

        /// <summary>
        /// Displays the Roda message Dialog with custom control, OK/Cancel buttons, implicit settings, custom image and button text.
        /// </summary>
        /// <param name="message">The message to display.</param>
        /// <param name="title">The title of the dialog.</param>
        /// <param name="imageSource">The image source to display.</param>
        /// <param name="useShadow">Enable a drop shadow if the image may blend with the background.</param>
        /// <param name="control">The custom control to embed within the dialog.</param>
        /// <param name="OkButtonText">The text for the OK button.</param>
        /// <param name="CancelButtonText">The text for the cancel button.</param>
        /// <param name="resultCallback">The delegate to execute upon user action.</param>
        /// <returns>void</returns>
        public static void ShowControl(string message, string title, ImageSource imageSource, bool useShadow, UserControl control, string OkButtonText, string CancelButtonText, DialogResultDelegate resultCallback)
        {
            if (string.IsNullOrEmpty(CancelButtonText))
            {
                CancelButtonText = Localization.DisplayString.sInterface_Cancel;
            }

            if (string.IsNullOrEmpty(OkButtonText))
            {
                OkButtonText = Localization.DisplayString.sInterface_OK;
            }

            RodaMessage msgDialog = new RodaMessage();
            msgDialog.Message = message;
            msgDialog.Title = title;
            msgDialog.Buttons = MessageBoxButton.OKCancel;

            msgDialog.MessageIconImage.Source = imageSource;

            if (useShadow)
            {
                msgDialog.MessageIconImage.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 270,
                    ShadowDepth = 2,
                    BlurRadius = 10,
                    Opacity = 0.5
                };
            }

            msgDialog.ResultCallback = resultCallback;
            msgDialog.OkButton.Content = OkButtonText;
            msgDialog.CancelButton.Content = CancelButtonText;

            msgDialog.ContentPanel.Children.Add(control);
            control.Focus();

            msgDialog.ShowInFront();
        }
        #endregion

        /// <summary>For a question the user's own click asked for: it takes the keyboard, also after the menu that opened it
        /// gave the keyboard back to a program (3153A).</summary>
        private void ShowInFront()
        {
            Show();
            Activate();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
            ResultCallback?.Invoke(true);
        }

        private void NoButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
            ResultCallback?.Invoke(false);
        }

        // Cancel answers null, so a question with two answers and Cancel (ShowChoice) can tell Cancel from the second
        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
            ResultCallback?.Invoke(null);
        }

        private void messageWindow_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DragMove();
        }
    }
}
