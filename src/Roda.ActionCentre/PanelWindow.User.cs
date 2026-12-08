// Roda addition (7 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The panel's footer shows who is signed in: Windows' account picture (the one Settings, Accounts, Your info
    /// shows) in a small circle, and the name Windows shows for the account; the first letter in a circle when there is
    /// no picture. Erlend, 7 Dec 2026: "Also a small profile image of the logged in user."
    /// </summary>
    public partial class PanelWindow
    {
        private void LoadUser()
        {
            string name = DisplayName();
            UserName.Text = name;
            UserName.ToolTip = Environment.UserDomainName + "\\" + Environment.UserName;
            UserInitial.Text = string.IsNullOrEmpty(name) ? "" : name.Substring(0, 1).ToUpperInvariant();

            string picture = AccountPicturePath();
            if (picture == null) return;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;   // the file is not kept open
                bmp.DecodePixelWidth = 64;
                bmp.UriSource = new Uri(picture);
                bmp.EndInit();
                bmp.Freeze();
                UserPicture.Fill = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
                UserPicture.Visibility = Visibility.Visible;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: account picture: " + ex.Message); }
        }

        /// <summary>The picture Windows keeps for this account (HKLM ...\AccountPicture\Users\{SID}, Image96 or the
        /// nearest size), or null.</summary>
        private static string AccountPicturePath()
        {
            try
            {
                string sid = WindowsIdentity.GetCurrent().User?.Value;
                if (sid == null) return null;
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid);
                if (key == null) return null;
                foreach (string size in new[] { "Image96", "Image64", "Image192", "Image208", "Image240", "Image448", "Image424", "Image40", "Image32" })
                {
                    if (key.GetValue(size) is string path && File.Exists(path)) return path;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: account picture path: " + ex.Message); }
            return null;
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetUserNameEx(int nameFormat, StringBuilder name, ref uint size);

        /// <summary>The account's display name (a full name where Windows has one), else the user name.</summary>
        private static string DisplayName()
        {
            try
            {
                var sb = new StringBuilder(256);
                uint size = (uint)sb.Capacity;
                if (GetUserNameEx(3 /* NameDisplay */, sb, ref size) && sb.Length > 0) return sb.ToString();
            }
            catch (Exception) { }
            return Environment.UserName;
        }
    }
}
