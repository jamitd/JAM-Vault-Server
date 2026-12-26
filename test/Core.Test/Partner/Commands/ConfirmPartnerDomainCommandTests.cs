using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.Entities;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

[SutProviderCustomize]
public class ConfirmPartnerDomainCommandTests
{
    private const string _staff = "staff@jam.example";

    [Theory, BitAutoData]
    public async Task Confirm_RecordsWhoDidItAndThenTrustsTheDomain(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        var domain = Setup(sutProvider, business, "example.com");

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, domain.Id, _staff);

        Assert.True(result.IsSuccess);
        Received.InOrder(() =>
        {
            sutProvider.GetDependency<IPartnerDomainConfirmationRepository>().CreateAsync(
                Arg.Is<PartnerDomainConfirmation>(c => c.PartnerBusinessId == business.Id &&
                    c.DomainName == "example.com" && c.ConfirmedBy == _staff));
            sutProvider.GetDependency<IVerifyOrganizationDomainCommand>().SystemTrustOrganizationDomainAsync(domain);
        });
        // The API process owns the business's record.
        await sutProvider.GetDependency<IPartnerBusinessRepository>().DidNotReceiveWithAnyArgs().ReplaceAsync(default!);
    }

    [Theory]
    [BitAutoData("gmail.com")]
    [BitAutoData("Outlook.com")]
    public async Task Confirm_PublicEmailDomain_IsRefused(string name,
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        var domain = Setup(sutProvider, business, name);

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, domain.Id, _staff);

        Assert.IsType<PartnerPublicEmailDomain>(result.AsError);
        await AssertNotTrustedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Confirm_TrustedForAnotherBusiness_IsRefused(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        var domain = Setup(sutProvider, business, "example.com");
        sutProvider.GetDependency<IOrganizationDomainRepository>().GetClaimedDomainsByDomainNameAsync("example.com")
            .Returns([new OrganizationDomain { OrganizationId = Guid.NewGuid(), DomainName = "example.com" }]);

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, domain.Id, _staff);

        Assert.IsType<PartnerDomainInUse>(result.AsError);
        await AssertNotTrustedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Confirm_DomainOfAnotherBusiness_IsRefused(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        Setup(sutProvider, business, "example.com");

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, Guid.NewGuid(), _staff);

        Assert.IsType<PartnerDomainNotWaiting>(result.AsError);
        await AssertNotTrustedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Confirm_ClosedBusiness_IsRefused(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        var domain = Setup(sutProvider, business, "example.com");
        business.Status = PartnerBusinessStatus.Closed;

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, domain.Id, _staff);

        Assert.IsType<PartnerDomainNotWaiting>(result.AsError);
        await AssertNotTrustedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Confirm_AlreadyTrusted_DoesNothing(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business)
    {
        var domain = Setup(sutProvider, business, "example.com");
        domain.SetVerifiedDate();

        var result = await sutProvider.Sut.ConfirmAsync(business.ExternalId, domain.Id, _staff);

        Assert.True(result.IsSuccess);
        await AssertNotTrustedAsync(sutProvider);
    }

    private static OrganizationDomain Setup(
        SutProvider<ConfirmPartnerDomainCommand> sutProvider, PartnerBusiness business, string name)
    {
        business.Status = PartnerBusinessStatus.Active;
        var domain = new OrganizationDomain
        {
            Id = Guid.NewGuid(),
            OrganizationId = business.OrganizationId,
            DomainName = name,
        };
        sutProvider.GetDependency<IPartnerBusinessRepository>()
            .GetByExternalIdAsync(business.ExternalId).Returns(business);
        sutProvider.GetDependency<IOrganizationDomainRepository>()
            .GetDomainsByOrganizationIdAsync(business.OrganizationId).Returns([domain]);
        sutProvider.GetDependency<IOrganizationDomainRepository>()
            .GetClaimedDomainsByDomainNameAsync(name).Returns([]);
        return domain;
    }

    private static async Task AssertNotTrustedAsync(SutProvider<ConfirmPartnerDomainCommand> sutProvider)
    {
        await sutProvider.GetDependency<IVerifyOrganizationDomainCommand>().DidNotReceiveWithAnyArgs()
            .SystemTrustOrganizationDomainAsync(default!);
        await sutProvider.GetDependency<IPartnerDomainConfirmationRepository>().DidNotReceiveWithAnyArgs()
            .CreateAsync(default!);
    }
}
