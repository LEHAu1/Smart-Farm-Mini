namespace SmartFarm.Domain.Enums;

public enum CameraConnectionStatus : byte
{
    Unknown = 0,
    Online = 1,
    Offline = 2,
    Disabled = 3,
    Unconfigured = 4
}
