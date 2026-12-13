using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using SmartFarm.Application.Common.Exceptions;
using SmartFarm.WebAPI.Middlewares;

namespace SmartFarm.UnitTests.Middlewares;

public class GlobalExceptionMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_WhenUnexpectedExceptionOccurs_ReturnsInternalServerError()
    {
        var logger = Mock.Of<ILogger<GlobalExceptionMiddleware>>();
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(Environments.Production);
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new Exception("Internal state detail"),
            logger,
            environment.Object);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("Đã có lỗi hệ thống xảy ra.", response.RootElement.GetProperty("error").GetString());
        Assert.DoesNotContain("Internal state detail", response.RootElement.GetRawText());
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationOccurs_ReturnsSafeBadRequestWithTraceId()
    {
        var logLines = new List<string>();
        var logger = new CapturingLogger(logLines);
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(Environments.Production);
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Thiết bị với mã 'DEVICE-01' đã tồn tại trong hệ thống."),
            logger,
            environment.Object);
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "safe-trace-123";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("The requested operation cannot be completed.", response.RootElement.GetProperty("error").GetString());
        Assert.Equal("safe-trace-123", response.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("DEVICE-01", response.RootElement.GetRawText());
        Assert.Contains(logLines, line => line.Contains("safe-trace-123", StringComparison.Ordinal));
        Assert.DoesNotContain("DEVICE-01", string.Join("\n", logLines));
    }

    [Fact]
    public async Task InvokeAsync_WhenDeviceCommandsAreDisabled_ReturnsStructuredConflict()
    {
        var logger = Mock.Of<ILogger<GlobalExceptionMiddleware>>();
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(Environments.Production);
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new DeviceCommandCreationDisabledException(), logger, environment.Object);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("DEVICE_COMMANDS_DISABLED", response.RootElement.GetProperty("code").GetString());
        Assert.Equal(StatusCodes.Status409Conflict, response.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task InvokeAsync_WhenAutomaticRuleEnableLosesUniqueIndexRace_ReturnsStructuredConflict()
    {
        var logger = Mock.Of<ILogger<GlobalExceptionMiddleware>>();
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(Environments.Production);
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new IrrigationRuleConflictException(), logger, environment.Object);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("IRRIGATION_RULE_CONFLICT", response.RootElement.GetProperty("code").GetString());
    }

    private sealed class CapturingLogger(ICollection<string> sink) : ILogger<GlobalExceptionMiddleware>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => sink.Add(formatter(state, exception));
    }
}
