using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Auth.Utilities;
using Bit.Core.Context;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Auth.Utilities;

public class AccountLockMiddlewareTests
{
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    public async Task InvokeAsync_OnlyRefusesLockedUsers(bool hasUser, bool isLocked, bool continues)
    {
        var userId = Guid.NewGuid();
        var currentContext = Substitute.For<ICurrentContext>();
        currentContext.UserId.Returns(hasUser ? userId : null);
        var repository = Substitute.For<IAccountLockRepository>();
        repository.GetByUserIdAsync(userId).Returns(isLocked ? new AccountLock() : null);
        var httpContext = new DefaultHttpContext();
        var called = false;
        var sut = new AccountLockMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        await sut.InvokeAsync(httpContext, currentContext, repository);

        Assert.Equal(continues, called);
        Assert.Equal(continues ? 200 : 401, httpContext.Response.StatusCode);
    }
}
