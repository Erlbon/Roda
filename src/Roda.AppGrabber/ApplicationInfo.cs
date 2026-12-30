using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    [Serializable()]
    public class ApplicationInfo : IEquatable<ApplicationInfo>, IComparable<ApplicationInfo>, INotifyPropertyChanged
    {
        /// <summary>
        /// This object holds the basic information necessary for identifying an application.
        /// </summary>
		public ApplicationInfo()
        {
            Name = "";
            Path = "";
        }

        #region Properties
        private bool _iconLoading;
        // RodaPE change (2 Dec 2026, card 432): retry state for an icon that failed
        public const int MaxIconTries = 3;
        public static readonly TimeSpan IconRetryAfter = TimeSpan.FromSeconds(30);
        private bool _iconIsFallback;
        private int _iconTries;
        private DateTime _iconFailedAt = DateTime.MinValue;

        private string name;
        /// <summary>
        /// The friendly name of this application.
        /// </summary>
        public string Name
        {
            get { return name; }
            set
            {
                name = value;
                OnPropertyChanged();
            }
        }

        private string path;
        /// <summary>
        /// Path to the shortcut.
        /// </summary>
        public string Path
        {
            get { return path; }
            set
            {
                path = value;
                OnPropertyChanged();
            }
        }

        public string PathDirectory
        {
            get
            {
                if (IsStoreApp)
                    return DisplayString.sProgramsMenu;
                else
                {
                    try
                    {
                        return System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Path));
                    }
                    catch
                    {
                        return "";
                    }
                }
            }
        }

        private string target;
        /// <summary>
        /// Path to the executable.
        /// </summary>
        public string Target
        {
            get { return target; }
            set
            {
                target = value;
                OnPropertyChanged();
            }
        }

        private string iconColor;
        /// <summary>
        /// Icon plate background color
        /// </summary>
        public string IconColor
        {
            get
            {
                if (!string.IsNullOrEmpty(iconColor))
                    return iconColor;
                else
                    return "Transparent";
            }
            set
            {
                iconColor = value;
                OnPropertyChanged();
            }
        }

        private bool allowRunAsAdmin;
        /// <summary>
        /// If the application allows the user to run it as an administrator.
        /// </summary>
        public bool AllowRunAsAdmin
        {
            get { return allowRunAsAdmin; }
            set
            {
                allowRunAsAdmin = value;
                OnPropertyChanged();
            }
        }

        private bool alwaysAdmin;
        /// <summary>
        /// If the user has chosen to run the app as admin always.
        /// </summary>
        public bool AlwaysAdmin
        {
            get { return alwaysAdmin; }
            set
            {
                alwaysAdmin = value;
                OnPropertyChanged();
            }
        }

        private bool askAlwaysAdmin;
        /// <summary>
        /// Whether the UI should ask if the app should be always run as admin (set true after running as admin once)
        /// </summary>
        public bool AskAlwaysAdmin
        {
            get { return askAlwaysAdmin; }
            set
            {
                askAlwaysAdmin = value;
                OnPropertyChanged();
            }
        }

        private ImageSource icon;
        /// <summary>
        /// ImageSource used to denote the application's icon in a graphical environment.
        /// </summary>
        public ImageSource Icon
        {
            get
            {
                // RodaPE change (2 Dec 2026, card 432): the icon task has error handling. A failure (a COM class missing in
                // the PE) gives the default icon and is logged; the real icon is tried again later (after 30 s, at most
                // 3 tries in all) instead of never. The icon is frozen before it is assigned (it is made off the UI thread).
                bool retry = _iconIsFallback && _iconTries < MaxIconTries && DateTime.UtcNow - _iconFailedAt > IconRetryAfter;
                if ((icon == null || retry) && !_iconLoading)
                {
                    _iconLoading = true;
                    _iconTries++;

                    // 2833 (B2, 12 Dec 2026): on Roda's icon worker, which has a time limit per icon and gives a kind of
                    // file that missed twice the plain icon for the session (it used to be ManagedShell's icon thread,
                    // which one hung icon handler stopped for good). A miss is logged there.
                    IconWork.Shared.Run(IconKind, () =>
                    {
                        ImageSource loaded = GetAssociatedIcon();
                        if (loaded != null && !loaded.IsFrozen && loaded.CanFreeze) loaded.Freeze();
                        return loaded;
                    }).ContinueWith(done =>
                    {
                        ImageSource result = done.Status == TaskStatus.RanToCompletion ? done.Result : null;
                        bool fallback = false;

                        if (result == null)
                        {
                            fallback = true;
                            try { result = IconImageConverter.GetDefaultIcon(); } catch { result = null; }
                        }

                        try
                        {
                            if (result != null && !result.IsFrozen && result.CanFreeze) result.Freeze();
                        }
                        catch (Exception ex)
                        {
                            ShellLogger.Debug($"ApplicationInfo: could not freeze the icon for {Name}: {ex.Message}");
                        }

                        _iconIsFallback = fallback;
                        if (fallback) _iconFailedAt = DateTime.UtcNow;
                        if (result != null && (icon == null || !fallback)) Icon = result;
                        _iconLoading = false;
                    }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                }

                return icon;
            }
            set
            {
                icon = value;
                OnPropertyChanged();
            }
        }

        /// <summary>2833 (B2): what counts as one kind for the icon worker's misses.</summary>
        public string IconKind => IsStoreApp ? nameof(IsStoreApp) : IconWork.KindOf(Path);

        public bool IsStoreApp
        {
            get
            {
                return path.StartsWith("appx:");
            }
        }

        private bool isNew;
        /// <summary>Roda addition (8 Dec 2026, 2378B): a newly installed program, placed straight into its category; the
        /// menu shows a small blue dot by it until it is first opened. Saved in the Programs list.</summary>
        public bool IsNew
        {
            get { return isNew; }
            set
            {
                if (isNew == value) return;
                isNew = value;
                OnPropertyChanged();
            }
        }

        private string subCategory;
        /// <summary>Roda addition (8 Dec 2026, 2376C): the finer freedesktop category (WebBrowser, TextEditor...) the
        /// program was sorted into, or null. Shown as a grey group heading when its category has more than eight
        /// programs. Saved in the Programs list.</summary>
        public string SubCategory
        {
            get { return subCategory; }
            set
            {
                subCategory = value;
                OnPropertyChanged();
            }
        }

        /// <summary>Roda addition (8 Dec 2026, 2380B): a Start Menu shortcut that is not a program (Uninstall, Help,
        /// readme, a web link). Hidden from the Programs menu; the search still finds it. Not saved.</summary>
        public bool IsHelper { get; set; }

        /// <summary>Roda addition (11 Dec 2026): what the shortcut passes to its program, so the menu can tell a program
        /// from a text file or a settings panel opened through one (ProgramFilter). Read from the shortcut; not saved.</summary>
        public string Arguments { get; set; }

        /// <summary>Roda addition (10 Dec 2026, 2650A): an Android app, made by the Android room as a shortcut in a
        /// Start menu folder "Android apps" (2651A). Its icon gets a small green mark.</summary>
        public bool IsAndroid => IsAndroidShortcut(path);

        /// <summary>Roda addition (26 Dec 2026): a Linux program, a shortcut WSLg made (microsoft/wslg, WSLDVCPlugin): its target is
        /// wslg.exe and its arguments are "-d distribution --cd directory -- command". Shown in the program panel's Linux room.</summary>
        public bool IsLinux => IsLinuxShortcut(target);

        /// <summary>Roda addition (26 Dec 2026): the small tag a search result carries for a Linux or Android program, which the
        /// Programs menu no longer lists ("Linux (Ubuntu)", "Android"); null for any other program.</summary>
        public string KindTag => IsLinux ? "Linux" + " (" + (LinuxDistribution ?? "WSL") + ")" : IsAndroid ? "Android" : null;

        /// <summary>The distribution a Linux shortcut runs in (the word after "-d"), or null.</summary>
        public string LinuxDistribution => IsLinux ? DistributionOf(Arguments) : null;

        public static bool IsLinuxShortcut(string targetPath) =>
            string.Equals(System.IO.Path.GetFileName(targetPath ?? ""), "wslg.exe", StringComparison.OrdinalIgnoreCase);

        public static string DistributionOf(string arguments)
        {
            string[] words = (arguments ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int d = Array.FindIndex(words, w => w == "-d" || w == "--distribution");
            return d >= 0 && d + 1 < words.Length ? words[d + 1] : null;
        }

        /// <summary>True for a shortcut in a Start menu folder named "Android apps".</summary>
        public static bool IsAndroidShortcut(string lnkPath) => InStartFolder(lnkPath, "Android apps");

        /// <summary>Roda addition (21 Dec 2026, 3910C): a web app, made by the Programs menu's "Add a web app" as a
        /// shortcut in a Start menu folder "Web apps". Its icon gets a small globe.</summary>
        public bool IsWebApp => IsWebAppShortcut(path);

        /// <summary>True for a shortcut in a Start menu folder named "Web apps".</summary>
        public static bool IsWebAppShortcut(string lnkPath) => InStartFolder(lnkPath, "Web apps");

        /// <summary>Roda addition (27 Dec 2026): Garrio, which Roda opens itself and lists as a shortcut while it is installed
        /// (RodaShortcut). It has no uninstaller: it is removed under "Roda and its parts".</summary>
        public bool IsGarrio => IsGarrioShortcut(path);

        public static bool IsGarrioShortcut(string lnkPath) =>
            IsInRodaFolder(lnkPath, "Garrio.lnk");

        /// <summary>The change board's line (30 Dec 2026): a window of Roda's own, so there is nothing to uninstall.</summary>
        public bool IsChangeBoard => IsInRodaFolder(path, "Change board.lnk");

        private static bool IsInRodaFolder(string lnkPath, string file) =>
            InStartFolder(lnkPath, "Roda") && System.IO.Path.GetFileName(lnkPath).Equals(file, StringComparison.OrdinalIgnoreCase);

        private static bool InStartFolder(string lnkPath, string folderName)
        {
            if (string.IsNullOrEmpty(lnkPath) || !lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
            string dir = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(lnkPath) ?? "");
            return string.Equals(dir, folderName, StringComparison.OrdinalIgnoreCase);
        }

        private bool isHidden;
        /// <summary>Roda addition (8 Dec 2026, 2383A 2384B): hidden by the user in the menu's edit mode: gone from the
        /// category columns and from All programs, still found by the search. Saved in the Programs list.</summary>
        public bool IsHidden
        {
            get { return isHidden; }
            set
            {
                if (isHidden == value) return;
                isHidden = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsShownInMenu));
            }
        }

        private bool isGroupHidden;
        /// <summary>Roda addition (8 Dec 2026, 2385A): the heading the program sits under is hidden, so the program is
        /// too. Worked out by the menu; not saved.</summary>
        public bool IsGroupHidden
        {
            get { return isGroupHidden; }
            set
            {
                if (isGroupHidden == value) return;
                isGroupHidden = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsShownInMenu));
            }
        }

        /// <summary>Roda addition (8 Dec 2026): neither the program nor its heading is hidden.</summary>
        public bool IsShownInMenu => !isHidden && !isGroupHidden;

        private bool isMarkedForRemoval;
        /// <summary>Roda addition (8 Dec 2026, 2387B): marked with the bin in edit mode, to be uninstalled. Not saved.</summary>
        public bool IsMarkedForRemoval
        {
            get { return isMarkedForRemoval; }
            set
            {
                if (isMarkedForRemoval == value) return;
                isMarkedForRemoval = value;
                OnPropertyChanged();
            }
        }

        private bool? isOftenRemoved;
        /// <summary>Roda addition (8 Dec 2026, 2388A): on Roda's offline list of programs people usually remove
        /// (OftenRemoved); the menu shows a small tag in edit mode. Not saved.</summary>
        public bool IsOftenRemoved
        {
            get
            {
                if (isOftenRemoved == null)
                {
                    try { isOftenRemoved = OftenRemoved.Shipped.Matches(this); }
                    catch { isOftenRemoved = false; }
                }
                return isOftenRemoved.Value;
            }
        }

        private bool canHide = true;
        /// <summary>Roda addition (8 Dec 2026): false for a row of All programs whose program is in no category, so
        /// there is nothing in the menu to hide. Worked out by the menu; not saved.</summary>
        public bool CanHide
        {
            get { return canHide; }
            set
            {
                if (canHide == value) return;
                canHide = value;
                OnPropertyChanged();
            }
        }

        private Category category;
        /// <summary>
        /// The Category object to which this ApplicationInfo object belongs.
        /// Note: DO NOT ASSIGN MANUALLY. This property should only be set by a Category object when adding/removing from its internal list.
        /// </summary>
        public Category Category
        {
            get { return category; }
            set
            {
                category = value;
                OnPropertyChanged();
            }
        }
        #endregion

        public override string ToString()
        {
            return $"Name={Name} Path={Path}";
        }

        public static bool operator ==(ApplicationInfo x, ApplicationInfo y)
        {
            // cast to object to prevent stack overflow
            if ((object)x == null && (object)y == null)
                return true;
            else if ((object)x == null || (object)y == null)
               return false;

            return x.Equals(y);
        }

        public static bool operator !=(ApplicationInfo x, ApplicationInfo y)
        {
            return !(x == y);
        }

        private ImageSource GetAssociatedIcon()
        {
            IconSize size = IconSize.Small;
            if (Category != null && Category.Type == AppCategoryType.QuickLaunch && Settings.Instance.TaskbarIconSize != IconSize.Small)
                size = IconSize.Large;

            return GetIconImageSource(size);
        }

        /// <summary>
        /// Gets an ImageSource object representing the associated icon of a file.
        /// </summary>
        public ImageSource GetIconImageSource(IconSize size, bool returnDefault = true)
        {
            if (IsStoreApp)
            {
                var storeApp = ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(Target);

                if (storeApp == null)
                {
                    return returnDefault ? IconImageConverter.GetDefaultIcon() : null;
                }

                return storeApp.GetIconImageSource(size);
            }

            IntPtr hIcon = ShellIcons.ForFile(Path, size);
            if (hIcon == IntPtr.Zero && Path.EndsWith(".lnk") && !string.IsNullOrEmpty(Target))
            {
                // Retry with target if this is a shortcut
                hIcon = ShellIcons.ForFile(Target, size);
            }

            return IconImageConverter.GetImageFromHIcon(hIcon, returnDefault);
        }

        public static ApplicationInfo FromStoreApp(ManagedShell.UWPInterop.StoreApp storeApp)
        {
            ApplicationInfo ai = new ApplicationInfo();
            ai.Name = storeApp.DisplayName;
            ai.Path = "appx:" + storeApp.AppUserModelId;
            ai.Target = storeApp.AppUserModelId;
            ai.IconColor = storeApp.IconColor;
            ai.AllowRunAsAdmin = storeApp.EntryPoint?.ToLower() == "windows.fulltrustapplication" || storeApp.HostId?.ToLower() == "pwa";

            return ai;
        }

        #region IEquatable
        /// <summary>
        /// Determines if this ApplicationInfo object refers to the same application as another ApplicationInfo object.
        /// </summary>
        /// <param name="other">ApplicationInfo object to compare to.</param>
        /// <returns>True if the Name and Path values are equal, False if not.</returns>
        public bool Equals(ApplicationInfo other)
        {
            if (ReferenceEquals(other, null)) return false;
            if (ReferenceEquals(this, other)) return true;
            //if (this.Name != other.Name) return false; -- because apps can be renamed, this is no longer valid
            if (Path == other.Path)
            {
                return true;
            }
            if (!string.IsNullOrEmpty(Path) && System.IO.Path.GetExtension(Path).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                if (Target == other.Target && Name == other.Name)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Determines if this ApplicationInfo object refers to the same application as another ApplicationInfo object.
        /// </summary>
        /// <param name="obj">Object to compare to.</param>
        /// <returns>True if the Name and Path values are equal, False if not.</returns>
        public override bool Equals(object obj)
        {
            if (!(obj is ApplicationInfo))
                return false;
            return Equals((ApplicationInfo)obj);
        }

        public override int GetHashCode()
        {
            int hashCode = 0;
            if (Name != null)
                hashCode ^= Name.GetHashCode();
            if (Path != null)
                hashCode ^= Path.GetHashCode();
            return hashCode;
        }
        #endregion

        #region IComparable
        /// <summary>
        /// Is this object greater than, less than, or equal to another ApplicationInfo? (For sorting purposes only)
        /// </summary>
        /// <param name="other">Object to compare to.</param>
        /// <returns>0 if same, negative if less, positive if more.</returns>
        public int CompareTo(ApplicationInfo other)
        {
            if (ReferenceEquals(other, null)) return 1;
            return string.Compare(Name, other.Name, StringComparison.CurrentCulture);
        }
        #endregion

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }

}
