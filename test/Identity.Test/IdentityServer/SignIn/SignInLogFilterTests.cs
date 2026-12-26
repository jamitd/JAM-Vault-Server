using Bit.Identity.IdentityServer.SignIn;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class SignInLogFilterTests
{
    private const string OpenIddictCategory = "OpenIddict.Server.OpenIddictServerDispatcher";

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "OpenIddict")]
    [InlineData(null, "openiddict.server")]
    [InlineData(null, OpenIddictCategory)]
    [InlineData("Recording", null)]
    [InlineData("Recording", "OpenIddict")]
    [InlineData("Recording", OpenIddictCategory)]
    public void AnyConfiguredRule_CannotTurnOpenIddictDetailsOn(string? provider, string? category)
    {
        var recorder = new RecordingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddProvider(recorder);
        });
        services.Configure<LoggerFilterOptions>(options =>
            options.Rules.Add(new LoggerFilterRule(provider, category, LogLevel.Trace, null)));
        services.AddSingleton<IPostConfigureOptions<LoggerFilterOptions>, SignInLogFilter>();
        using var serviceProvider = services.BuildServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

        foreach (var name in new[] { OpenIddictCategory, "Bit.Identity" })
        {
            var logger = loggerFactory.CreateLogger(name);
            logger.LogInformation("information from {Name}", name);
            logger.LogWarning("warning from {Name}", name);
        }

        Assert.Equal(
            [
                $"warning from {OpenIddictCategory}",
                "information from Bit.Identity",
                "warning from Bit.Identity",
            ],
            recorder.Messages);
    }

    [ProviderAlias("Recording")]
    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));

        public void Dispose() { }
    }
}
