using Microsoft.Extensions.Logging;
using SmartFarm.WebAPI.Logging;

namespace SmartFarm.UnitTests.Security;

public sealed class BoundedFileLoggerProviderTests
{
    [Fact]
    public void Logger_RotatesWithinConfiguredFileCountAndRedactsSensitiveValues()
    {
        var root = Path.Combine(Path.GetTempPath(), "smartfarm-bounded-log-test-" + Guid.NewGuid().ToString("N"));
        var logPath = Path.Combine(root, "backend.log");
        try
        {
            using (var provider = new BoundedFileLoggerProvider(logPath, maxBytes: 64 * 1024, retainedFiles: 2))
            {
                var logger = provider.CreateLogger("Test.Category");
                var payload = new string('x', 7000);
                for (var index = 0; index < 40; index++)
                {
                    logger.LogWarning("entry {Index} Password=do-not-store Token=eyJabcdefgh.abcdefgh.abcdefgh {Payload}",
                        index, payload);
                }
                logger.LogError(new InvalidOperationException("Password=exception-value"), "failed safely");
            }

            var files = Directory.GetFiles(root, "backend.log*");
            Assert.InRange(files.Length, 1, 3);
            Assert.All(files, path => Assert.True(new FileInfo(path).Length <= 64 * 1024));
            var content = string.Join(Environment.NewLine, files.Select(File.ReadAllText));
            Assert.DoesNotContain("do-not-store", content, StringComparison.Ordinal);
            Assert.DoesNotContain("eyJabcdefgh", content, StringComparison.Ordinal);
            Assert.DoesNotContain("exception-value", content, StringComparison.Ordinal);
            Assert.Contains("[REDACTED]", content, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Constructor_RequiresAbsolutePathAndBoundedLimits()
    {
        Assert.Throws<ArgumentException>(() => new BoundedFileLoggerProvider("relative.log"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedFileLoggerProvider(Path.GetFullPath("bounded.log"), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedFileLoggerProvider(Path.GetFullPath("bounded.log"), retainedFiles: 9));
    }
}
