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

public record PartnerStudentSeatsExceeded(int SeatsUsed)
    : PartnerError("student_seats_exceeded",
        $"This business has {SeatsUsed} students, which is as many as it may have or more than this request allows.");

public record PartnerLastOwner()
    : PartnerError("last_owner", "This is the only owner. Name another owner first.");

public record PartnerEmailInUse()
    : PartnerError("email_in_use", "Another person at this business has this work email.");

public record PartnerAlreadyDeleted()
    : PartnerError("already_deleted", "The work vault has been deleted. Send startAgain to give the person a new one.");

public record PartnerCannotReopen() : PartnerInvalidRequest(
    "The work vault could not be turned back on. An owner or admin can see why on the members page.");

public record PartnerUnknownSharedVault()
    : PartnerError("unknown_shared_vault", "A shared vault is not on the list for this business, or not for students.");

public record PartnerPublicEmailDomain()
    : PartnerInvalidRequest("Anyone can get an email address on this domain, so it cannot belong to one business.");

public record PartnerDomainNotWaiting()
    : PartnerInvalidRequest("This domain is no longer waiting to be confirmed.");

public record PartnerTwoStepNeeded() : PartnerError("two_step_needed",
    "Turn on two-step login with an authenticator app, a passkey or a YubiKey first. Codes sent by email do not count.");

public record PartnerWrongCode() : PartnerError("wrong_code", "The two-step code is not right.");

public record PartnerTooManyWrongCodes()
    : PartnerError("too_many_wrong_codes", "There have been too many wrong codes. Try again in 15 minutes.");

public record PartnerRequestChanged()
    : PartnerError("request_changed", "This request has changed or is no longer waiting.");

public record PartnerRequestAboutYou()
    : PartnerError("request_about_you", "Another owner has to answer this, because it is about you.");

public record PartnerLinkExpired()
    : PartnerError("link_expired", "This link has expired or has already been used, or the change was replaced.");

public record PartnerNotEligible()
    : PartnerError("not_eligible", "No family offer applies to this person.");

public record PartnerTooManyInvitations()
    : PartnerError("rate_limited", "This person has had 3 invitations today. Try again tomorrow.");

public record PartnerFamilyWorkEmail()
    : PartnerError("work_email", "Use your own personal email address, not one that belongs to a business.");

public record PartnerFamilyPaymentNotReady()
    : PartnerError("payment_not_ready", "Paying for a family vault is not possible yet. Please try again later.");

public record PartnerFamilyTooManyEmails()
    : PartnerError("too_many_emails", "This link has sent too many emails. Ask for a new link in the customer portal.");

public record PartnerFamilyCannotUse()
    : PartnerError("cannot_use", "This family vault already has an offer, or does not need one.");

public record PartnerDomainHasAccounts()
    : PartnerError("domain_has_accounts", "Accounts still use one of the domains that this request leaves out.");

public record PartnerDomainInUse()
    : PartnerError("domain_in_use", "One of these domains has already been verified by another business.");
