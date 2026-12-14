using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using SoundDock.Core.Models;

namespace SoundDock.Core.Services;

public sealed class SettingsService
{
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "SoundDock";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _configPath;

    public AppSettings Current { get; private set; }

    public SettingsService()
    {
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SoundDock");
        Directory.CreateDirectory(baseDir);
        _configPath = Path.Combine(baseDir, "settings.json");
        Current = Load();
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var content = File.ReadAllText(_configPath);
                var parsed = JsonSerializer.Deserialize<AppSettings>(content, SerializerOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Current = settings;
        try
        {
            var json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(_configPath, json);
        }
        catch
        {
        }
        UpdateStartupRegistry(settings.LaunchAtStartup);
    }

    private static void UpdateStartupRegistry(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: true);
            if (key is null)
            {
                return;
            }

            if (enable)
            {
                var processPath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(processPath))
                {
                    key.SetValue(RunValueName, $"\"{processPath}\"");
                }
            }
            else
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
        }
    }
}
