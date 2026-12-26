using System.Collections.Concurrent;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Identity.IntegrationTest.Helpers;

/// <summary>
/// Keeps every message that a server logs, at the most detailed level.
/// </summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Messages { get; } = [];

    public void Record(IdentityApplicationFactory factory) => factory.ConfigureServices(services =>
    {
        services.RemoveAll<ILoggerFactory>();
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerFactory, LoggerFactory>();
        services.AddSingleton<ILoggerProvider>(this);
        services.Configure<LoggerFilterOptions>(options =>
        {
            options.Rules.Clear();
            options.MinLevel = LogLevel.Trace;
        });
    });

    public ILogger CreateLogger(string categoryName) => this;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Messages.Enqueue($"{formatter(state, exception)} {exception}");

    public void Dispose() { }
}
