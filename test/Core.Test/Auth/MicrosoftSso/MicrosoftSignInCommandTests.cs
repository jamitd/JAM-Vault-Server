using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Auth.MicrosoftSso;

public class MicrosoftSignInCommandTests
{
    private readonly IMicrosoftSsoOrganizationQuery _organizationQuery = Substitute.For<IMicrosoftSsoOrganizationQuery>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ISsoUserRepository _ssoUserRepository = Substitute.For<ISsoUserRepository>();
    private readonly IOrganizationUserRepository _organizationUserRepository = Substitute.For<IOrganizationUserRepository>();
    private readonly IOrganizationDomainRepository _organizationDomainRepository =
        Substitute.For<IOrganizationDomainRepository>();
    private readonly IEventService _eventService = Substitute.For<IEventService>();
    private readonly MicrosoftSignInCommand _sut;

    private readonly Organization _organization = new() { Id = Guid.NewGuid() };
    private readonly User _user = new() { Id = Guid.NewGuid(), Email = "alice@acme.example" };
    private readonly OrganizationUser _member = new() { Status = OrganizationUserStatusType.Confirmed };
    private readonly MicrosoftIdentity _identity =
        new(Guid.NewGuid(), Guid.NewGuid(), true, ["alice@acme.example"]);

    public MicrosoftSignInCommandTests()
    {
        _sut = new MicrosoftSignInCommand(_organizationQuery, _userRepository, _ssoUserRepository,
            _organizationUserRepository, _organizationDomainRepository, _eventService);

        _organizationQuery.GetByIdAsync(_organization.Id)
            .Returns(new MicrosoftSsoOrganization(_organization, _identity.TenantId));
        _userRepository.GetByEmailAsync(_user.Email).Returns(_user);
        _organizationUserRepository.GetByOrganizationAsync(_organization.Id, _user.Id).Returns(_member);
        SetVerifiedDomains("acme.example");
    }

    [Theory]
    [InlineData(OrganizationUserStatusType.Accepted)]
    [InlineData(OrganizationUserStatusType.Confirmed)]
    public async Task SignInAsync_FirstTime_LinksAndLogs(OrganizationUserStatusType status)
    {
        _member.Status = status;

        var result = await _sut.SignInAsync(_identity, _organization.Id);

        Assert.Same(_user, result.User);
        Assert.Null(result.Error);
        await _ssoUserRepository.Received(1).CreateAsync(Arg.Is<SsoUser>(s => s.UserId == _user.Id &&
            s.OrganizationId == _organization.Id && s.ExternalId == $"{_identity.TenantId}.{_identity.ObjectId}"));
        await _eventService.Received(1)
            .LogOrganizationUserEventAsync(_member, EventType.OrganizationUser_FirstSsoLogin);
    }

    [Fact]
    public async Task SignInAsync_Linked_IgnoresEmailFromMicrosoft()
    {
        SetLinkedUser();
        var renamed = _identity with { VerifiedEmails = ["bob@acme.example"] };
        _userRepository.GetByEmailAsync("bob@acme.example").Returns(new User { Id = Guid.NewGuid() });

        var result = await _sut.SignInAsync(renamed, _organization.Id);

        Assert.Same(_user, result.User);
        await _ssoUserRepository.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task SignInAsync_FirstAddressUnknown_UsesTheNext()
    {
        var identity = _identity with { VerifiedEmails = ["alice@acme.onmicrosoft.example", _user.Email] };

        Assert.Same(_user, (await _sut.SignInAsync(identity, _organization.Id)).User);
    }

    [Fact]
    public async Task SignInAsync_NotAvailableForOrganization_Refuses()
    {
        _organizationQuery.GetByIdAsync(_organization.Id).Returns((MicrosoftSsoOrganization?)null);

        await AssertRefusedAsync(_identity, MicrosoftSignInError.NotAvailable);
    }

    [Fact]
    public async Task SignInAsync_OtherTenant_RefusesEvenWhenLinked()
    {
        SetLinkedUser();
        var identity = _identity with { TenantId = Guid.NewGuid() };
        _userRepository.GetBySsoUserAsync(identity.ExternalId, _organization.Id).Returns(_user);

        await AssertRefusedAsync(identity, MicrosoftSignInError.WrongMicrosoftAccount);
    }

    [Fact]
    public async Task SignInAsync_Guest_Refuses() =>
        await AssertRefusedAsync(_identity with { IsMember = false }, MicrosoftSignInError.WrongMicrosoftAccount);

    [Fact]
    public async Task SignInAsync_NoVerifiedAddress_Refuses() =>
        await AssertRefusedAsync(_identity with { VerifiedEmails = [] }, MicrosoftSignInError.NoAccount);

    /// <summary>
    /// The attack this guards against: a business sets up its own tenant with an account that has a stranger's address.
    /// </summary>
    [Theory]
    [InlineData(false, "other.example")]
    [InlineData(true, "other.example")]
    [InlineData(false, "example")]
    [InlineData(false, "sub.acme.example")]
    [InlineData(false, null)]
    public async Task SignInAsync_UserNotOnVerifiedDomain_Refuses(bool linked, string? domain)
    {
        SetVerifiedDomains(domain is null ? [] : [domain]);
        if (linked)
        {
            SetLinkedUser();
        }

        await AssertRefusedAsync(_identity, MicrosoftSignInError.EmailNotOnVerifiedDomain);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, OrganizationUserStatusType.Invited)]
    [InlineData(false, OrganizationUserStatusType.Revoked)]
    [InlineData(true, null)]
    [InlineData(true, OrganizationUserStatusType.Revoked)]
    public async Task SignInAsync_NotActiveMember_Refuses(bool linked, OrganizationUserStatusType? status)
    {
        if (linked)
        {
            SetLinkedUser();
        }
        _organizationUserRepository.GetByOrganizationAsync(_organization.Id, _user.Id)
            .Returns(status is { } value ? new OrganizationUser { Status = value } : null);

        await AssertRefusedAsync(_identity, MicrosoftSignInError.NotAMember);
    }

    [Fact]
    public async Task SignInAsync_AddressGivenToNewPerson_Refuses()
    {
        _ssoUserRepository.GetByUserIdOrganizationIdAsync(_organization.Id, _user.Id)
            .Returns(new SsoUser { UserId = _user.Id, ExternalId = "the-leaver" });

        await AssertRefusedAsync(_identity, MicrosoftSignInError.LinkedToAnotherMicrosoftAccount);
    }

    private async Task AssertRefusedAsync(MicrosoftIdentity identity, MicrosoftSignInError error)
    {
        var result = await _sut.SignInAsync(identity, _organization.Id);

        Assert.Null(result.User);
        Assert.Equal(error, result.Error);
        await _ssoUserRepository.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    private void SetLinkedUser() =>
        _userRepository.GetBySsoUserAsync(_identity.ExternalId, _organization.Id).Returns(_user);

    private void SetVerifiedDomains(params string[] domains) =>
        _organizationDomainRepository
            .GetVerifiedDomainsByOrganizationIdsAsync(Arg.Is<IEnumerable<Guid>>(ids => ids.Single() == _organization.Id))
            .Returns(domains.Select(domain => new OrganizationDomain { DomainName = domain }));
}
