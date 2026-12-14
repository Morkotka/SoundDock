using SoundDock.Core.Models;

namespace SoundDock.Audio.Services;

public interface IAudioDeviceService : IDisposable
{
    event EventHandler? DevicesChanged;
    event EventHandler<(string DeviceId, float Volume, bool IsMuted)>? ActiveVolumeChanged;

    IReadOnlyList<AudioDevice> GetOutputDevices();
    IReadOnlyList<AudioDevice> GetInputDevices();
    AudioDevice? GetDefaultOutputDevice();
    bool SetDefaultDevice(string deviceId);
    void SetDeviceVolume(string deviceId, float volume);
    void ToggleDeviceMute(string deviceId);
}
