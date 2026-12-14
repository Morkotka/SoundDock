namespace SoundDock.Core.Models;

public sealed record ThemePalette
{
    public required bool IsLightTheme { get; init; }

    public required bool IsSystemLightTheme { get; init; }

    public required byte AccentR { get; init; }

    public required byte AccentG { get; init; }

    public required byte AccentB { get; init; }
}
