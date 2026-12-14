using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using SoundDock.App.Infrastructure;
using SoundDock.Audio.Services;
using SoundDock.Core.Models;
using SoundDock.Core.Services;
using Application = System.Windows.Application;

namespace SoundDock.App.ViewModels;

public sealed class MainPanelViewModel : ObservableObject, IDisposable
{
    private readonly IAudioDeviceService _audioService;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _reloadDebounceTimer;

    private List<AudioDevice> _cachedOutputs = [];
    private List<AudioDevice> _cachedInputs = [];
    private bool _isInputTab;
    private bool _suppressVolumeUpdate;
    private int _activeVolumePercent;
    private bool _isActiveMuted;
    private int _hiddenCount;
    private string _activeDeviceSummary = "No active devices";
    private int _volumeApplyVersion;

    public ObservableCollection<AudioDeviceViewModel> VisibleDevices { get; } = [];

    public ICommand SelectDeviceCommand { get; }
    public ICommand SwitchTabCommand { get; }
    public ICommand ToggleMuteCommand { get; }
    public ICommand HideDeviceCommand { get; }
    public ICommand RestoreHiddenCommand { get; }

    public bool IsInputTab
    {
        get => _isInputTab;
        private set => SetProperty(ref _isInputTab, value);
    }

    public bool IsActiveMuted
    {
        get => _isActiveMuted;
        private set
        {
            if (SetProperty(ref _isActiveMuted, value))
            {
                OnPropertyChanged(nameof(VolumeGlyph));
            }
        }
    }

    public string VolumeGlyph => IsActiveMuted || ActiveVolumePercent == 0 ? "\uE74F" : "\uE767";

    public int HiddenCount
    {
        get => _hiddenCount;
        private set
        {
            if (SetProperty(ref _hiddenCount, value))
            {
                OnPropertyChanged(nameof(HasHiddenDevices));
                OnPropertyChanged(nameof(RestoreHiddenText));
            }
        }
    }

    public bool HasHiddenDevices => HiddenCount > 0;
    public string RestoreHiddenText => $"Show {HiddenCount} hidden";

    public int ActiveVolumePercent
    {
        get => _activeVolumePercent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (SetProperty(ref _activeVolumePercent, clamped))
            {
                OnPropertyChanged(nameof(VolumeGlyph));
                if (!_suppressVolumeUpdate)
                {
                    var list = IsInputTab ? _cachedInputs : _cachedOutputs;
                    var idx = list.FindIndex(d => d.IsDefault);
                    if (idx >= 0)
                    {
                        var current = list[idx];
                        list[idx] = current with { Volume = clamped / 100f, IsMuted = false };
                        IsActiveMuted = false;
                        if (!IsInputTab)
                        {
                            UpdateSummary(list[idx]);
                        }

                        var version = Interlocked.Increment(ref _volumeApplyVersion);
                        var id = current.Id;
                        _ = Task.Run(() =>
                        {
                            if (Volatile.Read(ref _volumeApplyVersion) == version)
                            {
                                _audioService.SetDeviceVolume(id, clamped / 100f);
                            }
                        });
                    }
                }
            }
        }
    }

    public string ActiveDeviceSummary
    {
        get => _activeDeviceSummary;
        private set => SetProperty(ref _activeDeviceSummary, value);
    }

    public event EventHandler? RequestClose;
    public event EventHandler<AudioDevice?>? ActiveDeviceChanged;

    public MainPanelViewModel(IAudioDeviceService audioService, SettingsService settingsService)
    {
        _audioService = audioService;
        _settingsService = settingsService;

        _reloadDebounceTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(140)
        };
        _reloadDebounceTimer.Tick += async (_, _) =>
        {
            _reloadDebounceTimer.Stop();
            await ReloadDevicesAsync();
        };

        SelectDeviceCommand = new RelayCommand(p =>
        {
            if (p is AudioDeviceViewModel device)
            {
                SelectDevice(device);
            }
        });

        SwitchTabCommand = new RelayCommand(p =>
        {
            var nextTab = string.Equals(p as string, "Input", StringComparison.OrdinalIgnoreCase);
            if (IsInputTab != nextTab)
            {
                IsInputTab = nextTab;
                ApplyVisibleList();
            }
        });

        ToggleMuteCommand = new RelayCommand(_ => ToggleActiveMute());

        HideDeviceCommand = new RelayCommand(p =>
        {
            if (p is AudioDeviceViewModel device)
            {
                HideDevice(device);
            }
        });

        RestoreHiddenCommand = new RelayCommand(_ => RestoreAllHidden());

        _audioService.DevicesChanged += OnDevicesChanged;
        _audioService.ActiveVolumeChanged += OnActiveVolumeChanged;
        _ = ReloadDevicesAsync();
    }

    public void ToggleDefaultOutputMute()
    {
        var defaultOut = _cachedOutputs.FirstOrDefault(d => d.IsDefault);
        if (defaultOut is not null)
        {
            _ = Task.Run(() => _audioService.ToggleDeviceMute(defaultOut.Id));
        }
    }

    private void ToggleActiveMute()
    {
        var active = (IsInputTab ? _cachedInputs : _cachedOutputs).FirstOrDefault(d => d.IsDefault);
        if (active is not null)
        {
            _ = Task.Run(() => _audioService.ToggleDeviceMute(active.Id));
        }
    }

    private void HideDevice(AudioDeviceViewModel device)
    {
        var settings = _settingsService.Current;
        if (!settings.HiddenDeviceIds.Contains(device.Id, StringComparer.OrdinalIgnoreCase))
        {
            settings.HiddenDeviceIds.Add(device.Id);
            _settingsService.Save(settings);
            ApplyVisibleList();
        }
    }

    private void RestoreAllHidden()
    {
        var settings = _settingsService.Current;
        if (settings.HiddenDeviceIds.Count > 0)
        {
            settings.HiddenDeviceIds.Clear();
            _settingsService.Save(settings);
            ApplyVisibleList();
        }
    }

    public async Task ReloadDevicesAsync()
    {
        var (outputs, inputs) = await Task.Run(() =>
            (_audioService.GetOutputDevices().ToList(), _audioService.GetInputDevices().ToList()));

        _cachedOutputs = outputs;
        _cachedInputs = inputs;

        ApplyVisibleList();

        var defaultOut = _cachedOutputs.FirstOrDefault(d => d.IsDefault);
        UpdateSummary(defaultOut);
        ActiveDeviceChanged?.Invoke(this, defaultOut);
    }

    private void ApplyVisibleList()
    {
        var hidden = _settingsService.Current.HiddenDeviceIds;
        var source = IsInputTab ? _cachedInputs : _cachedOutputs;

        VisibleDevices.Clear();
        int hiddenInTab = 0;
        foreach (var item in source)
        {
            if (hidden.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
            {
                hiddenInTab++;
                continue;
            }
            VisibleDevices.Add(new AudioDeviceViewModel(item));
        }

        HiddenCount = hiddenInTab;

        var active = source.FirstOrDefault(d => d.IsDefault);
        _suppressVolumeUpdate = true;
        IsActiveMuted = active?.IsMuted ?? false;
        ActiveVolumePercent = active is null ? 0 : (active.IsMuted ? 0 : (int)Math.Round(active.Volume * 100));
        _suppressVolumeUpdate = false;
    }

    private void SelectDevice(AudioDeviceViewModel target)
    {
        if (_audioService.SetDefaultDevice(target.Id))
        {
            var list = IsInputTab ? _cachedInputs : _cachedOutputs;
            for (int i = 0; i < list.Count; i++)
            {
                list[i] = list[i] with { IsDefault = string.Equals(list[i].Id, target.Id, StringComparison.OrdinalIgnoreCase) };
            }

            foreach (var item in VisibleDevices)
            {
                item.IsDefault = string.Equals(item.Id, target.Id, StringComparison.OrdinalIgnoreCase);
            }

            var active = list.FirstOrDefault(d => d.IsDefault);
            _suppressVolumeUpdate = true;
            IsActiveMuted = active?.IsMuted ?? false;
            ActiveVolumePercent = active is null ? 0 : (active.IsMuted ? 0 : (int)Math.Round(active.Volume * 100));
            _suppressVolumeUpdate = false;

            if (!IsInputTab)
            {
                UpdateSummary(active);
                ActiveDeviceChanged?.Invoke(this, active);
            }

            if (_settingsService.Current.ClosePanelOnSelect)
            {
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
        }
        else
        {
            _ = ReloadDevicesAsync();
        }
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            _reloadDebounceTimer.Stop();
            _reloadDebounceTimer.Start();
        });
    }

    private void OnActiveVolumeChanged(object? sender, (string DeviceId, float Volume, bool IsMuted) e)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            UpdateCachedVolume(_cachedOutputs, e.DeviceId, e.Volume, e.IsMuted);
            UpdateCachedVolume(_cachedInputs, e.DeviceId, e.Volume, e.IsMuted);

            var current = (IsInputTab ? _cachedInputs : _cachedOutputs).FirstOrDefault(d => d.IsDefault);
            if (current is not null && string.Equals(current.Id, e.DeviceId, StringComparison.OrdinalIgnoreCase))
            {
                _suppressVolumeUpdate = true;
                IsActiveMuted = e.IsMuted;
                ActiveVolumePercent = e.IsMuted ? 0 : (int)Math.Round(e.Volume * 100);
                _suppressVolumeUpdate = false;
            }

            var defaultOut = _cachedOutputs.FirstOrDefault(d => d.IsDefault);
            if (defaultOut is not null && string.Equals(defaultOut.Id, e.DeviceId, StringComparison.OrdinalIgnoreCase))
            {
                UpdateSummary(defaultOut);
            }
        });
    }

    private static void UpdateCachedVolume(List<AudioDevice> list, string deviceId, float volume, bool isMuted)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Id, deviceId, StringComparison.OrdinalIgnoreCase))
            {
                list[i] = list[i] with { Volume = volume, IsMuted = isMuted };
                break;
            }
        }
    }

    private void UpdateSummary(AudioDevice? device)
    {
        if (device is null)
        {
            ActiveDeviceSummary = "No active devices";
            return;
        }

        var percent = (int)Math.Round(device.Volume * 100);
        ActiveDeviceSummary = device.IsMuted
            ? $"{device.Name} · Muted"
            : $"{device.Name} · {percent}%";
    }

    public void Dispose()
    {
        _reloadDebounceTimer.Stop();
        _audioService.DevicesChanged -= OnDevicesChanged;
        _audioService.ActiveVolumeChanged -= OnActiveVolumeChanged;
    }
}
