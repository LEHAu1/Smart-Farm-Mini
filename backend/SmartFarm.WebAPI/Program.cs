using SmartFarm.Application;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Infrastructure;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.WebAPI.Extensions;
using SmartFarm.WebAPI.Hubs;
using SmartFarm.WebAPI.BackgroundServices;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using SmartFarm.WebAPI.Middlewares;
using SmartFarm.WebAPI.Security;
using SmartFarm.WebAPI.Logging;
using System.Threading.RateLimiting;

namespace SmartFarm.WebAPI
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Optional developer overrides stay out of the guarded Production runtime.
            if (builder.Environment.IsDevelopment())
            {
                builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
                builder.Configuration.AddEnvironmentVariables();
                builder.Configuration.AddCommandLine(args);
            }

            if (builder.Configuration.GetValue<bool>("BoundedFileLogging:Enabled"))
            {
                if (!builder.Environment.IsProduction())
                    throw new InvalidOperationException("Bounded public-demo logging can only be enabled in Production.");

                var logPath = builder.Configuration["BoundedFileLogging:Path"];
                var phase9Root = Path.GetFullPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SmartFarmMini", "Phase9", "data", "logs")) + Path.DirectorySeparatorChar;
                var fullLogPath = string.IsNullOrWhiteSpace(logPath) ? string.Empty : Path.GetFullPath(logPath);
                if (string.IsNullOrEmpty(fullLogPath) ||
                    !fullLogPath.StartsWith(phase9Root, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Bounded public-demo log path is outside the private Phase 9 log directory.");

                builder.Logging.ClearProviders();
                builder.Logging.AddProvider(new BoundedFileLoggerProvider(fullLogPath));
            }

            // The API is loopback-only behind the Release B proxy; repeat the
            // proxy's single-host resource caps at Kestrel as defense in depth.
            builder.WebHost.ConfigureKestrel(PublicKestrelLimits.Configure);

            // Hosting request-start events can include a SignalR access_token query parameter.
            // Keep that framework category filtered and emit safe metadata in our middleware.
            builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
            builder.Logging.AddFilter("Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware", LogLevel.Warning);

            // 1. Đăng ký Application & Infrastructure Services (Clean Architecture DI)
            builder.Services.AddApplicationServices();
            builder.Services.AddInfrastructureServices(builder.Configuration);

            // 2. Đăng ký JWT Authentication
            builder.Services.AddJwtAuthentication(builder.Configuration, builder.Environment);

            builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Events ??= new JwtBearerEvents();
                var previousHandler = options.Events.OnMessageReceived;
                options.Events.OnMessageReceived = async context =>
                {
                    if (previousHandler != null)
                    {
                        await previousHandler(context);
                    }
                    if (string.IsNullOrEmpty(context.Token) &&
                        context.Request.Path.StartsWithSegments("/hubs/sensors"))
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken))
                        {
                            context.Token = accessToken;
                        }
                    }
                };
            });

            // 3. Đăng ký Controllers
            builder.Services.AddControllers();
            builder.Services.Configure<PlantDoctorReleaseOptions>(builder.Configuration.GetSection(PlantDoctorReleaseOptions.SectionName));
            builder.Services.AddSignalR();
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PlantDoctorRateLimitPolicy.Name, PlantDoctorRateLimitPolicy.CreatePartition);
                options.AddPolicy(AuthEndpointRateLimitPolicy.Name, AuthEndpointRateLimitPolicy.CreatePartition);
                options.OnRejected = async (context, _) =>
                {
                    context.HttpContext.Response.ContentType = "application/problem+json";
                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        type = "about:blank",
                        title = "Request rate limit reached",
                        status = StatusCodes.Status429TooManyRequests,
                        detail = "Please wait before trying again."
                    }, cancellationToken: context.HttpContext.RequestAborted);
                };
            });
            builder.Services.Configure<ForwardedHeadersOptions>(TrustedForwardedHeadersPolicy.Configure);
            builder.Services.AddSingleton<MqttMessageHandler>();
            builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
            builder.Services.AddSingleton<PendingCommandDispatcher>();
            builder.Services.AddSingleton<TelemetryWorkerRuntimeState>();
            builder.Services.AddScoped<ITelemetryWorkerSchemaGuard, TelemetryWorkerSchemaGuard>();
            builder.Services.AddSingleton<ISensorHubNotifier, SensorHubNotifier>();
            // These workers only run when their individual flag is true. Development
            // additionally requires RuntimeWorkers:EnableInDevelopment=true. The
            // activation policy parses boolean flags fail-closed (invalid means off).
            TelemetryWorkerActivationPolicy.Configure(
                builder.Services,
                builder.Configuration,
                builder.Environment);

            builder.Services.AddHostedService<MqttHostedService>();
            builder.Services.AddHostedService<DeviceHeartbeatService>();
            builder.Services.AddHostedService<TelemetryAlertHostedService>();
            builder.Services.AddHostedService<HourlySensorAggregationHostedService>();
            builder.Services.AddHostedService<AutomaticIrrigationEvaluationHostedService>();
            // Opt-in demo cleanup. The hosted service is disabled by default and
            // independently enforces Production + exact LocalDB database guards.
            builder.Services.Configure<DemoRetentionOptions>(
                builder.Configuration.GetSection(DemoRetentionOptions.SectionName));
            builder.Services.AddHostedService<DemoRetentionHostedService>();

            // 4. Đăng ký Swagger UI / OpenAPI Documentation (hỗ trợ JWT Bearer)
            builder.Services.AddSwaggerDocumentation();

            // 5. Đăng ký CORS cho Frontend React (Development & SignalR Credentials)
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("DevelopmentCors", policy =>
                {
                    var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
                    var allowedOrigins = CorsOriginPolicy.GetAllowedOrigins(
                        builder.Environment.EnvironmentName,
                        configuredOrigins);
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyMethod()
                          .AllowAnyHeader()
                          .AllowCredentials();
                });
            });

            var app = builder.Build();

            // 6. Cấu hình HTTP Request Pipeline
            // Process forwarding metadata only when the immediate peer is our loopback proxy.
            // This must run before HTTPS redirection, request limiting and application logging.
            app.UseForwardedHeaders();
            app.UseMiddleware<SanitizedRequestLoggingMiddleware>();
            app.UseGlobalExceptionHandler();
            app.UseMiddleware<ProductionApiSecurityMiddleware>();

            app.UseSwaggerDocumentation(app.Environment);

            // CORS PHẢI nằm TRƯỚC HttpsRedirection và Routing/Auth để tránh lỗi Redirect trên Preflight OPTIONS request
            app.UseCors("DevelopmentCors");

            if (!app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }

            // Authentication PHẢI nằm TRƯỚC Authorization
            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHub<SensorHub>("/hubs/sensors");

            app.Run();
        }
    }
}
