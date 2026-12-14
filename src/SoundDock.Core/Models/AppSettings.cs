namespace SoundDock.Core.Models;

public sealed class AppSettings
{
    public bool ClosePanelOnSelect { get; set; }
    public bool LaunchAtStartup { get; set; }
    public List<string> HiddenDeviceIds { get; set; } = [];
}
