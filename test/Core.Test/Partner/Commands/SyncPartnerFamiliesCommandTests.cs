using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Bit.Core.Utilities;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

[SutProviderCustomize]
public class SyncPartnerFamiliesCommandTests
{
    [Theory, BitAutoData]
    public async Task Sync_EmailFails_TriesThatVaultAgainLater_AndCarriesOnWithTheOthers(
        SutProvider<SyncPartnerFamiliesCommand> sutProvider)
    {
        var claims = new[] { CreateClaim(), CreateClaim() };
        Arrange(sutProvider, claims);
        sutProvider.GetDependency<ISetPartnerFamilyTermsCommand>()
            .SetAsync(Arg.Any<PartnerFamilyClaim>(), PartnerFamilyOffer.None, Arg.Any<DateTime>())
            .Returns(new AccountPlanTerms(DateTime.UtcNow.AddDays(60), null));
        var mail = sutProvider.GetDependency<IPartnerMailService>();
        mail.SendFamilyTermsChangedAsync(default!, default, default, default, default).ReturnsForAnyArgs(
            _ => throw new InvalidOperationException(), _ => Task.CompletedTask);

        await sutProvider.Sut.SyncAsync(CreateContext(PartnerFamilyOffer.None, claims));

        var repository = sutProvider.GetDependency<IPartnerFamilyClaimRepository>();
        await repository.DidNotReceive().ReplaceAsync(claims[0]);
        await repository.Received(1).ReplaceAsync(claims[1]);
    }

    [Theory, BitAutoData]
    public async Task Sync_NothingChanged_DoesNothing(SutProvider<SyncPartnerFamiliesCommand> sutProvider)
    {
        var claims = new[] { CreateClaim() };
        Arrange(sutProvider, claims);

        await sutProvider.Sut.SyncAsync(CreateContext(PartnerFamilyOffer.Free, claims));

        await sutProvider.GetDependency<IPartnerFamilyClaimRepository>().DidNotReceiveWithAnyArgs().ReplaceAsync(default!);
        await sutProvider.GetDependency<ISetPartnerFamilyTermsCommand>()
            .DidNotReceiveWithAnyArgs().SetAsync(default!, default, default);
    }

    private static PartnerFamilyClaim CreateClaim() => new()
    {
        Id = CoreHelpers.GenerateComb(),
        PartnerMemberId = CoreHelpers.GenerateComb(),
        OrganizationId = CoreHelpers.GenerateComb(),
        ClaimedDate = DateTime.UtcNow,
        Offer = PartnerFamilyOffer.Free,
    };

    private static void Arrange(
        SutProvider<SyncPartnerFamiliesCommand> sutProvider, IEnumerable<PartnerFamilyClaim> claims) =>
        sutProvider.GetDependency<IOrganizationRepository>().GetManyByIdsAsync(default!).ReturnsForAnyArgs(
            [.. claims.Select(c => new Organization
            {
                Id = c.OrganizationId!.Value,
                Status = OrganizationStatusType.Created,
            })]);

    private static PartnerContext CreateContext(PartnerFamilyOffer offer, IEnumerable<PartnerFamilyClaim> claims) => new()
    {
        Business = new PartnerBusiness { FamilyOffer = offer },
        Organization = null,
        Members = [.. claims.Select(c => new PartnerMember { Id = c.PartnerMemberId })],
        OrganizationUsers = [],
        Domains = [],
        SharedVaults = [],
        FamilyClaims = claims.ToDictionary(c => c.PartnerMemberId),
        ReadyForStudents = false,
    };
}
