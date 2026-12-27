using System.Net;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

/// <summary>What JAM staff approve on the admin page, which the API's background job carries out.</summary>
public class PartnerManualApprovalTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    [Fact]
    public async Task ItIsCarriedOutOnce_AndTheOwnersAreTold()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("second", role: "owner"), HttpStatusCode.Accepted);
        await SyncAsync();
        Assert.Null(await FindOrganizationUserAsync("second"));

        await ApproveAsync(await GetOnlyRequestAsync());
        Assert.Equal("staff@jam.example", (await GetOnlyRequestAsync()).ApprovedBy);
        await SyncAsync();
        await SyncAsync();

        Assert.Equal(OrganizationUserType.Owner, (await FindOrganizationUserAsync("second"))!.Type);
        Assert.Single(MailTo("second"));
        var mail = _factory.Mail.Last(m => m.ToEmails.Contains(Email("owner"))).TextContent;
        Assert.Contains("JAM IT & Design approved these changes", mail);
        Assert.DoesNotContain("staff@jam.example", mail);
        var approval = Assert.Single(await GetApprovalsAsync());
        Assert.NotNull(approval.ProcessedDate);
        Assert.Null(approval.Problem);
    }

    [Fact]
    public async Task WhenThePortalChangesTheRequest_TheApprovalNoLongerCounts()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("second", role: "admin"), HttpStatusCode.Accepted);
        await ApproveAsync(await GetOnlyRequestAsync());

        await PutStaffAsync("stf_2", Staff("third", role: "owner"), HttpStatusCode.Accepted);
        await SyncAsync();

        Assert.Null(await FindOrganizationUserAsync("third"));
        Assert.Contains("has changed", Assert.Single(await GetApprovalsAsync()).Problem);
        Assert.Null((await GetOnlyRequestAsync()).ApprovedBy);
    }

    [Fact]
    public async Task TheOnlyOwner_CannotBeRemoved()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_1", Staff("owner", role: "owner"), HttpStatusCode.OK);
        await AddByHandAsync("second", OrganizationUserType.Owner);
        await PutStaffAsync("stf_1", Leaver("owner", role: "owner"), HttpStatusCode.Accepted);
        await SetStatusAsync("second", OrganizationUserStatusType.Revoked);

        await ApproveAsync(await GetOnlyRequestAsync());
        await SyncAsync();

        Assert.Equal("ready", State(await GetStaffAsync("stf_1")));
        Assert.Contains("only owner", (await GetOnlyRequestAsync()).Problem);
    }

    private async Task<PartnerWaitingRequest> GetOnlyRequestAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var businesses = await scope.ServiceProvider.GetRequiredService<IPartnerWaitingRequestsQuery>().GetAsync();
        return Assert.Single(Assert.Single(businesses, b => b.BusinessExternalId == _businessId).Requests);
    }

    private async Task ApproveAsync(PartnerWaitingRequest request)
    {
        using var scope = _factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IApprovePartnerRequestByHandCommand>().ApproveAsync(
            _businessId, new PartnerRequestAnswer(request.Id, request.Version), "Phoned the office.", "staff@jam.example");
        Assert.True(result.IsSuccess);
    }

    private async Task<ICollection<PartnerManualApproval>> GetApprovalsAsync()
    {
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        return await _factory.GetService<IPartnerManualApprovalRepository>().GetManyByPartnerBusinessIdAsync(business!.Id);
    }
}
