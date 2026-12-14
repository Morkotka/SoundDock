using System.Drawing;
using System.Windows.Controls;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Extensions.DependencyInjection;
using SoundDock.App.Infrastructure;
using SoundDock.App.ViewModels;
using SoundDock.App.Views;
using SoundDock.Audio.Services;
using SoundDock.Core.Models;
using SoundDock.Core.Services;
using Application = System.Windows.Application;

namespace SoundDock.App.Services;

public sealed class TrayController : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly IAudioDeviceService _audioService;
    private readonly ThemeService _themeService;
    private readonly WpfThemeManager _themeManager;
    private readonly MainPanel _mainPanel;
    private readonly MainPanelViewModel _panelViewModel;
    private readonly TaskbarIcon _trayIcon;
    private Icon? _currentIcon;
    private AudioDeviceType _lastDeviceType = AudioDeviceType.Speakers;
    private bool? _lastLightTaskbar;
    private bool _isSettingsOpen;

    public TrayController(
        IServiceProvider services,
        IAudioDeviceService audioService,
        ThemeService themeService,
        WpfThemeManager themeManager,
        MainPanel mainPanel,
        MainPanelViewModel panelViewModel)
    {
        _services = services;
        _audioService = audioService;
        _themeService = themeService;
        _themeManager = themeManager;
        _mainPanel = mainPanel;
        _panelViewModel = panelViewModel;

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "SoundDock",
            LeftClickCommand = new RelayCommand(_ => TogglePanel()),
            ContextMenu = BuildContextMenu()
        };

        _trayIcon.TrayMiddleMouseUp += (_, _) => _panelViewModel.ToggleDefaultOutputMute();
        _panelViewModel.ActiveDeviceChanged += OnActiveDeviceChanged;
        _themeService.PaletteChanged += OnPaletteChanged;

        _themeManager.AttachWindowHook(_mainPanel);

        var initialDevice = _audioService.GetDefaultOutputDevice();
        UpdateTrayIcon(initialDevice?.DeviceType ?? AudioDeviceType.Speakers);
    }

    public void ShowPanel()
    {
        if (!_mainPanel.IsVisible)
        {
            _mainPanel.ShowNearTray();
        }
        else
        {
            _mainPanel.Activate();
        }
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var settingsItem = new MenuItem { Header = "Settings" };
        settingsItem.Click += (_, _) => OpenSettings();

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => Application.Current?.Shutdown();

        menu.Items.Add(settingsItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);
        return menu;
    }

    private void TogglePanel()
    {
        _mainPanel.ToggleNearTray();
    }

    private void OpenSettings()
    {
        if (_isSettingsOpen)
        {
            return;
        }

        _isSettingsOpen = true;
        try
        {
            var window = _services.GetRequiredService<SettingsWindow>();
            window.ShowDialog();
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    private void OnPaletteChanged(object? sender, ThemePalette palette)
    {
        UpdateTrayIcon(_lastDeviceType);
    }

    private void OnActiveDeviceChanged(object? sender, AudioDevice? device)
    {
        UpdateTrayIcon(device?.DeviceType ?? AudioDeviceType.Speakers);
        var tip = $"SoundDock · {_panelViewModel.ActiveDeviceSummary}";
        _trayIcon.ToolTipText = tip.Length > 120 ? tip[..120] : tip;
    }

    private void UpdateTrayIcon(AudioDeviceType deviceType)
    {
        var isLight = _themeService.CurrentPalette.IsSystemLightTheme;
        if (_currentIcon is not null && _lastLightTaskbar == isLight && _lastDeviceType == deviceType)
        {
            return;
        }

        _lastDeviceType = deviceType;
        _lastLightTaskbar = isLight;
        var nextIcon = TrayIconGenerator.CreateIcon(deviceType, isLight);
        _trayIcon.Icon = nextIcon;
        _currentIcon?.Dispose();
        _currentIcon = nextIcon;
    }

    public void Dispose()
    {
        _panelViewModel.ActiveDeviceChanged -= OnActiveDeviceChanged;
        _themeService.PaletteChanged -= OnPaletteChanged;
        _trayIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
