using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Entities;
using Bit.Core.Repositories;
using Bit.Identity.IdentityServer.ClientProviders;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Identity.Test.IdentityServer.ClientProviders;

[SutProviderCustomize]
public class UserClientProviderTests
{
    [Theory, BitAutoData]
    public async Task GetAsync_LockedAccount_ReturnsNull(User user, SutProvider<UserClientProvider> sutProvider)
    {
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(user.Id).Returns(user);
        sutProvider.GetDependency<IAccountLockRepository>().GetByUserIdAsync(user.Id).Returns(new AccountLock());

        Assert.Null(await sutProvider.Sut.GetAsync(user.Id.ToString()));
    }
}
