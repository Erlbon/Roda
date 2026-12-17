// Roda addition (17 Dec 2026, card 3709A). Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.MenuBarExtensions.CoreAudio;
using System;
using System.Runtime.InteropServices;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Mutes or unmutes one program on the default speaker, as the volume mixer's mute button does (the same session
    /// mute, so the mixer shows it). A program that is not playing has no audio session yet, so the caller asks again
    /// from time to time; muting a program that makes no sound does nothing.
    /// </summary>
    public static class ProgramMute
    {
        /// <summary>The number of the program's audio sessions that are in the asked state afterwards.</summary>
        public static int Set(int processId, bool muted)
        {
            object device = null, manager = null, sessions = null;
            int confirmed = 0;
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                IMMDevice dev = enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia);
                device = dev;
                Guid iid = typeof(IAudioSessionManager2).GUID;
                dev.Activate(ref iid, Native.CLSCTX_ALL, IntPtr.Zero, out manager);
                IAudioSessionEnumerator list = ((IAudioSessionManager2)manager).GetSessionEnumerator();
                sessions = list;
                int count = list.GetCount();
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl session = list.GetSession(i);
                    try
                    {
                        if (((IAudioSessionControl2)session).GetProcessId(out uint pid) != 0 || pid != (uint)processId) continue;
                        var volume = (ISimpleAudioVolume)session;
                        Guid context = Guid.Empty;
                        volume.SetMute(muted ? 1 : 0, ref context);
                        if ((volume.GetMute() != 0) == muted) confirmed++;
                    }
                    finally { Marshal.ReleaseComObject(session); }
                }
                Marshal.ReleaseComObject(enumerator);
            }
            catch (COMException) { return confirmed; }   // no speaker, or Windows' audio service is restarting
            finally
            {
                foreach (object com in new[] { sessions, manager, device })
                    if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
            }
            return confirmed;
        }
    }
}
