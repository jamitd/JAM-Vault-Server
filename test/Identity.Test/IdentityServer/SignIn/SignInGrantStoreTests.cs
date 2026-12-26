using System.Buffers.Text;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Identity.IdentityServer.SignIn;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class SignInGrantStoreTests
{
    private const string Contents = "what OpenIddict needs";

    private readonly Dictionary<string, IGrant> _table = [];
    private readonly IGrantRepository _grantRepository = Substitute.For<IGrantRepository>();
    private readonly EphemeralDataProtectionProvider _dataProtectionProvider = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly SignInGrantStore _sut;

    public SignInGrantStoreTests()
    {
        _grantRepository.GetByKeyAsync(Arg.Any<string>())
            .Returns(call => _table.GetValueOrDefault(call.Arg<string>()));
        _grantRepository.SaveAsync(Arg.Do<IGrant>(grant => _table[grant.Key] = grant)).Returns(Task.CompletedTask);
        _sut = new SignInGrantStore(_grantRepository, _dataProtectionProvider, _timeProvider);
    }

    [Fact]
    public void CreateHandle_IsLongAndNeverTheSame()
    {
        var handles = Enumerable.Range(0, 100).Select(_ => SignInGrantStore.CreateHandle()).ToList();

        Assert.Equal(handles.Count, handles.Distinct().Count());
        Assert.All(handles, handle => Assert.Equal(32, Base64Url.DecodeFromChars(handle).Length));
    }

    [Fact]
    public async Task FindAsync_SavedGrant_ReturnsItsContents()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);

        var found = await _sut.FindAsync(saved.Type, saved.Handle);

        Assert.NotNull(found);
        Assert.Equal(Contents, found.Data);
        Assert.Equal(saved.ClientId, found.ClientId);
        Assert.Equal(saved.SubjectId, found.SubjectId);
        Assert.Equal(saved.SessionId, found.SessionId);
        Assert.Equal(saved.CreationDate, found.CreationDate);
        Assert.Equal(saved.ExpirationDate, found.ExpirationDate);
    }

    [Fact]
    public async Task SaveAsync_KeepsHandleAndContentsOutOfTheTable()
    {
        var saved = CreateGrant();

        await _sut.SaveAsync(saved);

        var row = Assert.Single(_table.Values);
        Assert.DoesNotContain(saved.Handle, row.Key);
        Assert.DoesNotContain(saved.Handle, row.Data);
        Assert.DoesNotContain(Contents, row.Data);
    }

    [Fact]
    public async Task FindAsync_RowKeySentAsHandle_ReturnsNull()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);

        Assert.Null(await _sut.FindAsync(saved.Type, _table.Keys.Single()));
    }

    [Fact]
    public async Task FindAsync_UnknownHandle_ReturnsNull()
    {
        Assert.Null(await _sut.FindAsync(SignInGrantTypes.RefreshToken, SignInGrantStore.CreateHandle()));
    }

    [Fact]
    public async Task FindAsync_AnotherType_ReturnsNull()
    {
        var code = CreateGrant() with { Type = SignInGrantTypes.AuthorizationCode };
        await _sut.SaveAsync(code);

        Assert.Null(await _sut.FindAsync(SignInGrantTypes.RefreshToken, code.Handle));
    }

    [Fact]
    public async Task FindAsync_AtExpiry_ReturnsNull()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);

        _timeProvider.Advance(TimeSpan.FromHours(1) - TimeSpan.FromSeconds(1));
        Assert.NotNull(await _sut.FindAsync(saved.Type, saved.Handle));

        _timeProvider.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(await _sut.FindAsync(saved.Type, saved.Handle));
    }

    [Fact]
    public async Task FindAsync_RowWithoutExpiry_ReturnsNull()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);
        ((Grant)_table.Values.Single()).ExpirationDate = null;

        Assert.Null(await _sut.FindAsync(saved.Type, saved.Handle));
    }

    [Fact]
    public async Task FindAsync_ContentsMovedFromAnotherGrant_ReturnsNull()
    {
        var mine = CreateGrant();
        var victims = CreateGrant();
        await _sut.SaveAsync(mine);
        var myRow = (Grant)_table.Values.Single();
        await _sut.SaveAsync(victims);
        myRow.Data = _table.Values.Single(row => row.Key != myRow.Key).Data;

        Assert.Null(await _sut.FindAsync(mine.Type, mine.Handle));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not encrypted")]
    [InlineData("{\"Payload\":\"from an older sign-in service\"}")]
    public async Task FindAsync_ContentsNotWrittenByThisService_ReturnsNull(string data)
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);
        ((Grant)_table.Values.Single()).Data = data;

        Assert.Null(await _sut.FindAsync(saved.Type, saved.Handle));
    }

    [Fact]
    public async Task FindAsync_EncryptedWithAKeyThatIsGone_ReturnsNull()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);
        var sut = new SignInGrantStore(_grantRepository, new EphemeralDataProtectionProvider(), _timeProvider);

        Assert.Null(await sut.FindAsync(saved.Type, saved.Handle));
    }

    [Fact]
    public async Task SaveAsync_SameHandle_ReplacesTheGrant()
    {
        var saved = CreateGrant();
        await _sut.SaveAsync(saved);

        await _sut.SaveAsync(saved with { Contents = "newer" });

        Assert.Single(_table);
        Assert.Equal("newer", (await _sut.FindAsync(saved.Type, saved.Handle))?.Data);
    }

    private SignInGrant CreateGrant()
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        return new SignInGrant(SignInGrantTypes.RefreshToken, SignInGrantStore.CreateHandle(), "web",
            Guid.NewGuid().ToString(), "session", now, now.AddHours(1), Contents);
    }
}
