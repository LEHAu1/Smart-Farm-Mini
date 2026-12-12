namespace SmartFarm.WebAPI.Security
{
    /// <summary>
    /// Builds the credentialed CORS allow-list. Loopback Vite origins are for
    /// local development only; other environments must configure exact origins.
    /// </summary>
    public static class CorsOriginPolicy
    {
        private static readonly string[] DevelopmentOrigins =
        [
            "http://127.0.0.1:5173",
            "http://localhost:5173"
        ];

        public static string[] GetAllowedOrigins(string environmentName, IEnumerable<string?> configuredOrigins)
        {
            var candidates = string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase)
                ? DevelopmentOrigins.Concat(configuredOrigins)
                : configuredOrigins;

            return candidates
                .Where(IsValidOrigin)
                .Select(origin => origin!.TrimEnd('/'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static bool IsValidOrigin(string? origin) =>
            !string.IsNullOrWhiteSpace(origin) &&
            Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            uri.AbsolutePath == "/" &&
            string.IsNullOrEmpty(uri.Query) &&
            string.IsNullOrEmpty(uri.Fragment);
    }
}
