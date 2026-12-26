using System.Security.Cryptography.X509Certificates;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.Enums;
using Bit.Core.Billing.Licenses.Models;
using Bit.Core.Billing.Licenses.Services;
using Bit.Core.Billing.Licenses.Services.Implementations;
using Bit.Core.Billing.Organizations.Models;
using Bit.Core.Enums;
using Bit.Core.Utilities;

namespace Bit.LicenseSigner;

public record OrganizationLicenseRequest(
    Guid InstallationId,
    string Name,
    string BillingEmail,
    int Seats,
    int ValidDays);

public static class OrganizationLicenseSigner
{
    public const int MaximumValidDays = 366;

    public static async Task<OrganizationLicense> SignAsync(OrganizationLicenseRequest request,
        X509Certificate2 certificate)
    {
        if (request.InstallationId == Guid.Empty)
        {
            throw new ArgumentException("The installation ID is missing.");
        }

        if (request.Seats < 1)
        {
            throw new ArgumentException("The number of seats must be at least 1.");
        }

        if (request.ValidDays is < 1 or > MaximumValidDays)
        {
            throw new ArgumentException($"The number of days must be between 1 and {MaximumValidDays}.");
        }

        var organization = CreateOrganization(request);
        var claims = await new OrganizationLicenseClaimsFactory().GenerateClaims(organization,
            new LicenseContext { InstallationId = request.InstallationId, SubscriptionInfo = null! });

        // The server reads every value from the signed token. The rest identifies the file and helps people read it.
        return new OrganizationLicense
        {
            LicenseType = LicenseType.Organization,
            LicenseKey = organization.LicenseKey,
            InstallationId = request.InstallationId,
            Id = organization.Id,
            Name = organization.Name,
            BillingEmail = organization.BillingEmail,
            Plan = organization.Plan,
            PlanType = organization.PlanType,
            Seats = organization.Seats,
            Enabled = true,
            SelfHost = true,
            Version = OrganizationLicense.CurrentLicenseFileVersion,
            Issued = DateTime.UtcNow,
            Expires = organization.ExpirationDate,
            Token = LicenseTokenGenerator.Generate(certificate, claims, $"organization:{organization.Id}",
                organization.ExpirationDate!.Value),
        };
    }

    /// <summary>
    /// Turns on the features that the open source server provides. Single sign-on, SCIM, Key Connector, Secrets
    /// Manager and privileged access stay off because their code belongs to Bitwarden's commercial edition.
    /// </summary>
    private static Organization CreateOrganization(OrganizationLicenseRequest request) => new()
    {
        Id = CoreHelpers.GenerateComb(),
        Name = request.Name,
        BillingEmail = request.BillingEmail,
        LicenseKey = CoreHelpers.SecureRandomString(20),
        Plan = "Enterprise (Annually)",
        PlanType = PlanType.EnterpriseAnnually,
        Seats = request.Seats,
        Enabled = true,
        ExpirationDate = DateTime.UtcNow.AddDays(request.ValidDays),
        SelfHost = true,
        UsePasswordManager = true,
        UsersGetPremium = true,
        UsePolicies = true,
        // JAM Vault's own Sign in with Microsoft
        UseSso = true,
        UseGroups = true,
        UseDirectory = true,
        UseEvents = true,
        UseTotp = true,
        Use2fa = true,
        UseApi = true,
        UseResetPassword = true,
        UseCustomPermissions = true,
        UseMyItems = true,
    };
}
