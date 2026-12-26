namespace Bit.Identity.MicrosoftSso;

/// <summary>
/// Claims in Microsoft's ID tokens. <see cref="AccountStatus"/> and <see cref="EmailDomainOwnerVerified"/> are only there
/// when the app registration asks for them.
/// </summary>
/// <seealso href="https://learn.microsoft.com/entra/identity-platform/optional-claims-reference"/>
public static class MicrosoftClaimTypes
{
    public const string TenantId = "tid";
    public const string ObjectId = "oid";
    public const string PreferredUsername = "preferred_username";
    public const string EmailDomainOwnerVerified = "xms_edov";
    public const string AccountStatus = "acct";

    /// <summary>The <see cref="AccountStatus"/> of an account that belongs to the tenant. A guest has 1.</summary>
    public const string Member = "0";
}
