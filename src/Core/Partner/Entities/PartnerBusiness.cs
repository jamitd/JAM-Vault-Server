using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Bit.Core.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// A business as the customer portal last described it.
/// </summary>
public class PartnerBusiness : ITableObject<Guid>
{
    public const int StudentsPerSeat = 5;

    /// <summary>How long a closed business can still be opened again.</summary>
    public const int DaysUntilDeletion = 90;

    public Guid Id { get; set; }

    /// <summary>The portal's own permanent ID. It is case-sensitive.</summary>
    [MaxLength(64)]
    public string ExternalId { get; set; } = null!;

    /// <summary>
    /// The ID set aside for the business's organization, which does not exist until the business has seats.
    /// Setting it aside first means that a repeated request cannot create a second organization.
    /// </summary>
    public Guid OrganizationId { get; set; }

    /// <summary>The last revision that was applied in full, or 0 when none has been.</summary>
    public long Revision { get; set; }

    /// <summary>A hash of the last request, to tell a repeat from a different request with the same revision.</summary>
    [MaxLength(64)]
    public string RequestHash { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Name { get; set; } = null!;
    public PartnerBusinessStatus Status { get; set; }

    /// <summary>The number of staff work vaults the business pays for.</summary>
    public int Seats { get; set; }

    /// <summary>The number of students the business may have, on top of <see cref="Seats"/>.</summary>
    public int StudentSeats { get; set; }
    public PartnerFamilyOffer FamilyOffer { get; set; }

    /// <summary>A JSON array of domain names.</summary>
    public string EmailDomains { get; set; } = "[]";

    /// <summary>The portal's ID for the first owner, kept only until they have been invited.</summary>
    [MaxLength(64)]
    public string? FirstOwnerStaffId { get; set; }

    /// <summary>The first owner's work email, kept only until they have been invited.</summary>
    [MaxLength(256)]
    public string? FirstOwnerEmail { get; set; }

    /// <summary>Whether a request to close the business is waiting for an owner's approval.</summary>
    public bool PendingClose { get; set; }

    /// <summary>A JSON array of the new domains that are waiting for an owner's approval, or null.</summary>
    public string? PendingDomains { get; set; }
    public DateTime? PendingRequestedDate { get; set; }
    public DateTime? PendingExpirationDate { get; set; }

    /// <summary>Whether the business's owners have been emailed about the waiting request.</summary>
    public bool PendingNotified { get; set; }
    public DateTime? ClosedDate { get; set; }

    /// <summary>A hash of the last state that the portal was sent an event about.</summary>
    [MaxLength(64)]
    public string NotifiedState { get; set; } = string.Empty;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }

    public IReadOnlyList<string> GetEmailDomains() => JsonSerializer.Deserialize<List<string>>(EmailDomains) ?? [];

    public void SetEmailDomains(IEnumerable<string> domains) =>
        EmailDomains = JsonSerializer.Serialize(NormalizeDomains(domains));

    public IReadOnlyList<string> GetPendingDomains() =>
        PendingDomains is null ? [] : JsonSerializer.Deserialize<List<string>>(PendingDomains) ?? [];

    public bool HasPending() => PendingClose || PendingDomains is not null;

    public void SetPending(bool close, IReadOnlyList<string> domains, DateTime now)
    {
        PendingClose = close;
        PendingDomains = domains.Count == 0 ? null : JsonSerializer.Serialize(NormalizeDomains(domains));
        PendingRequestedDate = HasPending() ? now : null;
        PendingExpirationDate = HasPending() ? now.AddDays(PartnerApproval.DaysToAnswer) : null;
        PendingNotified = false;
    }

    public void SetStatus(PartnerBusinessStatus status, DateTime now)
    {
        ClosedDate = status == PartnerBusinessStatus.Closed ? ClosedDate ?? now : null;
        Status = status;
    }

    public void ClearPending() => SetPending(false, [], default);

    public static bool IsOnDomain(string email, string domain) =>
        email.EndsWith($"@{domain}", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<string> NormalizeDomains(IEnumerable<string> domains) =>
        [.. domains.Select(d => d.Trim().ToLowerInvariant()).Distinct().Order(StringComparer.Ordinal)];
}
