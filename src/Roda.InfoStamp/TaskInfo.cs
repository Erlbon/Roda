using System;
using System.Runtime.InteropServices;

namespace Roda.InfoStamp
{
    /// <summary>
    /// A scheduled task as Windows' Task Scheduler sees it (its COM object, the same in every language; schtasks.exe's
    /// text is not). Reads only; the switch on and off goes through schtasks.exe with administrator rights.
    /// </summary>
    public sealed class TaskInfo
    {
        public bool Exists { get; private set; }
        public bool Enabled { get; private set; }
        public DateTime? NextRun { get; private set; }

        public static TaskInfo Read(string taskName)
        {
            var info = new TaskInfo();
            object service = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) return info;
                service = Activator.CreateInstance(t);
                dynamic s = service;
                s.Connect();
                dynamic folder = s.GetFolder("\\");
                dynamic task = folder.GetTask(taskName);   // throws when there is no such task
                info.Exists = true;
                info.Enabled = (bool)task.Enabled;
                DateTime next = (DateTime)task.NextRunTime;
                if (next.Year > 1900) info.NextRun = next;
            }
            catch (Exception)
            {
                // no task, or no Task Scheduler (RodaPE): nothing known
            }
            finally
            {
                if (service != null && Marshal.IsComObject(service)) Marshal.ReleaseComObject(service);
            }
            return info;
        }
    }
}
