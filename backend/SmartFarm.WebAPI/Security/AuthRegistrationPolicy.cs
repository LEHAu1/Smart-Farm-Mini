using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace SmartFarm.WebAPI.Security;

public static class AuthRegistrationPolicy
{
    public const string ConfigurationKey = "Authentication:RegistrationEnabled";

    /// <summary>
    /// Registration is opt-in outside Development. A missing key preserves the
    /// existing local Development workflow but fails closed in other environments.
    /// </summary>
    public static bool IsEnabled(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration[ConfigurationKey];
        if (bool.TryParse(configured, out var enabled))
            return enabled;

        return environment.IsDevelopment();
    }
}
