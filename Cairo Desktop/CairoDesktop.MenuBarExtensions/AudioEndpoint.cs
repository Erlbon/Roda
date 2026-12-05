using System;
using System.Runtime.InteropServices;

namespace CairoDesktop.MenuBarExtensions
{
    /// <summary>
    /// Roda addition (5 Dec 2026): the default speaker's master volume and mute, through Windows' Core Audio
    /// (IAudioEndpointVolume). ManagedShell's VolumeHelper can only read; the panel's volume item sets as well.
    /// Every call can throw (no audio service, no speaker): the caller catches.
    /// </summary>
    internal static class AudioEndpoint
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float level);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        private static IAudioEndpointVolume Open()
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Check(enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out IMMDevice device));
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            Check(device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object endpoint));
            return (IAudioEndpointVolume)endpoint;
        }

        private static void Check(int hr)
        {
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }

        /// <summary>0 to 1.</summary>
        public static float GetVolume()
        {
            Check(Open().GetMasterVolumeLevelScalar(out float v));
            return v;
        }

        public static void SetVolume(float level)
        {
            Guid ctx = Guid.Empty;
            Check(Open().SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, level)), ref ctx));
        }

        public static bool GetMute()
        {
            Check(Open().GetMute(out bool m));
            return m;
        }

        public static void SetMute(bool mute)
        {
            Guid ctx = Guid.Empty;
            Check(Open().SetMute(mute, ref ctx));
        }
    }
}
