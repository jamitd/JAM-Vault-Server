using Bit.Core.AdminConsole.Utilities.v2;

namespace Bit.Core.Partner;

/// <summary>
/// An expected failure that the portal is told about by its code. Messages must not repeat what the portal sent.
/// </summary>
public abstract record PartnerError(string Code, string Message) : Error(Message);

public record PartnerInvalidRequest(string Message) : PartnerError("invalid_request", Message);

public record PartnerNotFound() : PartnerError("not_found", "There is no such business or staff member.");

public record PartnerStaleRevision()
    : PartnerError("stale_revision", "JAM Vault already has this revision, or a newer one, with different details.");

public record PartnerSeatsExceeded(int SeatsUsed)
    : PartnerError("seats_exceeded", $"This business is using {SeatsUsed} seats, so it needs at least that many.");

public record PartnerPublicEmailDomain()
    : PartnerInvalidRequest("Anyone can get an email address on this domain, so it cannot belong to one business.");

public record PartnerDomainNotWaiting()
    : PartnerInvalidRequest("This domain is no longer waiting to be confirmed.");

public record PartnerDomainHasAccounts()
    : PartnerError("domain_has_accounts", "Accounts still use one of the domains that this request leaves out.");

public record PartnerDomainInUse()
    : PartnerError("domain_in_use", "One of these domains has already been verified by another business.");
