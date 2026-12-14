using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SoundDock.Core.Models;
using SoundDock.Core.Services;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;

namespace SoundDock.App.Services;

public sealed class WpfThemeManager : IDisposable
{
    private const int WmSettingChange = 0x001A;
    private const int WmDwmColorizationColorChanged = 0x0320;

    private readonly ThemeService _themeService;
    private HwndSource? _hwndSource;

    public WpfThemeManager(ThemeService themeService)
    {
        _themeService = themeService;
        _themeService.PaletteChanged += OnPaletteChanged;
        ApplyPalette(_themeService.CurrentPalette);
    }

    public void AttachWindowHook(Window window)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WindowProc);
    }

    private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg is WmDwmColorizationColorChanged or WmSettingChange)
        {
            _themeService.Refresh();
        }

        return IntPtr.Zero;
    }

    private void OnPaletteChanged(object? sender, ThemePalette palette)
    {
        Application.Current?.Dispatcher.InvokeAsync(() => ApplyPalette(palette));
    }

    private static void ApplyPalette(ThemePalette palette)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        var accent = Color.FromRgb(palette.AccentR, palette.AccentG, palette.AccentB);
        var activeBg = Color.FromArgb(51, palette.AccentR, palette.AccentG, palette.AccentB);
        var hoverBg = Color.FromArgb(26, palette.AccentR, palette.AccentG, palette.AccentB);

        var panelBg = palette.IsLightTheme
            ? Color.FromRgb(0xF3, 0xF3, 0xF3)
            : Color.FromRgb(0x20, 0x20, 0x20);

        var panelBorder = palette.IsLightTheme
            ? Color.FromArgb(30, 0, 0, 0)
            : Color.FromArgb(45, 255, 255, 255);

        var textPrimary = palette.IsLightTheme
            ? Color.FromRgb(0x1A, 0x1A, 0x1A)
            : Color.FromRgb(0xFF, 0xFF, 0xFF);

        var textSecondary = palette.IsLightTheme
            ? Color.FromRgb(0x5C, 0x5C, 0x5C)
            : Color.FromRgb(0xB3, 0xB3, 0xB3);

        var tileIdle = palette.IsLightTheme
            ? Color.FromArgb(12, 0, 0, 0)
            : Color.FromArgb(15, 255, 255, 255);

        ReplaceBrush(resources, "PanelBackgroundBrush", panelBg);
        ReplaceBrush(resources, "PanelBorderBrush", panelBorder);
        ReplaceBrush(resources, "TextPrimaryBrush", textPrimary);
        ReplaceBrush(resources, "TextSecondaryBrush", textSecondary);
        ReplaceBrush(resources, "AccentBrush", accent);
        ReplaceBrush(resources, "TileActiveBackgroundBrush", activeBg);
        ReplaceBrush(resources, "TileActiveBorderBrush", accent);
        ReplaceBrush(resources, "TileHoverBackgroundBrush", hoverBg);
        ReplaceBrush(resources, "TileIdleBackgroundBrush", tileIdle);
    }

    private static void ReplaceBrush(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    public void Dispose()
    {
        _themeService.PaletteChanged -= OnPaletteChanged;
        _hwndSource?.RemoveHook(WindowProc);
        _hwndSource = null;
    }
}
