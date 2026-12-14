using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace SmartFarm.WebAPI.Logging;

/// <summary>
/// Small bounded rolling logger for the single-host public demo. It records
/// warning/error metadata, redacts common secret forms, and omits exception
/// messages because provider exceptions can contain connection details.
/// </summary>
public sealed class BoundedFileLoggerProvider : ILoggerProvider
{
    private static readonly Regex JwtPattern = new(
        @"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    private static readonly Regex SecretAssignmentPattern = new(
        @"(?i)\b(password|passwd|secret(key)?|access[_-]?token|refresh[_-]?token|authorization|connection[_ ]?string)\s*[:=]\s*([^\s,;]+)",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    private static readonly Regex BearerPattern = new(
        @"(?i)\bBearer\s+[^\s,;]+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));

    private readonly object _gate = new();
    private readonly string _path;
    private readonly long _maxBytes;
    private readonly int _retainedFiles;
    private bool _disposed;

    public BoundedFileLoggerProvider(string path, long maxBytes = 5 * 1024 * 1024, int retainedFiles = 4)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new ArgumentException("A fully qualified private log path is required.", nameof(path));
        if (maxBytes is < 64 * 1024 or > 20 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        if (retainedFiles is < 1 or > 8)
            throw new ArgumentOutOfRangeException(nameof(retainedFiles));

        _path = Path.GetFullPath(path);
        _maxBytes = maxBytes;
        _retainedFiles = retainedFiles;
    }

    public ILogger CreateLogger(string categoryName) => new BoundedFileLogger(this, categoryName);

    public void Dispose()
    {
        lock (_gate) _disposed = true;
    }

    private bool IsEnabled(LogLevel level) => level >= LogLevel.Warning && level != LogLevel.None;

    private void Write(string category, LogLevel level, EventId eventId, string message, Exception? exception)
    {
        if (!IsEnabled(level)) return;
        lock (_gate)
        {
            if (_disposed) return;
            try
            {
                var safeMessage = Sanitize(message);
                var exceptionType = exception is null ? string.Empty : $" exception={exception.GetType().Name}";
                var line = $"{DateTimeOffset.UtcNow:O} {level} {Sanitize(category)} event={eventId.Id}{exceptionType} {safeMessage}";
                if (line.Length > 8192) line = line[..8192];
                var bytes = Encoding.UTF8.GetBytes(line + Environment.NewLine);
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                RotateIfRequired(bytes.Length);
                using var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read,
                    bufferSize: 4096, FileOptions.WriteThrough);
                stream.Write(bytes, 0, bytes.Length);
            }
            catch (IOException) { /* Logging failure must not break request processing. */ }
            catch (UnauthorizedAccessException) { /* Do not leak filesystem details into public output. */ }
        }
    }

    private void RotateIfRequired(int incomingBytes)
    {
        var currentBytes = File.Exists(_path) ? new FileInfo(_path).Length : 0;
        if (currentBytes == 0 || currentBytes + incomingBytes <= _maxBytes) return;

        var oldest = $"{_path}.{_retainedFiles}";
        if (File.Exists(oldest)) File.Delete(oldest);
        for (var index = _retainedFiles - 1; index >= 1; index--)
        {
            var source = $"{_path}.{index}";
            if (File.Exists(source)) File.Move(source, $"{_path}.{index + 1}");
        }
        if (File.Exists(_path)) File.Move(_path, $"{_path}.1");
    }

    private static string Sanitize(string value)
    {
        try
        {
            var withoutJwt = JwtPattern.Replace(value, "[REDACTED_TOKEN]");
            var withoutBearer = BearerPattern.Replace(withoutJwt, "Bearer [REDACTED_TOKEN]");
            return SecretAssignmentPattern.Replace(withoutBearer, "$1=[REDACTED]");
        }
        catch (RegexMatchTimeoutException) { return "[REDACTED_LOG_MESSAGE]"; }
    }

    private sealed class BoundedFileLogger(BoundedFileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => owner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            string message;
            try { message = formatter(state, exception); }
            catch { message = "[LOG_FORMAT_FAILED]"; }
            owner.Write(category, logLevel, eventId, message, exception);
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();
        public void Dispose() { }
    }
}
