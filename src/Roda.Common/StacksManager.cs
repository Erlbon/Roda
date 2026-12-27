using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Common.SupportingClasses;
using ManagedShell.Interop;
using ManagedShell.ShellFolders;
using static ManagedShell.Interop.NativeMethods;

namespace Roda.Common
{
    public class StacksManager : DependencyObject
    {
        // RodaPE change (2 Dec 2026, card 439A): %APPDATA%\Roda\StacksConfig.xml (was %APPDATA%\CairoStacksConfig.xml,
        // still read while the new file does not exist; saves write the new one).
        private readonly string stackConfigFile = RodaPaths.StacksConfigFile;
        private System.Xml.Serialization.XmlSerializer serializer;
        private NativeWindowEx _messageWindow;
        // Stacks whose folder could not be opened at start (a network or USB drive that is away): not shown, but kept in the file
        private readonly List<string> _away = new List<string>();
        private Dictionary<string, IntPtr> _notificationHandles = new Dictionary<string, IntPtr>();

        private InvokingObservableCollection<ShellFolder> _stackLocations = new InvokingObservableCollection<ShellFolder>(Application.Current.Dispatcher);
        private InvokingObservableCollection<ShellFolder> _removableDrives = new InvokingObservableCollection<ShellFolder>(Application.Current.Dispatcher);

        public InvokingObservableCollection<ShellFolder> StackLocations
        {
            get => _stackLocations;
            set
            {
                if (!Application.Current.Dispatcher.CheckAccess())
                {
                    Application.Current.Dispatcher.Invoke((Action)(() => StackLocations = value), null);
                    return;
                }

                _stackLocations = value;
            }
        }

        public InvokingObservableCollection<ShellFolder> RemovableDrives
        {
            get => _removableDrives;
            set
            {
                if (!Application.Current.Dispatcher.CheckAccess())
                {
                    Application.Current.Dispatcher.Invoke((Action)(() => RemovableDrives = value), null);
                    return;
                }

                _removableDrives = value;
            }
        }

        private static readonly StacksManager _instance = new StacksManager();
        public static StacksManager Instance => _instance;

        public StacksManager()
        {
            initialize();
        }

        private void initialize()
        {
            // this causes an exception, thanks MS!
            //serializer = new System.Xml.Serialization.XmlSerializer(typeof(List<String>));

            serializer = System.Xml.Serialization.XmlSerializer.FromTypes(new[] { typeof(List<string>) })[0];

            try
            {
                deserializeStacks();
            }
            catch (Exception e)
            {
                ShellLogger.Error($"StacksManager: Unable to deserialize stacks config: {e.Message}");
            }

            StackLocations.CollectionChanged += stackLocations_CollectionChanged;
            Settings.Instance.PropertyChanged += Settings_PropertyChanged;

            if (Settings.Instance.ShowStacksRemovableDrives)
            {
                setupRemovableDrives();
            }
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "ShowStacksRemovableDrives")
            {
                if (Settings.Instance.ShowStacksRemovableDrives)
                {
                    setupRemovableDrives();
                }
                else
                {
                    clearRemovableDrives();
                }
            }
        }

        private void registerRemovableDriveNotification(string path)
        {
            try
            {
                using (var dirHandle = CreateFile(path, FileAccess.Read, FileShare.ReadWrite,
                    IntPtr.Zero, FileMode.Open, (FileAttributes)FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero))
                {
                    DEV_BROADCAST_HANDLE dbi = new DEV_BROADCAST_HANDLE
                    {
                        dbch_devicetype = DBT_DEVTYP_HANDLE,
                        dbch_reserved = 0,
                        dbch_handle = dirHandle.DangerousGetHandle(),
                        dbch_hdevnotify = IntPtr.Zero,
                        dbch_nameoffset = 0
                    };

                    dbi.dbch_size = Marshal.SizeOf(dbi);
                    IntPtr buffer = Marshal.AllocHGlobal(dbi.dbch_size);
                    IntPtr hNotification;
                    try
                    {
                        Marshal.StructureToPtr(dbi, buffer, false);
                        hNotification = RegisterDeviceNotification(_messageWindow.Handle, buffer, 0);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }

                    if (hNotification == IntPtr.Zero)
                    {
                        ShellLogger.Warning($"StacksManager: Unable to register notifications for device.");
                        return;
                    }

                    _notificationHandles.Add(path, hNotification);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"StacksManager: Unable to register notifications for device: {e.Message}");
            }
        }

        private void unregisterRemovableDriveNotification(string path)
        {
            try
            {
                IntPtr handle;
                if (_notificationHandles.TryGetValue(path, out handle))
                {
                    UnregisterDeviceNotification(handle);
                    _notificationHandles.Remove(path);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"StacksManager: Unable to unregister notifications for device: {e.Message}");
            }
        }

        private void setupRemovableDrives()
        {
            if (_messageWindow == null)
            {
                try
                {
                    // create window to receive device change events
                    _messageWindow = new NativeWindowEx();
                    _messageWindow.CreateHandle(new System.Windows.Forms.CreateParams());
                    _messageWindow.MessageReceived += MessageWindowProc;
                }
                catch (Exception e)
                {
                    ShellLogger.Warning($"StacksManager: Unable to create message window: {e.Message}");
                }
            }

            // Get the initial set of drives
            populateRemovableDrives();
        }

        private void clearRemovableDrives()
        {
            if (_messageWindow != null)
            {
                try
                {
                    _messageWindow.DestroyHandle();
                    _messageWindow = null;
                }
                catch (Exception e)
                {
                    ShellLogger.Warning($"StacksManager: Unable to destroy message window: {e.Message}");
                }
            }

            foreach (ShellFolder drive in RemovableDrives)
            {
                unregisterRemovableDriveNotification(drive.Path);
                drive.Dispose();
            }

            RemovableDrives.Clear();
        }

        private void MessageWindowProc(ref System.Windows.Forms.Message msg, ref bool handled)
        {
            // Update our drive list when a volume is added or removed

            if ((WM)msg.Msg != WM.DEVICECHANGE)
            {
                return;
            }

            if (msg.WParam == (IntPtr)DBT_DEVICEQUERYREMOVE)
            {
                // A device is being removed for a drive we're watching
                // Stop watchers, as they prevent device removal
                foreach (ShellFolder drive in RemovableDrives)
                {
                    drive.StopWatchingChanges();
                }
                return;
            }
            else if (msg.WParam == (IntPtr)DBT_DEVICEQUERYREMOVEFAILED)
            {
                // No changes, resume watchers that we stopped above
                foreach (ShellFolder drive in RemovableDrives)
                {
                    drive.BeginWatchingChanges();
                }
                return;
            }

            if ((msg.WParam != (IntPtr)DBT_DEVICEARRIVAL && msg.WParam != (IntPtr)DBT_DEVICEREMOVECOMPLETE) ||
                Marshal.ReadInt32(msg.LParam, 4) != DBT_DEVTYP_VOLUME)
            {
                // We only want to proceed further for volumes added or removed
                return;
            }

            populateRemovableDrives();

            if (msg.WParam == (IntPtr)DBT_DEVICEREMOVECOMPLETE)
            {
                // Resume watchers that we stopped above, now that we have removed the drive from the list
                foreach (ShellFolder drive in RemovableDrives)
                {
                    drive.BeginWatchingChanges();
                }
                return;
            }
        }

        private void populateRemovableDrives()
        {
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                List<DriveInfo> drivesToAdd = new List<DriveInfo>();
                List<ShellFolder> drivesToRemove = new List<ShellFolder>();

                foreach (DriveInfo drive in drives)
                {
                    if (drive.IsReady && drive.DriveType == DriveType.Removable)
                    {
                        drivesToAdd.Add(drive);
                    }
                }

                foreach (ShellFolder drive in RemovableDrives)
                {
                    int driveIndex = drivesToAdd.FindIndex(d => d.Name == drive.Path);
                    if (driveIndex < 0)
                    {
                        drivesToRemove.Add(drive);
                    }
                    else
                    {
                        drivesToAdd.RemoveAt(driveIndex);
                    }
                }

                foreach (DriveInfo drive in drivesToAdd)
                {
                    // RodaPE change (2 Dec 2026, card 442): loadAsync from the ShellFolderLoadAsync setting (default true)
                    RemovableDrives.Add(new ShellFolder(drive.Name, IntPtr.Zero, Settings.Instance.ShellFolderLoadAsync));
                    registerRemovableDriveNotification(drive.Name);
                }

                foreach (ShellFolder drive in drivesToRemove)
                {
                    unregisterRemovableDriveNotification(drive.Path);
                    RemovableDrives.Remove(drive);
                    drive.Dispose();
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"StacksManager: Error populating removable drives: {e.Message}");
            }
        }

        private void stackLocations_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            serializeStacks();
        }

        public bool AddLocation(string path)
        {
            if (CanAdd(path))
            {
                ShellFolder dir = new ShellFolder(path, IntPtr.Zero, Settings.Instance.ShellFolderLoadAsync); // card 442

                if (dir.IsNavigableFolder)
                {
                    _away.Remove(path);
                    StackLocations.Add(dir);
                    return true;
                }

                dir.Dispose();
            }

            return false;
        }

        public bool CanAdd(string path)
        {
            return !string.IsNullOrEmpty(path) && StackLocations.All(i => i.Path != path);
        }

        public void RemoveLocation(ShellFolder directory)
        {
            directory.Dispose();
            StackLocations.Remove(directory);
        }

        public void RemoveLocation(string path)
        {
            for (int i = 0; i < StackLocations.Count; i++)
            {
                if (StackLocations[i].Path == path)
                {
                    StackLocations[i].Dispose();
                    StackLocations.RemoveAt(i);
                    break;
                }
            }
        }

        private void serializeStacks()
        {
            List<string> locationPaths = new List<string>();
            foreach (ShellFolder dir in StackLocations)
            {
                locationPaths.Add(dir.Path);
            }
            locationPaths.AddRange(_away);
            System.Xml.XmlWriterSettings settings = new System.Xml.XmlWriterSettings
            {
                Indent = true,
                IndentChars = "    "
            };
            // RodaPE change (2 Dec 2026, card 425): written to .tmp, then swapped in (one .bak kept), never in place
            try
            {
                Helpers.AtomicFile.Write(stackConfigFile, tmp =>
                {
                    using (System.Xml.XmlWriter writer = System.Xml.XmlWriter.Create(tmp, settings))
                        serializer.Serialize(writer, locationPaths);
                });
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"StacksManager: Unable to save stacks config: {e.Message}");
            }
        }

        private void deserializeStacks()
        {
            string readFile = RodaPaths.ReadPath(stackConfigFile, RodaPaths.OldStacksConfigFile);   // card 439A
            if (ShellHelper.Exists(readFile))
            {
                using System.Xml.XmlReader reader = System.Xml.XmlReader.Create(readFile);

                if (serializer.Deserialize(reader) is List<string> locationPaths)
                {
                    foreach (string path in locationPaths)
                    {
                        if (!AddLocation(path) && CanAdd(path)) _away.Add(path);
                    }
                }
            }
            else
            {
                // Add some default folders on first run
                AddLocation(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.None));
                AddLocation(KnownFolders.GetPath(KnownFolder.Downloads, NativeMethods.KnownFolderFlags.None));

                // Save
                serializeStacks();
            }
        }
    }
}
