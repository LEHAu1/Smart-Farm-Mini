namespace SmartFarm.Application.Common.Exceptions;

public sealed class DeviceCommandCreationDisabledException()
    : Exception("Tạo lệnh điều khiển đang bị tắt trong môi trường telemetry-only.");
