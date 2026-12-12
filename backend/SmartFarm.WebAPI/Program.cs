using SmartFarm.Application;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Infrastructure;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.WebAPI.Extensions;
using SmartFarm.WebAPI.Hubs;
using SmartFarm.WebAPI.BackgroundServices;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using SmartFarm.WebAPI.Middlewares;
using SmartFarm.WebAPI.Security;
using System.Threading.RateLimiting;

namespace SmartFarm.WebAPI
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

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
            builder.Services.AddSignalR();
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PlantDoctorRateLimitPolicy.Name, PlantDoctorRateLimitPolicy.CreatePartition);
                options.OnRejected = async (context, _) =>
                {
                    context.HttpContext.Response.ContentType = "application/problem+json";
                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        type = "about:blank",
                        title = "Plant Doctor request limit reached",
                        status = StatusCodes.Status429TooManyRequests,
                        detail = "Please wait before requesting another scan or chat response."
                    }, cancellationToken: context.HttpContext.RequestAborted);
                };
            });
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
            app.UseMiddleware<SanitizedRequestLoggingMiddleware>();
            app.UseGlobalExceptionHandler();

            app.UseSwaggerDocumentation(app.Environment);

            app.UseHttpsRedirection();

            app.UseCors("DevelopmentCors");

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
