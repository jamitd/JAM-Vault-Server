
namespace Bit.Core.Auth.IdentityServer;

public static class ApiScopes
{
    public const string Api = "api";
    public const string ApiInstallation = "api.installation";
    public const string ApiLicensing = "api.licensing";
    public const string ApiOrganization = "api.organization";
    public const string ApiPush = "api.push";
    public const string ApiSecrets = "api.secrets";
    public const string ApiPamCredentialRotation = "api.pam.rotation";
    public const string Internal = "internal";
    public const string ApiSendAccess = "api.send.access";
    public const string ApiPartner = "api.partner";

    public static readonly IReadOnlyList<string> All =
    [
        Api, ApiPush, ApiLicensing, ApiOrganization, ApiInstallation, Internal, ApiSecrets, ApiPamCredentialRotation,
        ApiSendAccess,
    ];
}
