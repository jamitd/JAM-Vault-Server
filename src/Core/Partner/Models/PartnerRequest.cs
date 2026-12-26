using System.Security.Cryptography;
using System.Text.Json;
using Bit.Core.Entities;
using Bit.Core.Partner.Entities;

namespace Bit.Core.Partner.Models;

/// <summary>
/// Something that the customer portal has asked for and that waits for an owner's answer.
/// </summary>
/// <param name="Id">The person's ID, or <see cref="BusinessId"/> when it is about the business itself.</param>
/// <param name="Version">
/// Changes when the portal changes the request, so that an owner cannot approve something other than what they saw.
/// </param>
/// <param name="Member">Null when it is about the business itself.</param>
/// <param name="IsAboutViewer">Whether it would change the owner who is looking, so another owner has to answer.</param>
public record PartnerRequest(string Id, string Version, PartnerMember? Member, bool IsAboutViewer)
{
    public const string BusinessId = "business";

    /// <param name="viewer">Null for JAM staff, who are not part of the business.</param>
    public static IReadOnlyList<PartnerRequest> GetAll(PartnerContext context, User? viewer)
    {
        var business = context.Business;
        var requests = new List<PartnerRequest>();
        if (business.HasPending())
        {
            requests.Add(new PartnerRequest(
                BusinessId,
                Hash(new { business.PendingClose, business.PendingDomains, business.PendingRequestedDate }),
                null,
                false));
        }

        requests.AddRange(context.Members
            .Where(m => m.PendingChange is not null)
            .OrderBy(m => m.PendingRequestedDate)
            .ThenBy(m => m.ExternalId, StringComparer.Ordinal)
            .Select(m => new PartnerRequest(
                m.Id.ToString(),
                Hash(new
                {
                    m.Name,
                    m.Email,
                    m.PendingChange,
                    m.PendingRole,
                    m.PendingEmail,
                    m.PendingLeavesAt,
                    m.PendingRequestedDate,
                }),
                m,
                viewer is not null && (context.GetOrganizationUser(m)?.UserId == viewer.Id ||
                    PartnerContext.IsSame(m.Email, viewer.Email)))));
        return requests;
    }

    private static string Hash(object content) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)));
}
