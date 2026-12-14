using SoundDock.App.Infrastructure;
using SoundDock.Core.Models;

namespace SoundDock.App.ViewModels;

public sealed class AudioDeviceViewModel : ObservableObject
{
    private bool _isDefault;

    public string Id { get; }
    public string Name { get; }
    public AudioDeviceType DeviceType { get; }
    public bool IsInput { get; }
    public float Volume { get; }

    public bool IsDefault
    {
        get => _isDefault;
        set => SetProperty(ref _isDefault, value);
    }

    public string Glyph => DeviceType switch
    {
        AudioDeviceType.Headphones => "\uE7F6",
        AudioDeviceType.Bluetooth => "\uE702",
        AudioDeviceType.Microphone => "\uE720",
        _ => "\uE7F5"
    };

    public string Subtitle => DeviceType switch
    {
        AudioDeviceType.Headphones => "Headphones",
        AudioDeviceType.Bluetooth => "Bluetooth Audio",
        AudioDeviceType.Microphone => "Microphone",
        _ => "Speakers"
    };

    public AudioDeviceViewModel(AudioDevice model)
    {
        Id = model.Id;
        Name = model.Name;
        DeviceType = model.DeviceType;
        IsInput = model.IsInput;
        Volume = model.Volume;
        _isDefault = model.IsDefault;
    }
}
