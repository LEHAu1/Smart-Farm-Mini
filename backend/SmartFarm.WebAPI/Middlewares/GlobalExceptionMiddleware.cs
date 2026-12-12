using System.Net;
using System.Security;
using System.Text.Json;
using SmartFarm.Application.Common.Exceptions;
using SmartFarm.Domain.Exceptions;

namespace SmartFarm.WebAPI.Middlewares
{
    /// <summary>
    /// Middleware xử lý ngoại lệ tập trung toàn ứng dụng
    /// </summary>
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;
        private readonly IWebHostEnvironment _environment;

        public GlobalExceptionMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionMiddleware> logger,
            IWebHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _environment = environment;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                var method = SanitizeForLog(context.Request.Method);
                var path = SanitizeForLog(context.Request.Path.Value);
                // Keep a correlation handle and safe category for operations, without logging
                // exception text, request data, headers, query strings or stack traces.
                _logger.LogError("Unhandled request failure: {Method} {Path}; exception type {ExceptionType}; trace {TraceId}",
                    method, path, ex.GetType().Name, context.TraceIdentifier);
                await HandleExceptionAsync(context, ex);
            }
        }

        private static string SanitizeForLog(string? input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            return input.Replace("\r", string.Empty).Replace("\n", string.Empty);
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            context.Response.ContentType = "application/json";

            var statusCode = exception switch
            {
                DeviceCommandCreationDisabledException => HttpStatusCode.Conflict,
                IrrigationRuleConflictException => HttpStatusCode.Conflict,
                DomainException => HttpStatusCode.BadRequest,
                ArgumentException => HttpStatusCode.BadRequest,
                InvalidOperationException => HttpStatusCode.BadRequest,
                KeyNotFoundException => HttpStatusCode.NotFound,
                UnauthorizedAccessException => HttpStatusCode.Unauthorized,
                SecurityException => HttpStatusCode.Unauthorized,
                _ => HttpStatusCode.InternalServerError
            };

            context.Response.StatusCode = (int)statusCode;

            var response = new
            {
                status = (int)statusCode,
                code = exception switch
                {
                    DeviceCommandCreationDisabledException => "DEVICE_COMMANDS_DISABLED",
                    IrrigationRuleConflictException => "IRRIGATION_RULE_CONFLICT",
                    _ => null
                },
                error = SafeErrorMessage(exception, statusCode),
                details = (string?)null,
                timestampUtc = DateTimeOffset.UtcNow,
                traceId = context.TraceIdentifier
            };

            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            await context.Response.WriteAsync(JsonSerializer.Serialize(response, options));
        }

        private static string SafeErrorMessage(Exception exception, HttpStatusCode statusCode) => exception switch
        {
            DeviceCommandCreationDisabledException => "Device command creation is disabled.",
            IrrigationRuleConflictException => "The irrigation rule conflicts with an existing rule.",
            DomainException => "The request violates an application rule.",
            ArgumentException => "The request contains an invalid value.",
            InvalidOperationException => "The requested operation cannot be completed.",
            KeyNotFoundException => "The requested resource was not found.",
            UnauthorizedAccessException or SecurityException => "The request is not authorized.",
            _ when statusCode == HttpStatusCode.InternalServerError => "Đã có lỗi hệ thống xảy ra.",
            _ => "The request could not be completed."
        };
    }
}
