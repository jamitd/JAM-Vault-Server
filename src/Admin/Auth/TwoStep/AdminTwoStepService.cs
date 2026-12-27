using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Microsoft.AspNetCore.DataProtection;
using OtpNet;

namespace Bit.Admin.Auth.TwoStep;

public enum TwoStepResult
{
    Succeeded,
    Failed,
    Locked,
}

/// <param name="Secret">The key to type into the authenticator app when the QR code cannot be scanned.</param>
/// <param name="Uri">What the QR code holds.</param>
/// <param name="Ticket">Carries the key to <see cref="IAdminTwoStepService.FinishSetUpAsync"/>.</param>
public record TwoStepSetUp(string Secret, string Uri, string Ticket);

/// <summary>
/// The second step of signing in to the admin site: a code from an authenticator app.
/// </summary>
public interface IAdminTwoStepService
{
    Task<bool> IsSetUpAsync(string email);

    /// <summary>
    /// Makes a new key. Nothing is saved until <see cref="FinishSetUpAsync"/> proves that the app has it.
    /// </summary>
    TwoStepSetUp StartSetUp(string email);

    /// <summary>
    /// Shows the key of a set-up that has not been finished, for when the first code was wrong.
    /// </summary>
    /// <returns>Null when the ticket is not valid for this admin, or is too old.</returns>
    TwoStepSetUp? ReadSetUp(string email, string ticket);

    /// <param name="replace">
    /// True only when the admin has just used their recovery code. Otherwise an app that is already set up stays.
    /// </param>
    /// <returns>The new recovery code, or null when the code was wrong.</returns>
    Task<string?> FinishSetUpAsync(string email, string ticket, string code, bool replace);

    Task<TwoStepResult> VerifyCodeAsync(string email, string code);
    Task<TwoStepResult> VerifyRecoveryCodeAsync(string email, string recoveryCode);
}

public class AdminTwoStepService : IAdminTwoStepService
{
    public const int MaximumFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private const string _issuer = "JAM Vault Admin";
    private const int _secretBytes = 20;
    private const int _recoveryCodeBytes = 20;
    private static readonly TimeSpan _setUpLifetime = TimeSpan.FromMinutes(30);

    // Accepts the code before and the code after, for clocks that are a little wrong.
    private static readonly VerificationWindow _window = new(1, 1);

    // The admin site runs as one process, so this stops two requests from using the same code or attempt.
    private static readonly SemaphoreSlim _gate = new(1, 1);

    private readonly IAdminTwoStepRepository _repository;
    private readonly IDataProtector _secretProtector;
    private readonly ITimeLimitedDataProtector _ticketProtector;
    private readonly TimeProvider _timeProvider;

    public AdminTwoStepService(
        IAdminTwoStepRepository repository,
        IDataProtectionProvider dataProtectionProvider,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _secretProtector = dataProtectionProvider.CreateProtector("AdminTwoStepSecret");
        _ticketProtector = dataProtectionProvider.CreateProtector("AdminTwoStepSetUp").ToTimeLimitedDataProtector();
        _timeProvider = timeProvider;
    }

    private record SetUpTicket(string Email, string Secret);

    public async Task<bool> IsSetUpAsync(string email) => await _repository.GetByEmailAsync(email) is not null;

    public TwoStepSetUp StartSetUp(string email)
    {
        var secret = Base32Encoding.ToString(RandomNumberGenerator.GetBytes(_secretBytes));
        var ticket = _ticketProtector.Protect(
            JsonSerializer.Serialize(new SetUpTicket(email, secret)), _setUpLifetime);
        return CreateSetUp(email, secret, ticket);
    }

    public TwoStepSetUp? ReadSetUp(string email, string ticket)
    {
        var secret = ReadTicket(email, ticket);
        return secret is null ? null : CreateSetUp(email, secret, ticket);
    }

    public async Task<string?> FinishSetUpAsync(string email, string ticket, string code, bool replace)
    {
        var secret = ReadTicket(email, ticket);
        if (secret is null || !TryMatch(secret, code, out var step))
        {
            return null;
        }

        await _gate.WaitAsync();
        try
        {
            var existing = await _repository.GetByEmailAsync(email);
            if (existing is not null && !replace)
            {
                return null;
            }

            var recoveryCode = Base32Encoding.ToString(RandomNumberGenerator.GetBytes(_recoveryCodeBytes));
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var twoStep = existing ?? new AdminTwoStep { Email = email, CreationDate = now };
            twoStep.ProtectedSecret = _secretProtector.Protect(secret);
            twoStep.RecoveryCodeHash = Hash(recoveryCode);
            twoStep.LastUsedStep = step;
            twoStep.FailedAttempts = 0;
            twoStep.LockedUntil = null;
            twoStep.RevisionDate = now;
            await _repository.UpsertAsync(twoStep);

            return string.Join('-', recoveryCode.Chunk(4).Select(c => new string(c)));
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<TwoStepResult> VerifyCodeAsync(string email, string code) =>
        VerifyAsync(email, twoStep =>
        {
            if (!TryMatch(_secretProtector.Unprotect(twoStep.ProtectedSecret), code, out var step) ||
                step <= twoStep.LastUsedStep)
            {
                return false;
            }

            twoStep.LastUsedStep = step;
            return true;
        });

    public Task<TwoStepResult> VerifyRecoveryCodeAsync(string email, string recoveryCode) =>
        VerifyAsync(email, twoStep => CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(Normalize(recoveryCode).ToUpperInvariant())),
            Encoding.ASCII.GetBytes(twoStep.RecoveryCodeHash)));

    private async Task<TwoStepResult> VerifyAsync(string email, Func<AdminTwoStep, bool> isValid)
    {
        await _gate.WaitAsync();
        try
        {
            var twoStep = await _repository.GetByEmailAsync(email);
            if (twoStep is null)
            {
                return TwoStepResult.Failed;
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (twoStep.LockedUntil > now)
            {
                return TwoStepResult.Locked;
            }

            var valid = isValid(twoStep);
            twoStep.FailedAttempts = valid ? 0 : twoStep.FailedAttempts + 1;
            twoStep.LockedUntil = null;
            var locked = twoStep.FailedAttempts >= MaximumFailedAttempts;
            if (locked)
            {
                twoStep.FailedAttempts = 0;
                twoStep.LockedUntil = now.Add(LockDuration);
            }

            twoStep.RevisionDate = now;
            await _repository.ReplaceAsync(twoStep);
            return valid ? TwoStepResult.Succeeded : locked ? TwoStepResult.Locked : TwoStepResult.Failed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool TryMatch(string secret, string code, out long step) =>
        new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(
            _timeProvider.GetUtcNow().UtcDateTime, Normalize(code), out step, _window);

    private string? ReadTicket(string email, string ticket)
    {
        try
        {
            var content = JsonSerializer.Deserialize<SetUpTicket>(_ticketProtector.Unprotect(ticket));
            return content?.Email == email ? content.Secret : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static TwoStepSetUp CreateSetUp(string email, string secret, string ticket) =>
        new(string.Join(' ', secret.Chunk(4).Select(c => new string(c))),
            new OtpUri(OtpType.Totp, secret, email, _issuer).ToString(),
            ticket);

    private static string Normalize(string? code) =>
        string.Concat((code ?? string.Empty).Where(char.IsLetterOrDigit));

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
