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

    private readonly MMDeviceEnumerator _enumerator;
    private readonly IPolicyConfig _policyConfig;
    private readonly object _gate = new();
    private MMDevice? _watchedOutput;
    private MMDevice? _watchedInput;
    private bool _disposed;

    public event EventHandler? DevicesChanged;
    public event EventHandler<(string DeviceId, float Volume, bool IsMuted)>? ActiveVolumeChanged;

    public AudioDeviceService()
    {
        _enumerator = new MMDeviceEnumerator();
        _policyConfig = (IPolicyConfig)new PolicyConfigClient();
        _enumerator.RegisterEndpointNotificationCallback(this);
        RefreshVolumeWatchers();
    }

    public IReadOnlyList<AudioDevice> GetOutputDevices() => EnumerateDevices(DataFlow.Render);

    public IReadOnlyList<AudioDevice> GetInputDevices() => EnumerateDevices(DataFlow.Capture);

    public AudioDevice? GetDefaultOutputDevice()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            try
            {
                using var endpoint = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return BuildDeviceModel(endpoint, endpoint.ID, isInput: false);
            }
            catch (COMException)
            {
                return null;
            }
        }
    }

    public bool SetDefaultDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return false;
            }

            try
            {
                Marshal.ThrowExceptionForHR(_policyConfig.SetDefaultEndpoint(deviceId, Role.Console));
                Marshal.ThrowExceptionForHR(_policyConfig.SetDefaultEndpoint(deviceId, Role.Multimedia));
                Marshal.ThrowExceptionForHR(_policyConfig.SetDefaultEndpoint(deviceId, Role.Communications));
                RefreshVolumeWatchers();
                return true;
            }
            catch (Exception ex) when (ex is COMException or ArgumentException)
            {
                DevicesChanged?.Invoke(this, EventArgs.Empty);
                return false;
            }
        }
    }

    public void SetDeviceVolume(string deviceId, float volume)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                using var endpoint = _enumerator.GetDevice(deviceId);
                var clamped = Math.Clamp(volume, 0f, 1f);
                endpoint.AudioEndpointVolume.MasterVolumeLevelScalar = clamped;
                if (clamped > 0f && endpoint.AudioEndpointVolume.Mute)
                {
                    endpoint.AudioEndpointVolume.Mute = false;
                }
            }
            catch (COMException)
            {
            }
        }
    }

    public void ToggleDeviceMute(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                using var endpoint = _enumerator.GetDevice(deviceId);
                endpoint.AudioEndpointVolume.Mute = !endpoint.AudioEndpointVolume.Mute;
            }
            catch (COMException)
            {
            }
        }
    }

    private void RefreshVolumeWatchers()
    {
        DetachWatcher(ref _watchedOutput, OnOutputVolumeNotification);
        DetachWatcher(ref _watchedInput, OnInputVolumeNotification);

        _watchedOutput = AttachWatcher(DataFlow.Render, OnOutputVolumeNotification);
        _watchedInput = AttachWatcher(DataFlow.Capture, OnInputVolumeNotification);
    }

    private MMDevice? AttachWatcher(DataFlow flow, AudioEndpointVolumeNotificationDelegate handler)
    {
        try
        {
            var device = _enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
            device.AudioEndpointVolume.OnVolumeNotification += handler;
            return device;
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static void DetachWatcher(ref MMDevice? device, AudioEndpointVolumeNotificationDelegate handler)
    {
        if (device is null)
        {
            return;
        }

        try
        {
            device.AudioEndpointVolume.OnVolumeNotification -= handler;
        }
        catch (COMException)
        {
        }

        device.Dispose();
        device = null;
    }

    private void OnOutputVolumeNotification(AudioVolumeNotificationData data)
    {
        var id = _watchedOutput?.ID;
        if (!string.IsNullOrEmpty(id))
        {
            ActiveVolumeChanged?.Invoke(this, (id, data.MasterVolume, data.Muted));
        }
    }

    private void OnInputVolumeNotification(AudioVolumeNotificationData data)
    {
        var id = _watchedInput?.ID;
        if (!string.IsNullOrEmpty(id))
        {
            ActiveVolumeChanged?.Invoke(this, (id, data.MasterVolume, data.Muted));
        }
    }

    private IReadOnlyList<AudioDevice> EnumerateDevices(DataFlow flow)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return [];
            }

            var isInput = flow == DataFlow.Capture;
            var defaultId = TryReadDefaultEndpointId(flow);
            var devices = new List<AudioDevice>();

            try
            {
                var endpoints = _enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
                foreach (var endpoint in endpoints)
                {
                    using (endpoint)
                    {
                        try
                        {
                            devices.Add(BuildDeviceModel(endpoint, defaultId, isInput));
                        }
                        catch (COMException)
                        {
                        }
                    }
                }
            }
            catch (COMException)
            {
            }

            return devices;
        }
    }

    private string? TryReadDefaultEndpointId(DataFlow flow)
    {
        try
        {
            using var endpoint = _enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
            return endpoint.ID;
        }
        catch (COMException)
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
        catch (COMException)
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
        catch (COMException)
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
        lock (_gate)
        {
            if (!_disposed)
            {
                RefreshVolumeWatchers();
            }
        }
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
        => DevicesChanged?.Invoke(this, EventArgs.Empty);

    void IMMNotificationClient.OnDeviceRemoved(string deviceId)
        => DevicesChanged?.Invoke(this, EventArgs.Empty);

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (role == Role.Multimedia && (flow == DataFlow.Render || flow == DataFlow.Capture))
        {
            lock (_gate)
            {
                if (!_disposed)
                {
                    RefreshVolumeWatchers();
                }
            }
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
    {
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DetachWatcher(ref _watchedOutput, OnOutputVolumeNotification);
            DetachWatcher(ref _watchedInput, OnInputVolumeNotification);

            try
            {
                _enumerator.UnregisterEndpointNotificationCallback(this);
            }
            catch (COMException)
            {
            }

            _enumerator.Dispose();
        }
    }
}
