using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SoundDock.App.Services;
using SoundDock.App.ViewModels;
using SoundDock.App.Views;
using SoundDock.Audio.Services;
using SoundDock.Core.Services;

namespace SoundDock.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\SoundDock_SingleInstance_Mutex";
    private const string ShowEventName = @"Local\SoundDock_ShowPanel_Event";

    private ServiceProvider? _serviceProvider;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _registeredWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                existingEvent.Set();
            }
            catch
            {
            }

            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        var services = new ServiceCollection();

        services.AddSingleton<SettingsService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IAudioDeviceService, AudioDeviceService>();

        services.AddSingleton<WpfThemeManager>();
        services.AddSingleton<MainPanelViewModel>();
        services.AddSingleton<MainPanel>();
        services.AddSingleton<TrayController>();

        services.AddTransient<SettingsViewModel>();
        services.AddTransient<SettingsWindow>();

        _serviceProvider = services.BuildServiceProvider();
        var tray = _serviceProvider.GetRequiredService<TrayController>();

        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => Dispatcher.InvokeAsync(() => tray.ShowPanel()),
            null,
            -1,
            false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _registeredWait?.Unregister(null);
        _showEvent?.Dispose();
        _serviceProvider?.Dispose();
        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch
            {
            }
            _instanceMutex.Dispose();
        }
        base.OnExit(e);
    }
}
