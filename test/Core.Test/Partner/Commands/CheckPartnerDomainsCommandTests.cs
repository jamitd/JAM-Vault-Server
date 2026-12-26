using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.Entities;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

[SutProviderCustomize]
public class CheckPartnerDomainsCommandTests
{
    [Theory, BitAutoData]
    public async Task CheckAll_RecordFound_VerifiesTheDomainThenInvites(
        SutProvider<CheckPartnerDomainsCommand> sutProvider, PartnerBusiness business)
    {
        var domain = SetupDomain(sutProvider, business);
        sutProvider.GetDependency<IDnsResolverService>().ResolveAsync(domain.DomainName, domain.Txt).Returns(true);

        await sutProvider.Sut.CheckAllAsync();

        Received.InOrder(() =>
        {
            sutProvider.GetDependency<IVerifyOrganizationDomainCommand>().SystemVerifyOrganizationDomainAsync(domain);
            sutProvider.GetDependency<IInvitePartnerFirstOwnerCommand>().InviteIfReadyAsync(business);
        });
    }

    [Theory, BitAutoData]
    public async Task CheckAll_RecordMissing_KeepsTheDomainWithoutLoggingAFailure(
        SutProvider<CheckPartnerDomainsCommand> sutProvider, PartnerBusiness business)
    {
        var domain = SetupDomain(sutProvider, business);

        await sutProvider.Sut.CheckAllAsync();

        await sutProvider.GetDependency<IVerifyOrganizationDomainCommand>().DidNotReceiveWithAnyArgs()
            .SystemVerifyOrganizationDomainAsync(default!);
        Assert.NotNull(domain.LastCheckedDate);
        await sutProvider.GetDependency<IOrganizationDomainRepository>().Received(1).ReplaceAsync(domain);
    }

    [Theory, BitAutoData]
    public async Task CheckAll_DnsFails_CountsAsMissing(
        SutProvider<CheckPartnerDomainsCommand> sutProvider, PartnerBusiness business)
    {
        var domain = SetupDomain(sutProvider, business);
        sutProvider.GetDependency<IDnsResolverService>().ResolveAsync(domain.DomainName, domain.Txt)
            .ThrowsAsync(new InvalidOperationException());

        await sutProvider.Sut.CheckAllAsync();

        await sutProvider.GetDependency<IOrganizationDomainRepository>().Received(1).ReplaceAsync(domain);
    }

    [Theory, BitAutoData]
    public async Task CheckAll_OneBusinessFails_StillChecksTheNext(
        SutProvider<CheckPartnerDomainsCommand> sutProvider, PartnerBusiness broken, PartnerBusiness working)
    {
        SetupDomain(sutProvider, working);
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetManyWaitingForDomainAsync()
            .Returns([broken, working]);
        sutProvider.GetDependency<IOrganizationDomainRepository>()
            .GetDomainsByOrganizationIdAsync(broken.OrganizationId).ThrowsAsync(new InvalidOperationException());

        await sutProvider.Sut.CheckAllAsync();

        await sutProvider.GetDependency<IInvitePartnerFirstOwnerCommand>().Received(1).InviteIfReadyAsync(working);
    }

    private static OrganizationDomain SetupDomain(
        SutProvider<CheckPartnerDomainsCommand> sutProvider, PartnerBusiness business)
    {
        var domain = new OrganizationDomain
        {
            OrganizationId = business.OrganizationId,
            DomainName = "example.com",
            Txt = "txt",
        };
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetManyWaitingForDomainAsync().Returns([business]);
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetByExternalIdAsync(business.ExternalId).Returns(business);
        sutProvider.GetDependency<IOrganizationDomainRepository>()
            .GetDomainsByOrganizationIdAsync(business.OrganizationId).Returns([domain]);
        return domain;
    }
}
