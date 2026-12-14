using SoundDock.Core.Models;

namespace SoundDock.Audio.Services;

public interface IAudioDeviceService : IDisposable
{
    event EventHandler? DevicesChanged;

    IReadOnlyList<AudioDevice> GetOutputDevices();
    IReadOnlyList<AudioDevice> GetInputDevices();
    AudioDevice? GetDefaultOutputDevice();
    AudioDevice? GetDefaultInputDevice();
    bool SetDefaultDevice(string deviceId);
    void SetDeviceVolume(string deviceId, float volume);
    void ToggleDeviceMute(string deviceId);
}
