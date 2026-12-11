namespace SmartFarm.Application.Common.Exceptions;

public sealed class IrrigationRuleConflictException(string? message = null)
    : Exception(message ?? "Thiết bị đã có một quy tắc tưới đang bật. Vui lòng tải lại trạng thái quy tắc.");
