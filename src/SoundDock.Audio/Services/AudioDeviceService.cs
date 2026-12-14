using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using SoundDock.Audio.Interop;
using SoundDock.Core.Models;

namespace SoundDock.Audio.Services;

public sealed class AudioDeviceService : IAudioDeviceService, IMMNotificationClient
{
    private static readonly PropertyKey FormFactorPropertyKey = new(
        new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0);

    private readonly MMDeviceEnumerator? _notificationEnumerator;
    private volatile bool _disposed;

    public event EventHandler? DevicesChanged;

    public AudioDeviceService()
    {
        try
        {
            _notificationEnumerator = new MMDeviceEnumerator();
            _notificationEnumerator.RegisterEndpointNotificationCallback(this);
        }
        catch
        {
            _notificationEnumerator?.Dispose();
            _notificationEnumerator = null;
        }
    }

    public IReadOnlyList<AudioDevice> GetOutputDevices() => EnumerateDevices(DataFlow.Render);

    public IReadOnlyList<AudioDevice> GetInputDevices() => EnumerateDevices(DataFlow.Capture);

    public AudioDevice? GetDefaultOutputDevice() => GetDefaultDevice(DataFlow.Render);

    public AudioDevice? GetDefaultInputDevice() => GetDefaultDevice(DataFlow.Capture);

    private AudioDevice? GetDefaultDevice(DataFlow flow)
    {
        if (_disposed)
        {
            return null;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var endpoint = enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
            return BuildDeviceModel(endpoint, endpoint.ID, isInput: flow == DataFlow.Capture);
        }
        catch
        {
            return null;
        }
    }

    public bool SetDefaultDevice(string deviceId)
    {
        if (_disposed || string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        IPolicyConfig? policyConfig = null;
        try
        {
            policyConfig = (IPolicyConfig)new PolicyConfigClient();
            Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(deviceId, Role.Console));
            Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(deviceId, Role.Multimedia));
            Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(deviceId, Role.Communications));
            return true;
        }
        catch
        {
            if (!_disposed)
            {
                DevicesChanged?.Invoke(this, EventArgs.Empty);
            }
            return false;
        }
        finally
        {
            if (policyConfig is not null && Marshal.IsComObject(policyConfig))
            {
                Marshal.ReleaseComObject(policyConfig);
            }
        }
    }

    public void SetDeviceVolume(string deviceId, float volume)
    {
        if (_disposed || string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var endpoint = enumerator.GetDevice(deviceId);
            var clamped = Math.Clamp(volume, 0f, 1f);
            endpoint.AudioEndpointVolume.MasterVolumeLevelScalar = clamped;
            if (clamped > 0f && endpoint.AudioEndpointVolume.Mute)
            {
                endpoint.AudioEndpointVolume.Mute = false;
            }
        }
        catch
        {
        }
    }

    public void ToggleDeviceMute(string deviceId)
    {
        if (_disposed || string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var endpoint = enumerator.GetDevice(deviceId);
            endpoint.AudioEndpointVolume.Mute = !endpoint.AudioEndpointVolume.Mute;
        }
        catch
        {
        }
    }

    private IReadOnlyList<AudioDevice> EnumerateDevices(DataFlow flow)
    {
        if (_disposed)
        {
            return [];
        }

        var isInput = flow == DataFlow.Capture;
        var devices = new List<AudioDevice>();

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var defaultId = TryReadDefaultEndpointId(enumerator, flow);
            var endpoints = enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
            foreach (var endpoint in endpoints)
            {
                using (endpoint)
                {
                    try
                    {
                        devices.Add(BuildDeviceModel(endpoint, defaultId, isInput));
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch
        {
        }

        return devices;
    }

    private static string? TryReadDefaultEndpointId(MMDeviceEnumerator enumerator, DataFlow flow)
    {
        try
        {
            using var endpoint = enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
            return endpoint.ID;
        }
        catch
        {
            return null;
        }
    }

    private static AudioDevice BuildDeviceModel(MMDevice endpoint, string? defaultId, bool isInput)
    {
        float volume = 0f;
        bool muted = false;

        try
        {
            volume = endpoint.AudioEndpointVolume.MasterVolumeLevelScalar;
            muted = endpoint.AudioEndpointVolume.Mute;
        }
        catch
        {
        }

        return new AudioDevice
        {
            Id = endpoint.ID,
            Name = endpoint.FriendlyName,
            DeviceType = isInput ? AudioDeviceType.Microphone : ResolveDeviceType(endpoint),
            IsInput = isInput,
            IsDefault = string.Equals(endpoint.ID, defaultId, StringComparison.OrdinalIgnoreCase),
            Volume = volume,
            IsMuted = muted
        };
    }

    private static AudioDeviceType ResolveDeviceType(MMDevice endpoint)
    {
        var name = endpoint.FriendlyName ?? string.Empty;

        if (name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("AirPods", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Buds", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("BT", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Bluetooth;
        }

        try
        {
            if (endpoint.Properties.Contains(FormFactorPropertyKey) &&
                endpoint.Properties[FormFactorPropertyKey].Value is int formFactor)
            {
                return formFactor switch
                {
                    3 or 5 => AudioDeviceType.Headphones,
                    4 => AudioDeviceType.Microphone,
                    _ => AudioDeviceType.Speakers
                };
            }
        }
        catch
        {
        }

        if (name.Contains("Headphone", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Headset", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Headphones;
        }

        if (name.Contains("Mic", StringComparison.OrdinalIgnoreCase))
        {
            return AudioDeviceType.Microphone;
        }

        return AudioDeviceType.Speakers;
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void IMMNotificationClient.OnDeviceRemoved(string deviceId)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (!_disposed && role == Role.Multimedia && (flow == DataFlow.Render || flow == DataFlow.Capture))
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
    {
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_notificationEnumerator is not null)
        {
            try
            {
                _notificationEnumerator.UnregisterEndpointNotificationCallback(this);
            }
            catch
            {
            }

            try
            {
                _notificationEnumerator.Dispose();
            }
            catch
            {
            }
        }
    }
}
