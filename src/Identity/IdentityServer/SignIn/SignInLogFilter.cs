using Microsoft.Extensions.Options;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Keeps OpenIddict's detailed logs off, whatever log level is configured. They hold refresh tokens, codes and claims.
/// </summary>
internal sealed class SignInLogFilter : IPostConfigureOptions<LoggerFilterOptions>
{
    private const string Category = "OpenIddict";

    public void PostConfigure(string? name, LoggerFilterOptions options)
    {
        var configured = options.Rules
            .Where(rule => rule.CategoryName?.StartsWith(Category, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        foreach (var rule in configured)
        {
            options.Rules.Remove(rule);
        }

        // A rule for one provider wins over a rule for all of them, so each provider that has rules needs its own.
        foreach (var provider in options.Rules.Select(rule => rule.ProviderName).Append(null).Distinct().ToList())
        {
            options.Rules.Add(new LoggerFilterRule(provider, Category, LogLevel.Warning, null));
        }
    }
}
