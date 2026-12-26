namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// Decides which user a Microsoft account may sign in as, and remembers the match on the first sign-in.
/// </summary>
public interface IMicrosoftSignInCommand
{
    /// <param name="identity">Who Microsoft says signed in.</param>
    /// <param name="organizationId">The organization that the sign-in was started for.</param>
    Task<MicrosoftSignInResult> SignInAsync(MicrosoftIdentity identity, Guid organizationId);
}
