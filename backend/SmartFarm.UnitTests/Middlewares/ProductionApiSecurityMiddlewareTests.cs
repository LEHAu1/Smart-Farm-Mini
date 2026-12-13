using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.FileProviders;
using Moq;
using SmartFarm.WebAPI.Middlewares;

namespace SmartFarm.UnitTests.Middlewares;

public sealed class ProductionApiSecurityMiddlewareTests
{
    [Fact]
    public async Task Production_AddsRestrictiveHeadersAndBoundsRequestBody()
    {
        var environment = CreateEnvironment("Production");
        var context = new DefaultHttpContext();
        var bodyLimit = new TestMaxRequestBodySizeFeature();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(bodyLimit);

        var middleware = new ProductionApiSecurityMiddleware(_ => Task.CompletedTask, environment.Object);
        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        Assert.Equal(ProductionApiSecurityMiddleware.MaxRequestBodyBytes, bodyLimit.MaxRequestBodySize);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
        Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"]);
        Assert.Contains("default-src 'none'", context.Response.Headers["Content-Security-Policy"].ToString());
        Assert.Equal("camera=(), microphone=(), geolocation=()", context.Response.Headers["Permissions-Policy"]);
    }

    [Fact]
    public async Task Development_KeepsHeadersButDoesNotBreakDevelopmentSwaggerWithCsp()
    {
        var environment = CreateEnvironment("Development");
        var context = new DefaultHttpContext();
        context.Request.Path = "/swagger/index.html";

        var middleware = new ProductionApiSecurityMiddleware(_ => Task.CompletedTask, environment.Object);
        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.False(context.Response.Headers.ContainsKey("Content-Security-Policy"));
    }

    private static Mock<IWebHostEnvironment> CreateEnvironment(string environmentName)
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(environmentName);
        environment.SetupGet(value => value.ApplicationName).Returns("SmartFarm.UnitTests");
        environment.SetupGet(value => value.ContentRootPath).Returns(Path.GetTempPath());
        environment.SetupGet(value => value.ContentRootFileProvider).Returns(new NullFileProvider());
        environment.SetupGet(value => value.WebRootPath).Returns(Path.GetTempPath());
        environment.SetupGet(value => value.WebRootFileProvider).Returns(new NullFileProvider());
        return environment;
    }

    private sealed class TestMaxRequestBodySizeFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly => false;
        public long? MaxRequestBodySize { get; set; }
    }
}
