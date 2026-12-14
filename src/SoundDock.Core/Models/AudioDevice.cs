namespace SoundDock.Core.Models;

public sealed record AudioDevice
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required AudioDeviceType DeviceType { get; init; }
    public bool IsInput { get; init; }
    public bool IsDefault { get; init; }
    public float Volume { get; init; }
    public bool IsMuted { get; init; }
}
