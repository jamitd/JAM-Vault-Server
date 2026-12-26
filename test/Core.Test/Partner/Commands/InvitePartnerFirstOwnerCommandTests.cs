using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers.Models;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

[SutProviderCustomize]
public class InvitePartnerFirstOwnerCommandTests
{
    [Theory, BitAutoData]
    public async Task InviteIfReady_InvitesTheOwnerAndForgetsTheirEmail(
        SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization, PartnerBusiness business)
    {
        Setup(sutProvider, organization, business, new OrganizationDomain { DomainName = "Example.com" }, verified: true);

        await sutProvider.Sut.InviteIfReadyAsync(business);

        await sutProvider.GetDependency<IOrganizationUserRepository>().Received(1).CreateAsync(
            Arg.Is<OrganizationUser>(u => u.Email == "owner@example.com" && u.Type == OrganizationUserType.Owner &&
                u.ExternalId == "staff_1" && u.OrganizationId == organization.Id && u.UserId == null));
        await sutProvider.GetDependency<ISendOrganizationInvitesCommand>().Received(1)
            .SendInvitesAsync(Arg.Is<SendInvitesRequest>(r => r.InitOrganization && r.Users.Length == 1));
        await sutProvider.GetDependency<IPartnerBusinessRepository>().Received(1)
            .ReplaceAsync(Arg.Is<PartnerBusiness>(b => b.FirstOwnerEmail == null && b.FirstOwnerStaffId == null));
    }

    [Theory, BitAutoData]
    public async Task InviteIfReady_DomainNotVerified_InvitesNobody(
        SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization, PartnerBusiness business)
    {
        Setup(sutProvider, organization, business, new OrganizationDomain { DomainName = "example.com" }, verified: false);

        await sutProvider.Sut.InviteIfReadyAsync(business);

        await AssertNothingSentAsync(sutProvider);
        Assert.Equal("owner@example.com", business.FirstOwnerEmail);
    }

    [Theory]
    [BitAutoData("other.com")]
    [BitAutoData("mple.com")]
    [BitAutoData("sub.example.com")]
    public async Task InviteIfReady_OnlyAnotherDomainIsVerified_InvitesNobody(string verifiedDomain,
        SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization, PartnerBusiness business)
    {
        Setup(sutProvider, organization, business, new OrganizationDomain { DomainName = verifiedDomain }, verified: true);

        await sutProvider.Sut.InviteIfReadyAsync(business);

        await AssertNothingSentAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteIfReady_AlreadyInvited_DoesNothing(
        SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization, PartnerBusiness business)
    {
        Setup(sutProvider, organization, business, new OrganizationDomain { DomainName = "example.com" }, verified: true);
        business.FirstOwnerEmail = null;

        await sutProvider.Sut.InviteIfReadyAsync(business);

        await AssertNothingSentAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteIfReady_EmailFailedLastTime_SendsItAgainWithoutASecondOwner(
        SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization, PartnerBusiness business,
        OrganizationUser owner)
    {
        Setup(sutProvider, organization, business, new OrganizationDomain { DomainName = "example.com" }, verified: true);
        sutProvider.GetDependency<IOrganizationUserRepository>()
            .GetManyByOrganizationAsync(organization.Id, OrganizationUserType.Owner).Returns([owner]);

        await sutProvider.Sut.InviteIfReadyAsync(business);

        await sutProvider.GetDependency<IOrganizationUserRepository>().DidNotReceiveWithAnyArgs()
            .CreateAsync(default(OrganizationUser)!);
        await sutProvider.GetDependency<ISendOrganizationInvitesCommand>().Received(1)
            .SendInvitesAsync(Arg.Is<SendInvitesRequest>(r => r.Users.Single() == owner));
    }

    private static void Setup(SutProvider<InvitePartnerFirstOwnerCommand> sutProvider, Organization organization,
        PartnerBusiness business, OrganizationDomain domain, bool verified)
    {
        organization.Status = OrganizationStatusType.Pending;
        business.OrganizationId = organization.Id;
        business.FirstOwnerEmail = "owner@example.com";
        business.FirstOwnerStaffId = "staff_1";
        if (verified)
        {
            domain.SetVerifiedDate();
        }

        sutProvider.GetDependency<IOrganizationRepository>().GetByIdAsync(organization.Id).Returns(organization);
        sutProvider.GetDependency<IOrganizationDomainRepository>()
            .GetDomainsByOrganizationIdAsync(organization.Id).Returns([domain]);
        sutProvider.GetDependency<IOrganizationUserRepository>()
            .GetManyByOrganizationAsync(organization.Id, OrganizationUserType.Owner).Returns([]);
    }

    private static async Task AssertNothingSentAsync(SutProvider<InvitePartnerFirstOwnerCommand> sutProvider)
    {
        await sutProvider.GetDependency<IOrganizationUserRepository>().DidNotReceiveWithAnyArgs()
            .CreateAsync(default(OrganizationUser)!);
        await sutProvider.GetDependency<ISendOrganizationInvitesCommand>().DidNotReceiveWithAnyArgs()
            .SendInvitesAsync(default!);
    }
}
