using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace SoundDock.Audio.Interop;

[ComImport]
[Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    [PreserveSig]
    int GetMixFormat(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        out IntPtr format);

    [PreserveSig]
    int GetDeviceFormat(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In, MarshalAs(UnmanagedType.Bool)] bool isDefault,
        out IntPtr format);

    [PreserveSig]
    int ResetDeviceFormat(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId);

    [PreserveSig]
    int SetDeviceFormat(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In] IntPtr endpointFormat,
        [In] IntPtr mixFormat);

    [PreserveSig]
    int GetProcessingPeriod(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In, MarshalAs(UnmanagedType.Bool)] bool isDefault,
        out long defaultPeriod,
        out long minimumPeriod);

    [PreserveSig]
    int SetProcessingPeriod(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In] ref long period);

    [PreserveSig]
    int GetShareMode(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        out IntPtr shareMode);

    [PreserveSig]
    int SetShareMode(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In] IntPtr shareMode);

    [PreserveSig]
    int GetPropertyValue(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In, MarshalAs(UnmanagedType.Bool)] bool fxStore,
        [In] IntPtr propertyKey,
        out IntPtr propertyValue);

    [PreserveSig]
    int SetPropertyValue(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In, MarshalAs(UnmanagedType.Bool)] bool fxStore,
        [In] IntPtr propertyKey,
        [In] IntPtr propertyValue);

    [PreserveSig]
    int SetDefaultEndpoint(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In] Role role);

    [PreserveSig]
    int SetEndpointVisibility(
        [In, MarshalAs(UnmanagedType.LPWStr)] string deviceId,
        [In, MarshalAs(UnmanagedType.Bool)] bool visible);
}

[ComImport]
[Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
internal class PolicyConfigClient
{
}
