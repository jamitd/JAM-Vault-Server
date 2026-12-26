using System.Reflection;
using Bit.Api.Billing.Attributes;
using Bit.Api.Vault.Controllers;
using Bit.Api.Vault.Models.Request;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Queries;
using Bit.Core.Context;
using Bit.Core.Exceptions;
using Bit.Core.Vault.Entities;
using Bit.Core.Vault.Models.Data;
using Bit.Core.Vault.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Bit.Api.Test.Billing.Attributes;

public class RequiresWritableVaultAttributeTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _viewOnlyOrganizationId = Guid.NewGuid();
    private readonly Guid _writableOrganizationId = Guid.NewGuid();
    private readonly Guid _cipherId = Guid.NewGuid();
    private readonly ICurrentContext _currentContext = Substitute.For<ICurrentContext>();
    private readonly IVaultWriteAccessQuery _query = Substitute.For<IVaultWriteAccessQuery>();
    private readonly ICipherRepository _cipherRepository = Substitute.For<ICipherRepository>();

    public RequiresWritableVaultAttributeTests()
    {
        _currentContext.UserId.Returns(_userId);
        _query.IsOrganizationViewOnlyAsync(_viewOnlyOrganizationId).Returns(true);
        SetAccess(personalIsViewOnly: false);
    }

    [Theory]
    [InlineData("GET", false)]
    [InlineData("POST", true)]
    [InlineData("PUT", true)]
    [InlineData("DELETE", true)]
    public async Task ViewOnlyUser_CanOnlyRead(string method, bool refused)
    {
        SetAccess(personalIsViewOnly: true);

        await AssertAsync(refused, method);
    }

    [Fact]
    public async Task ViewOnlyUser_CanUseExemptAction()
    {
        SetAccess(personalIsViewOnly: true);

        await AssertAsync(refused: false, metadata: new AllowWhenViewOnlyAttribute());
    }

    [Fact]
    public async Task RouteOrganization_DecidesOnItsOwn()
    {
        await AssertAsync(refused: true, arguments: new() { ["orgId"] = _viewOnlyOrganizationId });
        await AssertAsync(refused: true, arguments: new() { ["organizationId"] = _viewOnlyOrganizationId.ToString() });

        SetAccess(personalIsViewOnly: true);
        await AssertAsync(refused: false, arguments: new() { ["orgId"] = _writableOrganizationId });
    }

    [Fact]
    public async Task OrganizationApiKey_ChecksItsOrganization()
    {
        _currentContext.UserId.Returns((Guid?)null);
        _currentContext.OrganizationId.Returns(_viewOnlyOrganizationId);
        await AssertAsync(refused: true);

        _currentContext.OrganizationId.Returns(_writableOrganizationId);
        await AssertAsync(refused: false);
    }

    [Fact]
    public async Task MixedUser_IsRefusedOnlyForTheViewOnlyOrganization()
    {
        foreach (var (organizationId, refused) in new[]
                 {
                     (_viewOnlyOrganizationId, true), (_writableOrganizationId, false),
                 })
        {
            var cipher = new CipherRequestModel { OrganizationId = organizationId.ToString() };
            await AssertAsync(refused, arguments: new() { ["model"] = cipher });
            await AssertAsync(refused, arguments: new() { ["model"] = new CipherCreateRequestModel { Cipher = cipher } });
            await AssertAsync(refused, arguments: new() { ["model"] = new CipherShareRequestModel { Cipher = cipher } });
        }

        await AssertAsync(refused: false, arguments: new() { ["model"] = new CipherRequestModel() });
    }

    [Fact]
    public async Task MixedUser_CipherInRoute_UsesTheStoredOrganization()
    {
        _cipherRepository.GetByIdAsync(_cipherId)
            .Returns(new Cipher { Id = _cipherId, OrganizationId = _viewOnlyOrganizationId });

        await AssertAsync(refused: true, routeId: _cipherId,
            arguments: new() { ["model"] = new CipherRequestModel { OrganizationId = null } });
    }

    [Fact]
    public async Task MixedUser_BulkIds_UseTheStoredOrganization()
    {
        _cipherRepository.GetManyByUserIdAsync(_userId, Arg.Any<bool>()).Returns([
            new CipherDetails { Id = _cipherId, OrganizationId = _viewOnlyOrganizationId },
        ]);

        await AssertAsync(refused: true, arguments: new()
        {
            ["model"] = new CipherBulkDeleteRequestModel { Ids = [_cipherId.ToString()] },
        });
        await AssertAsync(refused: false, arguments: new()
        {
            ["model"] = new CipherBulkDeleteRequestModel { Ids = [Guid.NewGuid().ToString()] },
        });
    }

    [Fact]
    public async Task OrganizationTheUserIsNotIn_IsLookedUp()
    {
        _query.GetByUserIdAsync(_userId)
            .Returns(new VaultWriteAccess(false, new HashSet<Guid>(), new HashSet<Guid>()));

        await AssertAsync(refused: true, arguments: new()
        {
            ["model"] = new CipherRequestModel { OrganizationId = _viewOnlyOrganizationId.ToString() },
        });
    }

    // A new request model for ciphers must be added to the attribute, or a mixed user could slip past it.
    [Fact]
    public async Task EveryCipherRequestModelWithAnOrganization_IsHandled()
    {
        var models = typeof(CiphersController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetParameters()).Select(p => p.ParameterType).Distinct()
            .Where(t => t.GetProperty("OrganizationId") != null)
            .ToList();
        Assert.NotEmpty(models);

        foreach (var type in models)
        {
            var model = Activator.CreateInstance(type)!;
            var property = type.GetProperty("OrganizationId")!;
            property.SetValue(model, property.PropertyType == typeof(string)
                ? _viewOnlyOrganizationId.ToString()
                : _viewOnlyOrganizationId);

            await AssertAsync(refused: true, arguments: new() { ["model"] = model });
        }
    }

    [Theory]
    [InlineData(typeof(CiphersController))]
    [InlineData(typeof(FoldersController))]
    [InlineData(typeof(SecurityTaskController))]
    [InlineData(typeof(Api.Tools.Controllers.SendsController))]
    [InlineData(typeof(Api.Tools.Controllers.ImportCiphersController))]
    [InlineData(typeof(Api.AdminConsole.Controllers.CollectionsController))]
    [InlineData(typeof(Api.AdminConsole.Controllers.GroupsController))]
    [InlineData(typeof(Api.AdminConsole.Controllers.OrganizationUsersController))]
    [InlineData(typeof(Api.AdminConsole.Controllers.OrganizationInviteLinksController))]
    [InlineData(typeof(Api.AdminConsole.Public.Controllers.CollectionsController))]
    [InlineData(typeof(Api.AdminConsole.Public.Controllers.SharedFoldersController))]
    [InlineData(typeof(Api.AdminConsole.Public.Controllers.GroupsController))]
    [InlineData(typeof(Api.AdminConsole.Public.Controllers.MembersController))]
    [InlineData(typeof(Api.AdminConsole.Public.Controllers.OrganizationController))]
    public void VaultControllers_AreProtected(Type controller)
    {
        Assert.NotNull(controller.GetCustomAttribute<RequiresWritableVaultAttribute>(inherit: true));
    }

    private void SetAccess(bool personalIsViewOnly) =>
        _query.GetByUserIdAsync(_userId).Returns(new VaultWriteAccess(
            personalIsViewOnly,
            new HashSet<Guid> { _viewOnlyOrganizationId },
            new HashSet<Guid> { _writableOrganizationId }));

    private async Task AssertAsync(bool refused, string method = "POST",
        Dictionary<string, object?>? arguments = null, Guid? routeId = null, object? metadata = null)
    {
        var services = new ServiceCollection()
            .AddSingleton(_currentContext)
            .AddSingleton(_query)
            .AddSingleton(_cipherRepository)
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        httpContext.Request.Method = method;
        var routeData = new RouteData();
        if (routeId.HasValue)
        {
            routeData.Values["id"] = routeId.Value.ToString();
        }

        var actionContext = new ActionContext(httpContext, routeData,
            new ActionDescriptor { EndpointMetadata = metadata is null ? [] : [metadata] });
        var context = new ActionExecutingContext(actionContext, [], arguments ?? [], new object());
        var called = false;
        var sut = new RequiresWritableVaultAttribute { ResolveCiphers = true };
        Task ExecuteAsync() => sut.OnActionExecutionAsync(context, () =>
        {
            called = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], new object()));
        });

        if (refused)
        {
            var exception = await Assert.ThrowsAsync<BadRequestException>(ExecuteAsync);
            Assert.Equal(RequiresWritableVaultAttribute.ErrorMessage, exception.Message);
        }
        else
        {
            await ExecuteAsync();
        }

        Assert.Equal(!refused, called);
    }
}
