// RodaPE change (2 Dec 2026, card 412): Bing wallpaper is desktop-build only (left out of the RodaPE build);
// https instead of http, a working 24-hour cache check, the download meant for a worker thread
// (Desktop.xaml.cs starts it with DownloadAsync), a half-finished download never taken for a cached picture,
// and the picture loaded without keeping the file locked (so the next day's download can replace it).
#if !RODAPE
namespace CairoDesktop.DynamicDesktop.SupportingClasses
{
    using System;
    using System.Drawing;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Threading.Tasks;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using System.Xml.Linq;

    namespace BingPhotoOfDayClient
    {
        /// <summary>
        /// A class designed to download the bing photo of the day
        /// </summary>
        /// <remarks>
        /// https://www.codeproject.com/Tips/1044421/Use-Bing-Photo-of-the-Day-in-Your-Application
        /// </remarks>
        public class BingWallPaperClient
        {
            // TODO: This should be moved to a plugin at some point

            private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

            private readonly string _feed;
            private readonly string _tempfilename;
            private readonly string _tempcoppyright;
            private bool _loadcalled;

            public BingWallPaperClient()
            {
                var tempdir = Path.GetTempPath();
                _tempfilename = Path.Combine(tempdir, "bingphotooftheday.jpg");
                _tempcoppyright = Path.Combine(tempdir, "bingphotooftheday.txt");
                _loadcalled = false;

                //photo of the day data in XML format
                _feed = "https://www.bing.com/HPImageArchive.aspx?format=xml&idx=0&n=1&mkt=en-US";
            }

            /// <summary>
            /// True when today's picture (less than 24 hours old) and its copyright text are on disk already.
            /// </summary>
            public bool IsCached
            {
                get
                {
                    if (!File.Exists(_tempfilename) || !File.Exists(_tempcoppyright))
                    {
                        return false;
                    }

                    FileInfo fi = new FileInfo(_tempfilename);
                    return fi.Length > 0 && (DateTime.UtcNow - fi.LastWriteTimeUtc).TotalHours < 24;
                }
            }

            /// <summary>
            /// Downloads the photo of the day synchronously (network: call it from a worker thread).
            /// Does nothing but read the cached copyright text when the cache is fresh.
            /// </summary>
            public void DownLoad()
            {
                if (IsCached)
                {
                    CopyRightData = File.ReadAllText(_tempcoppyright);
                    _loadcalled = true;
                    return;
                }

                string xml = _http.GetStringAsync(_feed).GetAwaiter().GetResult();
                var document = XDocument.Parse(xml).Elements().Elements().FirstOrDefault();
                if (document == null)
                {
                    throw new InvalidDataException("Bing photo of the day: empty feed");
                }

                var url = (from i in document.Elements()
                           where i.Name == "url"
                           select i.Value.ToString()).FirstOrDefault();

                if (string.IsNullOrEmpty(url))
                {
                    throw new InvalidDataException("Bing photo of the day: no picture in the feed");
                }

                var imgurl = "https://www.bing.com" + url;

                var copyright = (from i in document.Elements()
                                 where i.Name == "copyright"
                                 select i.Value.ToString()).FirstOrDefault();

                var cplink = (from i in document.Elements()
                              where i.Name == "copyrightlink"
                              select i.Value.ToString()).FirstOrDefault();

                byte[] image = _http.GetByteArrayAsync(imgurl).GetAwaiter().GetResult();

                // write to a temporary name first, so a broken download is never taken for a cached picture
                string partial = _tempfilename + ".part";
                File.WriteAllBytes(partial, image);
                File.Move(partial, _tempfilename, true);

                CopyRightData = copyright + Environment.NewLine + cplink;
                File.WriteAllText(_tempcoppyright, CopyRightData);

                _loadcalled = true;
            }

            /// <summary>
            /// Asynchronous & await-able version of the download routine
            /// </summary>
            /// <returns>An await-able task</returns>
            public Task DownloadAsync()
            {
                return Task.Run(() =>
                {
                    DownLoad();
                });
            }

            /// <summary>
            /// Gets the Photo of the day in a WPF compliant ImageSource
            /// </summary>
            public ImageSource WPFPhotoOfTheDay
            {
                get
                {
                    if (!_loadcalled)
                    {
                        throw new InvalidOperationException("Call the DownLoad() method first");
                    }

                    BitmapImage image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.UriSource = new Uri(_tempfilename);
                    image.EndInit();
                    return image;
                }
            }
            /// <summary>
            /// Gets the Photo of the day in a Windows Forms compliant ImageSource
            /// </summary>
            public Bitmap WFPhotoOfTheDay
            {
                get
                {
                    if (!_loadcalled)
                    {
                        throw new InvalidOperationException("Call the DownLoad() method first");
                    }

                    return new Bitmap(_tempfilename);
                }
            }

            /// <summary>
            /// CopyRight data information
            /// </summary>
            public string CopyRightData
            {
                get;
                private set;
            }
        }
    }
}
#endif
