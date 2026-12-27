using System.Text.RegularExpressions;
using System.Web;
using Bit.Admin.Jobs;
using Bit.Core.AdminConsole.Enums;
using Bit.Core.AdminConsole.Enums.Provider;
using Bit.Core.AdminConsole.Repositories;
using Bit.Core.Billing.Enums;
using Bit.Core.Billing.Pricing;
using Bit.Core.Billing.Pricing.NoPaymentProcessor;
using Bit.Core.Billing.Services;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Utilities;
using Bit.Infrastructure.EntityFramework.Repositories;
using Bit.Test.Common.Helpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using OtpNet;
using Organization = Bit.Infrastructure.EntityFramework.AdminConsole.Models.Organization;
using Provider = Bit.Infrastructure.EntityFramework.Providers.Models.Provider;
using ProviderOrganization = Bit.Infrastructure.EntityFramework.Providers.Models.ProviderOrganization;

namespace Admin.Test.Integration.Factories;

/// <summary>
/// Runs the Admin host in process over an in-memory SQLite database that this factory owns.
/// Tests use the HTTP client accessor and the intent methods.
/// </summary>
public sealed class AdminApplicationFactory : IAsyncDisposable
{
    public const string AdminEmail = "admin@localhost";

    /// <summary>
    /// Stands in for the folders that the Admin Portal shares with the updater.
    /// </summary>
    public string UpdatesFolder { get; } = Directory.CreateTempSubdirectory("admin-updates-").FullName;

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Bit.Admin.Program> _factory;

    public AdminApplicationFactory() : this(Environments.Development)
    {
    }

    internal AdminApplicationFactory(string environmentName)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = new WebApplicationFactory<Bit.Admin.Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environmentName);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // The provider selects the EF Core setup. The connection string is never used,
                    // because ConfigureServices replaces the DbContext registration.
                    ["globalSettings:databaseProvider"] = "sqlite",
                    ["globalSettings:sqlite:connectionString"] = "Data Source=ignored.db",
                    ["globalSettings:distributedCache:redis:connectionString"] = "",

                    // The Admin portal reads its admins from configuration. Without an entry,
                    // the login page sends no passwordless email and sign-in cannot complete.
                    ["adminSettings:admins"] = AdminEmail,

                    // Permissions come from the admin's role; without one, pages render no editable fields.
                    ["adminSettings:role:owner"] = AdminEmail,

                    ["adminSettings:updates:statusFolder"] = UpdatesFolder,
                    ["adminSettings:updates:requestFolder"] = UpdatesFolder,
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<DatabaseContext>>();
                services.AddDbContext<DatabaseContext>(options => options.UseSqlite(_connection));

                // The passwordless sign-in token reaches the admin only by email, so the
                // substitute records the send for SignInAdminAsync to read.
                services.AddSingleton(Substitute.For<IMailService>());
                services.AddSingleton(Substitute.For<IMailer>());

                // The real licensing service loads a signing certificate the test host doesn't have.
                services.AddSingleton(Substitute.For<ILicensingService>());

                // The real pricing client calls a remote pricing service. The static catalog keeps the
                // tests off the network.
                services.RemoveAll<IPricingClient>();
                services.AddSingleton<IPricingClient, StaticPricingClient>();

                // The scheduled jobs are not under test. Removing them keeps them from running during a test.
                var jobsHostedService = services.Single(sd => sd.ImplementationType == typeof(JobsHostedService));
                services.Remove(jobsHostedService);
            });
        });

        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseContext>().Database.EnsureCreated();
    }

    public HttpClient CreateClient() => _factory.CreateClient();

    public IServiceProvider Services => _factory.Services;

    public HttpClient CreateClient(WebApplicationFactoryClientOptions options) => _factory.CreateClient(options);

    /// <summary>
    /// Signs in to the Admin portal with both steps and returns a client whose
    /// cookies carry an authenticated admin session.
    /// </summary>
    public async Task<HttpClient> SignInAdminAsync()
    {
        // A code works once, so every sign-in sets up a new authenticator app.
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DatabaseContext>().AdminTwoSteps.ExecuteDeleteAsync();
        }

        var client = _factory.CreateClient();
        await SetUpTwoStepAsync(client, await OpenEmailedLinkAsync(client));
        return client;
    }

    /// <summary>
    /// Does the first step only, and returns the page that the emailed link leads to.
    /// </summary>
    public async Task<HttpResponseMessage> OpenEmailedLinkAsync(HttpClient client, string returnUrl = "/")
    {
        await Assert.SuccessResponseAsync(await PostFormAsync(client, "/login", "/login",
            new Dictionary<string, string> { ["Email"] = AdminEmail }));

        var mailService = _factory.Services.GetRequiredService<IMailService>();
        var token = mailService.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IMailService.SendPasswordlessSignInAsync))
            .Select(c => (string?)c.GetArguments()[1])
            .LastOrDefault();
        if (string.IsNullOrEmpty(token))
        {
            Assert.Fail($"No passwordless sign-in email was sent to {AdminEmail}.");
        }

        var confirmResponse = await client.GetAsync(
            $"/login/confirm?email={HttpUtility.UrlEncode(AdminEmail)}&token={HttpUtility.UrlEncode(token)}" +
            $"&returnUrl={HttpUtility.UrlEncode(returnUrl)}");
        await Assert.SuccessResponseAsync(confirmResponse);
        return confirmResponse;
    }

    /// <summary>
    /// Finishes the set-up page of the second step, and returns the page with the recovery code.
    /// </summary>
    public static async Task<string> SetUpTwoStepAsync(HttpClient client, HttpResponseMessage setUpPage)
    {
        Assert.Equal("/login/two-step/set-up", setUpPage.RequestMessage?.RequestUri?.AbsolutePath);
        var html = await setUpPage.Content.ReadAsStringAsync();
        var secret = Regex.Match(html, "<code>(?<secret>[A-Z2-7 ]+)</code>").Groups["secret"].Value;
        var ticket = Regex.Match(html, "name=\"Ticket\" value=\"(?<ticket>[^\"]+)\"").Groups["ticket"].Value;

        var response = await client.PostAsync("/login/two-step/set-up", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Ticket"] = HttpUtility.HtmlDecode(ticket),
                ["Code"] = new Totp(Base32Encoding.ToBytes(secret.Replace(" ", ""))).ComputeTotp(),
                ["__RequestVerificationToken"] = ExtractAntiforgeryToken(html),
            }));
        await Assert.SuccessResponseAsync(response);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Posts a form the way a browser does: with the antiforgery token of the page that shows it.
    /// </summary>
    public static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string pageUrl, string postUrl, Dictionary<string, string> fields)
    {
        var page = await client.GetAsync(pageUrl);
        await Assert.SuccessResponseAsync(page);
        fields["__RequestVerificationToken"] = ExtractAntiforgeryToken(await page.Content.ReadAsStringAsync());
        return await client.PostAsync(postUrl, new FormUrlEncodedContent(fields));
    }

    /// <summary>
    /// Stores an Enterprise organization linked to a new provider of the given type.
    /// Writes to the database directly, so a variant against a real instance must skip it.
    /// </summary>
    public async Task<(Guid ProviderId, Guid OrganizationId)> CreateProviderOrganizationAsync(ProviderType providerType)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var provider = new Provider
        {
            Id = CoreHelpers.GenerateComb(),
            Name = "Provider",
            BillingEmail = "provider@example.com",
            Type = providerType,
            Status = ProviderStatusType.Billable,
            Enabled = true,
        };
        var organization = new Organization
        {
            Id = CoreHelpers.GenerateComb(),
            Name = "Client",
            BillingEmail = "client@example.com",
            Plan = "Enterprise (Annually)",
            PlanType = PlanType.EnterpriseAnnually,
            Seats = 10,
            Enabled = true,
        };

        db.Providers.Add(provider);
        db.Organizations.Add(organization);
        db.ProviderOrganizations.Add(new ProviderOrganization
        {
            Id = CoreHelpers.GenerateComb(),
            ProviderId = provider.Id,
            OrganizationId = organization.Id,
        });
        await db.SaveChangesAsync();

        return (provider.Id, organization.Id);
    }

    /// <summary>
    /// Stores a business from the customer portal whose first owner waits for its domain to be confirmed.
    /// </summary>
    public async Task<PartnerBusiness> CreateBusinessWaitingForDomainAsync(string name, string domainName)
    {
        using var scope = _factory.Services.CreateScope();
        var organization = await scope.ServiceProvider.GetRequiredService<IOrganizationRepository>().CreateAsync(
            new Bit.Core.AdminConsole.Entities.Organization
            {
                Name = name,
                BillingEmail = $"owner@{domainName}",
                Plan = "Enterprise (Annually)",
                PlanType = PlanType.EnterpriseAnnually,
                Status = OrganizationStatusType.Pending,
                UsePolicies = true,
                UseOrganizationDomains = true,
            });
        await scope.ServiceProvider.GetRequiredService<IOrganizationDomainRepository>().CreateAsync(
            new Bit.Core.Entities.OrganizationDomain
            {
                OrganizationId = organization.Id,
                DomainName = domainName,
                Txt = "jv=test",
            });
        return await scope.ServiceProvider.GetRequiredService<IPartnerBusinessRepository>().CreateAsync(
            new PartnerBusiness
            {
                ExternalId = $"biz_{Guid.NewGuid():N}",
                OrganizationId = organization.Id,
                Revision = 1,
                Name = name,
                FirstOwnerEmail = $"owner@{domainName}",
            });
    }

    /// <summary>
    /// Stores a business from the customer portal that waits for an owner to approve closing it.
    /// </summary>
    public async Task<PartnerBusiness> CreateBusinessWaitingForApprovalAsync(string name)
    {
        var business = await CreateBusinessWaitingForDomainAsync(name, $"{Guid.NewGuid():N}.example");
        business.PendingClose = true;
        business.PendingRequestedDate = DateTime.UtcNow;
        business.PendingExpirationDate = DateTime.UtcNow.AddDays(7);
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPartnerBusinessRepository>().ReplaceAsync(business);
        return business;
    }

    public async Task<IReadOnlyList<PartnerManualApproval>> GetManualApprovalsAsync(PartnerBusiness business)
    {
        using var scope = _factory.Services.CreateScope();
        return [.. await scope.ServiceProvider.GetRequiredService<IPartnerManualApprovalRepository>()
            .GetManyByPartnerBusinessIdAsync(business.Id)];
    }

    /// <returns>
    /// Whether the domain is trusted, whether the policy that comes with it is on, and who at JAM confirmed it.
    /// </returns>
    public async Task<(bool Trusted, bool SingleOrganization, IReadOnlyList<string> ConfirmedBy)> GetDomainStateAsync(PartnerBusiness business)
    {
        using var scope = _factory.Services.CreateScope();
        var domains = await scope.ServiceProvider.GetRequiredService<IOrganizationDomainRepository>()
            .GetDomainsByOrganizationIdAsync(business.OrganizationId);
        var confirmations = await scope.ServiceProvider.GetRequiredService<IPartnerDomainConfirmationRepository>()
            .GetManyByPartnerBusinessIdAsync(business.Id);
        var policy = await scope.ServiceProvider.GetRequiredService<IPolicyRepository>()
            .GetByOrganizationIdTypeAsync(business.OrganizationId, PolicyType.SingleOrg);
        return (domains.Single().VerifiedDate.HasValue, policy?.Enabled == true, [.. confirmations.Select(c => c.ConfirmedBy)]);
    }

    public static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            """
            name="__RequestVerificationToken"[^>]*value="(?<token>[^"]+)"
            """);
        if (!match.Success)
        {
            Assert.Fail("The page has no antiforgery token.");
        }

        return match.Groups["token"].Value;
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        _connection.Dispose();
        Directory.Delete(UpdatesFolder, recursive: true);
    }
}
