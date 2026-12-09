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
            BitmapImage retImage;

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
        /// Loads and returns the default bitmap image.
        /// </summary>
        /// <returns>The default Roda icon as a bitmap image.</returns>
        private BitmapImage GetDefaultImage()
        {
            return GetImage("Resources/dialogIconRoda.png");
        }
        private BitmapImage GetImage(string uri)
        {
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(uri, UriKind.RelativeOrAbsolute);
            bi.EndInit();

            return bi;
        }
    }
}
