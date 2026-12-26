using System.Text.Json;
using Bit.Core.AdminConsole.AbilitiesCache;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Services;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Billing.Licenses.Services;
using Bit.Core.Billing.Organizations.Models;
using Bit.Core.Billing.Services;
using Bit.Core.Entities;
using Bit.Core.Exceptions;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Bit.LicenseSigner.Test;

/// <summary>
/// Signs licenses with the offline tool and checks them with the server's own service, as a production server does.
/// </summary>
public sealed class LicenseSignerTests : IDisposable
{
    private const string _password = "only-used-in-this-test";
    private static readonly Guid _installationId = Guid.NewGuid();

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    public LicenseSignerTests() => LicensingCertificate.Create(_directory.FullName, _password);

    public void Dispose() => _directory.Delete(true);

    [Fact]
    public async Task SignedLicense_IsAcceptedByServerThatHasThePublicCertificate()
    {
        var license = await SignAsync();
        var settings = CreateSettings(LicensingCertificate.PublicFileName);
        var server = CreateServer(settings);

        // The license reaches the server as an uploaded file
        license = JsonSerializer.Deserialize<OrganizationLicense>(JsonSerializer.Serialize(license))!;
        var claims = server.GetClaimsPrincipalFromLicense(license);

        Assert.True(license.CanUse(settings, server, claims, out var error), error);
        var organization = OrganizationFactory.Create(new User(), claims, "public", "private");
        Assert.True(license.VerifyData(organization, claims, settings));
        Assert.Equal("Pilot", organization.Name);
        Assert.Equal(5, organization.Seats);
        Assert.True(organization.UsersGetPremium);
        AssertNoCommercialFeatures(organization);
    }

    [Fact]
    public async Task SignedLicense_IsRejectedOnAnotherInstallation()
    {
        var license = await SignAsync();
        var settings = CreateSettings(LicensingCertificate.PublicFileName);
        settings.Installation.Id.Returns(Guid.NewGuid());
        var server = CreateServer(settings);

        Assert.False(license.CanUse(settings, server, server.GetClaimsPrincipalFromLicense(license), out _));
    }

    [Fact]
    public async Task SignedLicense_IsRejectedByServerWithDifferentCertificate()
    {
        var license = await SignAsync();
        var other = _directory.CreateSubdirectory("other");
        LicensingCertificate.Create(other.FullName, _password);
        var server = CreateServer(CreateSettings(Path.Combine("other", LicensingCertificate.PublicFileName)));

        Assert.Throws<BadRequestException>(() => server.GetClaimsPrincipalFromLicense(license));
        Assert.False(server.VerifyLicense(license));
    }

    [Fact]
    public async Task SignedLicense_IsRejectedByServerWithoutCertificate()
    {
        var license = await SignAsync();
        var settings = CreateSettings(LicensingCertificate.PublicFileName);
        settings.LicenseCertificatePath.Returns("REPLACE");

        Assert.False(CreateServer(settings).VerifyLicense(license));
    }

    [Fact]
    public void Server_RefusesToStartWithPrivateKey()
    {
        var settings = CreateSettings(LicensingCertificate.PrivateFileName);
        settings.LicenseCertificatePassword.Returns(_password);

        Assert.Throws<InvalidOperationException>(() => CreateServer(settings));
    }

    [Fact]
    public void Server_RefusesToStartWhenConfiguredCertificateIsMissing()
    {
        Assert.Throws<InvalidOperationException>(() => CreateServer(CreateSettings("missing.cer")));
    }

    [Fact]
    public void Create_DoesNotReplaceExistingCertificate()
    {
        Assert.Throws<IOException>(() => LicensingCertificate.Create(_directory.FullName, _password));
    }

    [Fact]
    public void Create_RejectsShortPassword()
    {
        Assert.Throws<ArgumentException>(() => LicensingCertificate.Create(_directory.FullName, "short"));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(5, 0)]
    [InlineData(5, OrganizationLicenseSigner.MaximumValidDays + 1)]
    public async Task Sign_RejectsValuesOutOfRange(int seats, int days)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => SignAsync(seats, days));
    }

    private async Task<OrganizationLicense> SignAsync(int seats = 5, int days = 30)
    {
        using var certificate = LicensingCertificate.Load(
            Path.Combine(_directory.FullName, LicensingCertificate.PrivateFileName), _password);
        return await OrganizationLicenseSigner.SignAsync(
            new OrganizationLicenseRequest(_installationId, "Pilot", "billing@example.com", seats, days), certificate);
    }

    private IGlobalSettings CreateSettings(string certificateFile)
    {
        var settings = Substitute.For<IGlobalSettings>();
        settings.SelfHosted.Returns(true);
        settings.LicenseDirectory.Returns(_directory.FullName);
        settings.LicenseCertificatePath.Returns(Path.Combine(_directory.FullName, certificateFile));
        settings.Installation.Id.Returns(_installationId);
        return settings;
    }

    private static LicensingService CreateServer(IGlobalSettings settings)
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.EnvironmentName.Returns("Production");
        return new LicensingService(
            Substitute.For<IUserRepository>(),
            Substitute.For<IOrganizationRepository>(),
            Substitute.For<IMailService>(),
            environment,
            Substitute.For<ILogger<LicensingService>>(),
            settings,
            Substitute.For<ILicenseClaimsFactory<Organization>>(),
            Substitute.For<ILicenseClaimsFactory<User>>(),
            Substitute.For<IPushNotificationService>(),
            Substitute.For<IOrganizationAbilityCacheService>(),
            Substitute.For<IAccountPlanRepository>());
    }

    private static void AssertNoCommercialFeatures(Organization organization)
    {
        Assert.False(organization.UseSso);
        Assert.False(organization.UseScim);
        Assert.False(organization.UseKeyConnector);
        Assert.False(organization.UseSecretsManager);
        Assert.False(organization.UsePam);
    }
}
