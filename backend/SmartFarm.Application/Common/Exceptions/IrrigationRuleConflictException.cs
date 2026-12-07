namespace SmartFarm.Application.Common.Exceptions;

public sealed class IrrigationRuleConflictException()
    : Exception("Thiết bị đã có một quy tắc tưới đang bật. Vui lòng tải lại trạng thái quy tắc.");
