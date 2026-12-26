// Roda addition (17 Dec 2026, card 3709A). Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.MenuBarExtensions.CoreAudio;
using System;
using System.Runtime.InteropServices;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Mutes or unmutes one program on every speaker, as the volume mixer's mute button does (the same session
    /// mute, so the mixer shows it). A program that is not playing has no audio session yet, so the caller asks again
    /// from time to time; muting a program that makes no sound does nothing.
    /// </summary>
    public static class ProgramMute
    {
        /// <summary>The number of the program's audio sessions that are in the asked state afterwards.</summary>
        public static int Set(int processId, bool muted)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection speakers = null;
            int confirmed = 0;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                speakers = enumerator.EnumAudioEndpoints(EDataFlow.eRender, DeviceState.Active);
                for (uint i = 0; i < speakers.GetCount(); i++)
                {
                    try { confirmed += SetOn(speakers.Item(i), (uint)processId, muted); }
                    catch (COMException) { }   // this speaker was unplugged meanwhile; the program can still play on another
                }
            }
            catch (COMException) { }   // Windows' audio service is restarting
            finally { Release(speakers, enumerator); }
            return confirmed;
        }

        private static int SetOn(IMMDevice speaker, uint processId, bool muted)
        {
            object manager = null;
            IAudioSessionEnumerator list = null;
            int confirmed = 0;
            try
            {
                Guid iid = typeof(IAudioSessionManager2).GUID;
                speaker.Activate(ref iid, Native.CLSCTX_ALL, IntPtr.Zero, out manager);
                list = ((IAudioSessionManager2)manager).GetSessionEnumerator();
                int count = list.GetCount();
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl session = list.GetSession(i);
                    try
                    {
                        if (((IAudioSessionControl2)session).GetProcessId(out uint pid) != 0 || pid != processId) continue;
                        var volume = (ISimpleAudioVolume)session;
                        Guid context = Guid.Empty;
                        volume.SetMute(muted ? 1 : 0, ref context);
                        if ((volume.GetMute() != 0) == muted) confirmed++;
                    }
                    finally { Marshal.ReleaseComObject(session); }
                }
            }
            finally { Release(list, manager, speaker); }
            return confirmed;
        }

        private static void Release(params object[] parts)
        {
            foreach (object com in parts)
                if (com != null) Marshal.ReleaseComObject(com);
        }
    }
}
