using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TaskMaster.Api.Tests.Support;

/// <summary>One captured log call: level, category, the formatted text, the exception, the named fields and the scope fields.</summary>
public sealed record LogEntry(
    LogLevel Level,
    string Category,
    string Message,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> Fields,
    IReadOnlyDictionary<string, object?> ScopeFields)
{
    /// <summary>Everything a log reader could see: message, exception text, field values and scope values, in one string.</summary>
    public string EverythingAsText =>
        string.Join(" | ", new[] { Message, Exception?.ToString() ?? "" }
            .Concat(Fields.Select(f => $"{f.Key}={f.Value}"))
            .Concat(ScopeFields.Select(f => $"{f.Key}={f.Value}")));
}

/// <summary>
/// A logger provider that keeps the entries in memory, so a test can assert on what was logged (slides 13-18, Exercise 3).
/// Implementing ISupportExternalScope lets it see BeginScope values such as {TraceId} too.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public IReadOnlyList<LogEntry> Entries => _entries.ToArray();

    public void Clear() => _entries.Clear();

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose() { }

    private sealed class CapturingLogger : ILogger
    {
        private readonly string _category;
        private readonly CapturingLoggerProvider _owner;

        public CapturingLogger(string category, CapturingLoggerProvider owner)
        {
            _category = category;
            _owner = owner;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => _owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = ToDictionary(state as IEnumerable<KeyValuePair<string, object?>>);

            var scopeFields = new Dictionary<string, object?>();
            _owner._scopes.ForEachScope((scope, target) =>
            {
                if (scope is IEnumerable<KeyValuePair<string, object>> pairs)
                    foreach (var pair in pairs)
                        target[pair.Key] = pair.Value;
            }, scopeFields);

            _owner._entries.Enqueue(new LogEntry(logLevel, _category, formatter(state, exception), exception, fields, scopeFields));
        }

        private static Dictionary<string, object?> ToDictionary(IEnumerable<KeyValuePair<string, object?>>? pairs)
        {
            var result = new Dictionary<string, object?>();
            if (pairs is null) return result;
            foreach (var pair in pairs)
                result[pair.Key] = pair.Value;
            return result;
        }
    }
}

/// <summary>For unit tests of one class: a typed logger plus the provider it writes to.</summary>
public sealed class TestLogger<T> : ILogger<T>
{
    public CapturingLoggerProvider Provider { get; } = new();
    private readonly ILogger _inner;

    public TestLogger() => _inner = Provider.CreateLogger(typeof(T).FullName ?? typeof(T).Name);

    public IReadOnlyList<LogEntry> Entries => Provider.Entries;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => _inner.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => _inner.IsEnabled(logLevel);

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => _inner.Log(logLevel, eventId, state, exception, formatter);
}
