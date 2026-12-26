using Bit.Core.Billing.Services;
using Bit.IntegrationTestCommon;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Bit.Billing.IntegrationTest;

/// <summary>
/// Guards the open source build. These tests need no Stripe account, so unlike the rest of this project they always run.
/// </summary>
public class OpenSourceBuildTests
{
    [Fact]
    public Task BillingControllers_CanBeConstructed() => AssertControllersCanBeConstructed<Program>();

    [Fact]
    public Task AdminControllers_CanBeConstructed() => AssertControllersCanBeConstructed<Admin.Program>();

    private static async Task AssertControllersCanBeConstructed<TProgram>() where TProgram : class
    {
        ITestDatabase testDatabase = new SqliteTestDatabase();
        await using var factory = new WebApplicationFactory<TProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Development);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var configValues = new Dictionary<string, string?> { ["globalSettings:databaseProvider"] = "sqlite" };
                testDatabase.ModifyGlobalSettings(configValues);
                config.AddInMemoryCollection(configValues);
            });
            builder.ConfigureTestServices(services =>
            {
                testDatabase.AddDatabase(services);
                // The scheduled jobs are not under test, and the real licensing service needs a certificate.
                services.RemoveAll<IHostedService>();
                services.AddSingleton<ILicensingService, NoopLicensingService>();
            });
        });

        ControllerActivation.AssertAllControllersCanBeConstructed(factory.Services);
    }
}
