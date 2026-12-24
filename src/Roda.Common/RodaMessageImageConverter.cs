using System;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.Common
{
    /// <summary>
    /// Converts the specified RodaMessageImage to an ImageSource to be bound to.
    /// </summary>
    [ValueConversion(typeof(RodaMessageImage), typeof(ImageSource))]
    public class RodaMessageImageConverter : IValueConverter
    {
        /// <summary>
        /// Converts the specified RodaMessageImage value to an ImageSource.
        /// </summary>
        /// <param name="value">The RodaMessageImage specified.</param>
        /// <param name="targetType">The target type to convert to.</param>
        /// <param name="parameter">The parameter for converter.</param>
        /// <param name="culture">The culture to convert for.</param>
        /// <returns>An image source representing the RodaMessageImage.</returns>
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            RodaMessageImage imageType = (RodaMessageImage)value;
            ImageSource retImage;

            switch (imageType)
            {
                case RodaMessageImage.Error:
                    retImage = GetImage("Resources/dialogIconError.png");
                    break;
                case RodaMessageImage.Information:
                    retImage = GetImage("Resources/dialogIconInformation.png");
                    break;
                case RodaMessageImage.Warning:
                    retImage = GetImage("Resources/dialogIconWarning.png");
                    break;
                case RodaMessageImage.LogOff:
                    retImage = GetImage("Resources/dialogIconLogOff.png");
                    break;
                case RodaMessageImage.Restart:
                    retImage = GetImage("Resources/dialogIconRestart.png");
                    break;
                case RodaMessageImage.ShutDown:
                    retImage = GetImage("Resources/dialogIconShutDown.png");
                    break;
                default:
                    retImage = GetDefaultImage();
                    break;
            }

            return retImage;
        }

        /// <summary>
        /// Not Implemented.
        /// </summary>
        /// <param name="value">The parameter is not used.</param>
        /// <param name="targetType">The parameter is not used.</param>
        /// <param name="parameter">The parameter is not used.</param>
        /// <param name="culture">The parameter is not used.</param>
        /// <returns>None, Not Implemented.</returns>
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Loads and returns the default image.
        /// </summary>
        /// <returns>The default Roda icon.</returns>
        private ImageSource GetDefaultImage()
        {
            return GetImage("Resources/dialogIconRoda.png");
        }

        /// <summary>Roda change (24 Dec 2026): the pictures are black, unseen on a dark dialog, so only their shape is used, in the
        /// colour of the dialog's text.</summary>
        private ImageSource GetImage(string uri)
        {
            var shape = new BitmapImage(new Uri("pack://application:,,,/Roda.Common;component/" + uri));
            var ink = (Brush)System.Windows.Application.Current.FindResource("DialogMessageForeground");
            var area = new RectangleGeometry(new System.Windows.Rect(0, 0, shape.Width, shape.Height));
            return new DrawingImage(new DrawingGroup { OpacityMask = new ImageBrush(shape), Children = { new GeometryDrawing(ink, null, area) } });
        }
    }
}
