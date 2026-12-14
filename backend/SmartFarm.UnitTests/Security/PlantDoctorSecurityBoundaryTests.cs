using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.WebAPI.Extensions;
using SmartFarm.WebAPI.Middlewares;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Security;

public sealed class PlantDoctorSecurityBoundaryTests
{
    [Fact]
    public async Task InferenceLimiter_IsPerOwnerAndRejectsExcessWithoutQueueing()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetTokenBucketLimiter(
                PlantDoctorRateLimitPolicy.GetPartitionKey(context),
                _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = PlantDoctorRateLimitPolicy.RequestsPerWindow,
                    TokensPerPeriod = PlantDoctorRateLimitPolicy.RequestsPerWindow,
                    ReplenishmentPeriod = PlantDoctorRateLimitPolicy.ReplenishmentPeriod,
                    AutoReplenishment = false,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                }));

        var ownerA = AuthenticatedContext(Guid.NewGuid());
        var ownerB = AuthenticatedContext(Guid.NewGuid());
        for (var i = 0; i < PlantDoctorRateLimitPolicy.RequestsPerWindow; i++)
            Assert.True((await limiter.AcquireAsync(ownerA, 1)).IsAcquired);

        Assert.False((await limiter.AcquireAsync(ownerA, 1)).IsAcquired);
        Assert.True((await limiter.AcquireAsync(ownerB, 1)).IsAcquired);
    }

    [Fact]
    public async Task SanitizedRequestLogger_DoesNotWriteQuerySecretsOrHeaders()
    {
        var sink = new List<string>();
        var middleware = new SanitizedRequestLoggingMiddleware(
            context =>
            {
                context.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            }, new CapturingLogger<SanitizedRequestLoggingMiddleware>(sink));
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/hubs/sensors";
        context.Request.QueryString = QueryString.FromUriComponent("?access_token=SENSITIVE_DUMMY_TOKEN&password=SENSITIVE_DUMMY_PASSWORD");
        context.Request.Headers.Authorization = "Bearer SENSITIVE_DUMMY_HEADER";

        await middleware.InvokeAsync(context);

        var output = string.Join("\n", sink);
        Assert.Contains("/hubs/sensors", output);
        Assert.Contains("200", output);
        Assert.DoesNotContain("SENSITIVE_DUMMY", output);
        Assert.DoesNotContain("access_token", output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Authorization", output, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public void JwtMetadataHttpsRequirement_IsDisabledOnlyInDevelopment(string environmentName, bool expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JwtSettings:SecretKey"] = "local-unit-test-signing-key-longer-than-32",
            ["JwtSettings:Issuer"] = "unit-test",
            ["JwtSettings:Audience"] = "unit-test"
        }).Build();
        var environment = new Mock<Microsoft.Extensions.Hosting.IHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(environmentName);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJwtAuthentication(configuration, environment.Object);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal(expected, options.RequireHttpsMetadata);
    }

    private static DefaultHttpContext AuthenticatedContext(Guid ownerId)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, ownerId.ToString("D"))], "test"));
        return context;
    }

    private sealed class CapturingLogger<T>(ICollection<string> sink) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => sink.Add(formatter(state, exception));
    }
}
