using System.Windows.Input;
using SoundDock.App.Infrastructure;
using SoundDock.Core.Models;
using SoundDock.Core.Services;

namespace SoundDock.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private bool _closePanelOnSelect;
    private bool _launchAtStartup;

    public bool ClosePanelOnSelect
    {
        get => _closePanelOnSelect;
        set => SetProperty(ref _closePanelOnSelect, value);
    }

    public bool LaunchAtStartup
    {
        get => _launchAtStartup;
        set => SetProperty(ref _launchAtStartup, value);
    }

    public ICommand SaveCommand { get; }

    public event EventHandler? RequestClose;

    public SettingsViewModel(SettingsService settingsService)
    {
        _settingsService = settingsService;
        var current = settingsService.Current;

        _closePanelOnSelect = current.ClosePanelOnSelect;
        _launchAtStartup = current.LaunchAtStartup;

        SaveCommand = new RelayCommand(_ => Save());
    }

    private void Save()
    {
        var current = _settingsService.Current;
        _settingsService.Save(new AppSettings
        {
            ClosePanelOnSelect = ClosePanelOnSelect,
            LaunchAtStartup = LaunchAtStartup,
            HiddenDeviceIds = current.HiddenDeviceIds
        });

        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
