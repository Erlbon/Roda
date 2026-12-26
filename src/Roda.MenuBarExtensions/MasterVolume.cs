// Roda addition (11 Dec 2026, 1629B; the owner: "Also add volume control. Vol 0 mutes, Vol 100 is full"). Licensed under
// the Apache License 2.0, like the rest of this tree. The default speaker's volume for the search fields' "vol 40"
// command: opened, set and let go each time, so it needs no volume popup and follows a change of speaker. The menu
// bar's volume item hears the change through Windows' own notice, as it hears Windows' own slider.

using Roda.Common;
using Roda.MenuBarExtensions.CoreAudio;
using System;
using System.Runtime.InteropServices;

namespace Roda.MenuBarExtensions
{
    internal static class MasterVolume
    {
        // Not the popup's own context, so the popup redraws when the search changes the level.
        private static readonly Guid Context = new Guid("9b6a3c51-2e7d-4f0a-8c4b-61d5e2f7a903");

        /// <summary>Lets the search fields use the speaker (SpeakerVolume).</summary>
        public static void Register()
        {
            SpeakerVolume.Set = Set;
            SpeakerVolume.Current = Current;
        }

        public static void Set(int percent)
        {
            percent = VolumeLogic.Clamp(percent);
            Use(vol =>
            {
                Guid ctx = Context;
                if (percent == 0)
                {
                    vol.SetMute(1, ref ctx);   // "Vol 0 mutes": the level stays, so "vol" with a number brings it back
                    return;
                }
                vol.SetMasterVolumeLevelScalar(percent / 100f, ref ctx);
                vol.SetMute(0, ref ctx);
            });
        }

        public static (int Percent, bool Muted)? Current()
        {
            (int, bool)? result = null;
            try
            {
                Use(vol =>
                {
                    vol.GetMasterVolumeLevelScalar(out float level);
                    result = (VolumeLogic.Percent(level), vol.GetMute() != 0);
                });
            }
            catch (COMException) { }   // no speaker answers
            return result;
        }

        private static void Use(Action<IAudioEndpointVolume> action)
        {
            IMMDeviceEnumerator devices = null;
            IMMDevice speaker = null;
            IAudioEndpointVolume vol = null;
            try
            {
                devices = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                speaker = devices.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia);
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                speaker.Activate(ref iid, Native.CLSCTX_ALL, IntPtr.Zero, out object o);
                vol = (IAudioEndpointVolume)o;
                action(vol);
            }
            catch (Exception ex)
            {
                // no speaker (none plugged in, or the audio service is stopped): nothing to set
                ManagedShell.Common.Logging.ShellLogger.Warning("Volume command: " + ex.Message);
                throw;
            }
            finally
            {
                if (vol != null) Marshal.ReleaseComObject(vol);
                if (speaker != null) Marshal.ReleaseComObject(speaker);
                if (devices != null) Marshal.ReleaseComObject(devices);
            }
        }
    }
}
