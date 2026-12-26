namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// Who Microsoft says signed in. Only build this from an ID token whose signature, issuer and audience were checked.
/// </summary>
/// <param name="TenantId">The Microsoft tenant that signed the person in (<c>tid</c>).</param>
/// <param name="ObjectId">The person's permanent id in that tenant (<c>oid</c>). Microsoft never reuses it.</param>
/// <param name="IsMember">
/// True only when Microsoft says that the account belongs to the tenant. A guest can have any email address, so a guest
/// must never be matched by email.
/// </param>
/// <param name="VerifiedEmails">
/// Addresses on a domain that Microsoft checked for the tenant, best match first. Only used the first time a person signs
/// in, because an address can later belong to somebody else.
/// </param>
public record MicrosoftIdentity(Guid TenantId, Guid ObjectId, bool IsMember, IReadOnlyList<string> VerifiedEmails)
{
    /// <summary>
    /// The value that ties the Microsoft account to a user, stored as <see cref="Entities.SsoUser.ExternalId"/>.
    /// </summary>
    public string ExternalId => $"{TenantId:D}.{ObjectId:D}";
}
