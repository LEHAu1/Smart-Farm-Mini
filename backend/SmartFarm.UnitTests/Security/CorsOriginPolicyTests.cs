using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Security;

public sealed class CorsOriginPolicyTests
{
    [Fact]
    public void Development_IncludesLoopbackDefaultsAndConfiguredOrigins()
    {
        var origins = CorsOriginPolicy.GetAllowedOrigins("Development", ["https://demo.example.test"]);

        Assert.Equal(
            ["http://127.0.0.1:5173", "http://localhost:5173", "https://demo.example.test"],
            origins);
    }

    [Fact]
    public void Production_UsesOnlyExplicitConfiguredOrigins()
    {
        var origins = CorsOriginPolicy.GetAllowedOrigins("Production", ["https://demo.example.test"]);

        Assert.Equal(["https://demo.example.test"], origins);
        Assert.DoesNotContain("http://localhost:5173", origins);
        Assert.DoesNotContain("http://127.0.0.1:5173", origins);
    }

    [Fact]
    public void Testing_UsesOnlyExplicitConfiguredOrigins()
    {
        var origins = CorsOriginPolicy.GetAllowedOrigins("Testing", ["http://127.0.0.1:5288"]);

        Assert.Equal(["http://127.0.0.1:5288"], origins);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://demo.example.test/path")]
    [InlineData("https://user:pass@demo.example.test")]
    [InlineData("https://demo.example.test?x=1")]
    [InlineData("javascript:alert(1)")]
    public void RejectsNonOriginValues(string invalidOrigin)
    {
        var origins = CorsOriginPolicy.GetAllowedOrigins("Production", [invalidOrigin]);

        Assert.Empty(origins);
    }
}
