using System.Globalization;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Utilities;

namespace Bit.Core.Partner;

/// <summary>
/// Describes what is waiting for an owner's approval, for the emails to owners. Names come from the portal, so they
/// are written in a way that an email app does not turn into a link.
/// </summary>
public static class PartnerRequestText
{
    public static IReadOnlyList<string> Describe(PartnerContext context, PartnerRequest request) =>
        request.Member is null ? Describe(context.Business) : Describe(context, request.Member);

    public static IReadOnlyList<string> Describe(PartnerBusiness business)
    {
        var requests = new List<string>();
        if (business.PendingClose)
        {
            requests.Add("Close the business. Its shared vaults and work accounts would be deleted after 90 days.");
        }

        var current = business.GetEmailDomains();
        requests.AddRange(business.GetPendingDomains().Select(domain => current.Count == 0
            ? $"Add the email domain {domain}. People with an address on it could join."
            : $"Add the email domain {domain}, next to {string.Join(", ", current)}. " +
              "People with an address on it could join."));
        return requests;
    }

    public static IReadOnlyList<string> Describe(PartnerContext context, PartnerMember member)
    {
        if (member.PendingChange is not { } change)
        {
            return [];
        }

        var who = $"{CoreHelpers.PreventEmailAutoLinking(member.Name)} ({member.Email})";
        var requests = new List<string>();
        switch (change)
        {
            case PartnerPendingChange.Left:
                requests.Add(member.PendingLeavesAt is { } date
                    ? $"{who} would leave on {date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}."
                    : $"{who} would leave.");
                break;
            case PartnerPendingChange.WorkVaultOff:
                requests.Add($"{who} would lose their work vault.");
                break;
            case PartnerPendingChange.Join:
                requests.Add($"{who} would join as an {Name(member.PendingRole ?? member.Role)}.");
                break;
        }

        if (change != PartnerPendingChange.Join && member.PendingRole is { } role)
        {
            var present = context.GetOrganizationUser(member)?.Type ?? member.Role;
            requests.Add($"{who} would change from {Name(present)} to {Name(role)}.");
        }

        if (member.PendingEmail is { } email)
        {
            requests.Add($"{who} would change their work email to {email}.");
        }

        return requests;
    }

    private static string Name(OrganizationUserType role) => role switch
    {
        OrganizationUserType.Owner => "owner",
        OrganizationUserType.Admin => "admin",
        _ => "user",
    };
}
