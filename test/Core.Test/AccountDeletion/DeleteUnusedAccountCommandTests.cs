using Bit.Core.AccountDeletion.Commands;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Tools.Services;
using Bit.Core.Vault.Models.Data;
using Bit.Core.Vault.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.AccountDeletion;

[SutProviderCustomize]
public class DeleteUnusedAccountCommandTests
{
    [Theory, BitAutoData]
    public async Task Delete_RemovesTheFilesAndTheAccount(SutProvider<DeleteUnusedAccountCommand> sutProvider, User user)
    {
        var withFile = new CipherDetails { Id = Guid.NewGuid(), Attachments = "{}" };
        var withoutFile = new CipherDetails { Id = Guid.NewGuid() };
        var membership = Arrange(sutProvider, user, OrganizationUserType.User);
        sutProvider.GetDependency<ICipherRepository>().GetManyByUserIdAsync(user.Id, false).Returns([withFile, withoutFile]);

        Assert.True(await sutProvider.Sut.DeleteAsync(user.Id));

        var attachments = sutProvider.GetDependency<IAttachmentStorageService>();
        await attachments.Received(1).DeleteAttachmentsForCipherAsync(withFile.Id);
        await attachments.DidNotReceive().DeleteAttachmentsForCipherAsync(withoutFile.Id);
        await sutProvider.GetDependency<ISendFileStorageService>().Received(1).DeleteFilesForUserAsync(user.Id);
        await sutProvider.GetDependency<IUserRepository>().Received(1).DeleteAsync(user);
        await sutProvider.GetDependency<IEventService>().Received(1).LogOrganizationUserEventAsync(
            membership, EventType.OrganizationUser_Deleted, EventSystemUser.ScheduledJob);
    }

    [Theory, BitAutoData]
    public async Task Delete_OnlyOwnerOfAnOrganizationWithOthers_LeavesTheAccountAlone(
        SutProvider<DeleteUnusedAccountCommand> sutProvider, User user)
    {
        Arrange(sutProvider, user, OrganizationUserType.Owner, OrganizationUserType.Admin);

        Assert.False(await sutProvider.Sut.DeleteAsync(user.Id));

        await sutProvider.GetDependency<IUserRepository>().DidNotReceiveWithAnyArgs().DeleteAsync(default!);
        await sutProvider.GetDependency<ISendFileStorageService>()
            .DidNotReceiveWithAnyArgs().DeleteFilesForUserAsync(default);
    }

    [Theory, BitAutoData]
    public async Task Delete_AnotherOwnerRemains_DeletesTheAccount(
        SutProvider<DeleteUnusedAccountCommand> sutProvider, User user)
    {
        Arrange(sutProvider, user, OrganizationUserType.Owner, OrganizationUserType.Owner);

        Assert.True(await sutProvider.Sut.DeleteAsync(user.Id));

        await sutProvider.GetDependency<IUserRepository>().Received(1).DeleteAsync(user);
        await sutProvider.GetDependency<IOrganizationDeleteCommand>().DidNotReceiveWithAnyArgs().DeleteAsync(default!);
    }

    [Theory, BitAutoData]
    public async Task Delete_NobodyElseInTheirOrganization_DeletesThatToo(
        SutProvider<DeleteUnusedAccountCommand> sutProvider, User user, Organization organization)
    {
        var membership = Arrange(sutProvider, user, OrganizationUserType.Owner);
        organization.Id = membership.OrganizationId;
        sutProvider.GetDependency<IOrganizationRepository>().GetByIdAsync(organization.Id).Returns(organization);

        Assert.True(await sutProvider.Sut.DeleteAsync(user.Id));

        await sutProvider.GetDependency<IOrganizationDeleteCommand>().Received(1).DeleteAsync(organization);
        await sutProvider.GetDependency<IUserRepository>().Received(1).DeleteAsync(user);
    }

    [Theory, BitAutoData]
    public async Task Delete_OwnerOfTheOrganizationThatIsClosing_IsNotHeldBack(
        SutProvider<DeleteUnusedAccountCommand> sutProvider, User user)
    {
        var membership = Arrange(sutProvider, user, OrganizationUserType.Owner, OrganizationUserType.User);

        Assert.True(await sutProvider.Sut.DeleteAsync(user.Id, membership.OrganizationId));

        await sutProvider.GetDependency<IUserRepository>().Received(1).DeleteAsync(user);
        await sutProvider.GetDependency<IOrganizationDeleteCommand>().DidNotReceiveWithAnyArgs().DeleteAsync(default!);
    }

    private static OrganizationUser Arrange(
        SutProvider<DeleteUnusedAccountCommand> sutProvider, User user, params OrganizationUserType[] types)
    {
        var organizationId = Guid.NewGuid();
        var members = types.Select(type => new OrganizationUser
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            Type = type,
            Status = OrganizationUserStatusType.Confirmed,
        }).ToList();
        members[0].UserId = user.Id;

        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(user.Id).Returns(user);
        sutProvider.GetDependency<ICipherRepository>().GetManyByUserIdAsync(default).ReturnsForAnyArgs([]);
        var repository = sutProvider.GetDependency<IOrganizationUserRepository>();
        repository.GetManyByUserAsync(user.Id).Returns([members[0]]);
        repository.GetManyByOrganizationAsync(organizationId, null).Returns(members);
        return members[0];
    }
}
