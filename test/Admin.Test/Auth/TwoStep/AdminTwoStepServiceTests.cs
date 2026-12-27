using Bit.Admin.Auth.TwoStep;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using OtpNet;

namespace Admin.Test.Auth.TwoStep;

public class AdminTwoStepServiceTests
{
    private const string _email = "admin@example.com";

    private readonly IAdminTwoStepRepository _repository = Substitute.For<IAdminTwoStepRepository>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly AdminTwoStepService _sut;
    private AdminTwoStep? _saved;

    public AdminTwoStepServiceTests()
    {
        _repository.GetByEmailAsync(_email).Returns(_ => _saved);
        _repository.UpsertAsync(Arg.Do<AdminTwoStep>(t => _saved = t));
        _sut = new AdminTwoStepService(_repository, new EphemeralDataProtectionProvider(), _time);
    }

    [Fact]
    public async Task FinishSetUp_RightCode_SavesNothingInTheClear()
    {
        var (secret, recoveryCode) = await SetUpAsync();

        Assert.NotNull(_saved);
        Assert.DoesNotContain(secret.Replace(" ", ""), _saved.ProtectedSecret);
        Assert.DoesNotContain(recoveryCode.Replace("-", ""), _saved.RecoveryCodeHash);
        Assert.Equal(39, recoveryCode.Length);
    }

    [Fact]
    public async Task FinishSetUp_WrongCodeOrSomebodyElsesTicket_SavesNothing()
    {
        var setUp = _sut.StartSetUp(_email);
        var other = _sut.StartSetUp("other@example.com");

        Assert.Null(await _sut.FinishSetUpAsync(_email, setUp.Ticket, "000000", false));
        Assert.Null(await _sut.FinishSetUpAsync(_email, other.Ticket, GetCode(other.Secret), false));
        Assert.Null(await _sut.FinishSetUpAsync(_email, "not a ticket", "000000", false));
        Assert.Null(_saved);
    }

    [Fact]
    public async Task FinishSetUp_AlreadySetUp_NeedsRecovery()
    {
        await SetUpAsync();
        var original = _saved!.ProtectedSecret;
        var setUp = _sut.StartSetUp(_email);

        Assert.Null(await _sut.FinishSetUpAsync(_email, setUp.Ticket, GetCode(setUp.Secret), false));
        Assert.Equal(original, _saved.ProtectedSecret);

        Assert.NotNull(await _sut.FinishSetUpAsync(_email, setUp.Ticket, GetCode(setUp.Secret), true));
        Assert.NotEqual(original, _saved.ProtectedSecret);
    }

    [Fact]
    public async Task VerifyCode_EachCodeWorksOnce()
    {
        var (secret, _) = await SetUpAsync();

        Assert.Equal(TwoStepResult.Failed, await _sut.VerifyCodeAsync(_email, GetCode(secret)));

        _time.Advance(TimeSpan.FromSeconds(30));
        var code = GetCode(secret);
        Assert.Equal(TwoStepResult.Succeeded, await _sut.VerifyCodeAsync(_email, $"{code[..3]} {code[3..]}"));
        Assert.Equal(TwoStepResult.Failed, await _sut.VerifyCodeAsync(_email, code));
    }

    [Fact]
    public async Task VerifyCode_FiveWrongCodes_LocksForFifteenMinutes()
    {
        var (secret, recoveryCode) = await SetUpAsync();
        _time.Advance(TimeSpan.FromMinutes(1));

        for (var attempt = 1; attempt < AdminTwoStepService.MaximumFailedAttempts; attempt++)
        {
            Assert.Equal(TwoStepResult.Failed, await _sut.VerifyCodeAsync(_email, "wrong"));
        }

        Assert.Equal(TwoStepResult.Locked, await _sut.VerifyCodeAsync(_email, "wrong"));
        Assert.Equal(TwoStepResult.Locked, await _sut.VerifyCodeAsync(_email, GetCode(secret)));
        Assert.Equal(TwoStepResult.Locked, await _sut.VerifyRecoveryCodeAsync(_email, recoveryCode));

        _time.Advance(AdminTwoStepService.LockDuration);
        Assert.Equal(TwoStepResult.Succeeded, await _sut.VerifyCodeAsync(_email, GetCode(secret)));
    }

    [Fact]
    public async Task VerifyRecoveryCode_IgnoresCaseAndDashes()
    {
        var (_, recoveryCode) = await SetUpAsync();

        Assert.Equal(TwoStepResult.Failed, await _sut.VerifyRecoveryCodeAsync(_email, "wrong"));
        Assert.Equal(TwoStepResult.Succeeded,
            await _sut.VerifyRecoveryCodeAsync(_email, recoveryCode.Replace("-", "").ToLowerInvariant()));
    }

    [Fact]
    public async Task Verify_NotSetUp_Fails()
    {
        Assert.Equal(TwoStepResult.Failed, await _sut.VerifyCodeAsync(_email, "000000"));
        Assert.Equal(TwoStepResult.Failed, await _sut.VerifyRecoveryCodeAsync(_email, ""));
    }

    private async Task<(string Secret, string RecoveryCode)> SetUpAsync()
    {
        var setUp = _sut.StartSetUp(_email);
        var recoveryCode = await _sut.FinishSetUpAsync(_email, setUp.Ticket, GetCode(setUp.Secret), false);
        Assert.NotNull(recoveryCode);
        return (setUp.Secret, recoveryCode);
    }

    private string GetCode(string secret) =>
        new Totp(Base32Encoding.ToBytes(secret.Replace(" ", ""))).ComputeTotp(_time.GetUtcNow().UtcDateTime);
}
