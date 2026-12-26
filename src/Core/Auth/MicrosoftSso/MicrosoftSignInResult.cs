using Bit.Core.Entities;

namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// Why a Microsoft account was refused. The names are part of the address of the page that explains it.
/// </summary>
public enum MicrosoftSignInError
{
    /// <summary>Microsoft did not complete the sign-in, for example because the person cancelled.</summary>
    MicrosoftFailed,
    /// <summary>The organization cannot use Sign in with Microsoft at the moment.</summary>
    NotAvailable,
    /// <summary>The account belongs to another Microsoft tenant, or is a guest in this one.</summary>
    WrongMicrosoftAccount,
    /// <summary>Nobody has an account here with the address of the Microsoft account.</summary>
    NoAccount,
    /// <summary>The account's address is not on a domain that the organization proved it owns.</summary>
    EmailNotOnVerifiedDomain,
    /// <summary>The person has not joined the organization, or an administrator suspended them.</summary>
    NotAMember,
    /// <summary>The account here is already tied to another Microsoft account.</summary>
    LinkedToAnotherMicrosoftAccount,
}

public class MicrosoftSignInResult
{
    private MicrosoftSignInResult(User? user, MicrosoftSignInError? error)
    {
        User = user;
        Error = error;
    }

    /// <summary>The user who may sign in, or null when <see cref="Error"/> has a value.</summary>
    public User? User { get; }
    public MicrosoftSignInError? Error { get; }

    public static implicit operator MicrosoftSignInResult(User user) => new(user, null);
    public static implicit operator MicrosoftSignInResult(MicrosoftSignInError error) => new(null, error);
}
