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
    private readonly DispatcherTimer _volumePollTimer;

    private List<AudioDevice> _cachedOutputs = [];
    private List<AudioDevice> _cachedInputs = [];
    private bool _isInputTab;
    private bool _suppressVolumeUpdate;
    private int _activeVolumePercent;
    private bool _isActiveMuted;
    private int _hiddenCount;
    private string _activeDeviceSummary = "No active devices";
    private int _volumeApplyVersion;
    private bool _isReloading;
    private bool _reloadPending;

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
            Interval = TimeSpan.FromMilliseconds(160)
        };
        _reloadDebounceTimer.Tick += async (_, _) =>
        {
            _reloadDebounceTimer.Stop();
            await ReloadDevicesAsync();
        };

        _volumePollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _volumePollTimer.Tick += async (_, _) => await RefreshActiveVolumeAsync();

        SelectDeviceCommand = new RelayCommand(p =>
        {
            if (p is AudioDeviceViewModel device)
            {
                _ = SelectDeviceAsync(device);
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
        _ = ReloadDevicesAsync();
    }

    public void SetPanelOpen(bool isOpen)
    {
        if (isOpen)
        {
            _volumePollTimer.Start();
            _ = ReloadDevicesAsync();
        }
        else
        {
            _volumePollTimer.Stop();
        }
    }

    public void ToggleDefaultOutputMute()
    {
        var defaultOut = _cachedOutputs.FirstOrDefault(d => d.IsDefault);
        if (defaultOut is not null)
        {
            _ = Task.Run(() =>
            {
                _audioService.ToggleDeviceMute(defaultOut.Id);
                Application.Current?.Dispatcher.InvokeAsync(() => _ = RefreshActiveVolumeAsync());
            });
        }
    }

    private void ToggleActiveMute()
    {
        var active = (IsInputTab ? _cachedInputs : _cachedOutputs).FirstOrDefault(d => d.IsDefault);
        if (active is not null)
        {
            var nextMuted = !IsActiveMuted;
            IsActiveMuted = nextMuted;
            _ = Task.Run(() => _audioService.ToggleDeviceMute(active.Id));
        }
    }

    private async Task RefreshActiveVolumeAsync()
    {
        try
        {
            var isInput = IsInputTab;
            var active = await Task.Run(() =>
                isInput ? _audioService.GetDefaultInputDevice() : _audioService.GetDefaultOutputDevice());
            if (active is null)
            {
                return;
            }

            var list = isInput ? _cachedInputs : _cachedOutputs;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, active.Id, StringComparison.OrdinalIgnoreCase))
                {
                    list[i] = list[i] with { Volume = active.Volume, IsMuted = active.IsMuted };
                    break;
                }
            }

            _suppressVolumeUpdate = true;
            IsActiveMuted = active.IsMuted;
            ActiveVolumePercent = active.IsMuted ? 0 : (int)Math.Round(active.Volume * 100);
            _suppressVolumeUpdate = false;

            if (!isInput)
            {
                UpdateSummary(active);
            }
        }
        catch
        {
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
        if (_isReloading)
        {
            _reloadPending = true;
            return;
        }

        _isReloading = true;
        try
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
        catch
        {
        }
        finally
        {
            _isReloading = false;
            if (_reloadPending)
            {
                _reloadPending = false;
                _ = ReloadDevicesAsync();
            }
        }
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

    private async Task SelectDeviceAsync(AudioDeviceViewModel target)
    {
        try
        {
            var targetId = target.Id;
            var isInput = IsInputTab;
            var list = isInput ? _cachedInputs : _cachedOutputs;

            for (int i = 0; i < list.Count; i++)
            {
                list[i] = list[i] with { IsDefault = string.Equals(list[i].Id, targetId, StringComparison.OrdinalIgnoreCase) };
            }

            foreach (var item in VisibleDevices)
            {
                item.IsDefault = string.Equals(item.Id, targetId, StringComparison.OrdinalIgnoreCase);
            }

            var active = list.FirstOrDefault(d => d.IsDefault);
            _suppressVolumeUpdate = true;
            IsActiveMuted = active?.IsMuted ?? false;
            ActiveVolumePercent = active is null ? 0 : (active.IsMuted ? 0 : (int)Math.Round(active.Volume * 100));
            _suppressVolumeUpdate = false;

            if (!isInput)
            {
                UpdateSummary(active);
                ActiveDeviceChanged?.Invoke(this, active);
            }

            if (_settingsService.Current.ClosePanelOnSelect)
            {
                RequestClose?.Invoke(this, EventArgs.Empty);
            }

            var ok = await Task.Run(() => _audioService.SetDefaultDevice(targetId));
            if (!ok)
            {
                await ReloadDevicesAsync();
            }
        }
        catch
        {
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
        _volumePollTimer.Stop();
        _reloadDebounceTimer.Stop();
        _audioService.DevicesChanged -= OnDevicesChanged;
    }
}
