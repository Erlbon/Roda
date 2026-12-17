using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.MenuBar.Spokes;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3322A): "CSV/SQL..." in the Roda menu's Tools box starts Spoke-Quaero, the CSV/SQL
    /// client, a program of its own (3320C). Greyed with the reason while the part is not on this PC; "Get Spoke-Quaero..."
    /// then adds it from the Spokes page. Desktop build only.
    /// </summary>
    public class OpenQuaeroCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenQuaeroCommandInfo _info = new OpenQuaeroCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            string exe = OpenQuaeroCommandInfo.FindExe();
            if (exe == null) return false;
            try
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }
    }

    public class OpenQuaeroCommandInfo : IRodaCommandInfo, IRodaCommandGreyed, INotifyPropertyChanged
    {
        public const string PartId = "quaero";

        public event PropertyChangedEventHandler PropertyChanged;

        public OpenQuaeroCommandInfo()
        {
            // an Add or Remove by the Spoke Manager lifts or sets the grey at once
            SpokeManager.Instance.Changed += id =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("GreyedReason"))));
        }

        public static string FindExe()
        {
            var part = SpokeManager.Instance.Find(PartId);
            string folder = SpokeManager.Instance.FolderOf(part);
            if (folder == null) return null;
            string exe = Path.Combine(folder, part.Check);
            return File.Exists(exe) ? exe : null;
        }

        public string GreyedReason => FindExe() == null ? AutoTranslate.Text("Spoke-Quaero is not installed") : null;

        public string GetPartId => FindExe() == null ? PartId : null;

        public string Identifier => "OpenQuaero";

        public string Description => "Starts Spoke-Quaero: SQL on CSV files.";

        public string Label => AutoTranslate.Text("CSV/SQL...");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
