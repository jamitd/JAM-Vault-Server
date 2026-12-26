namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// The longest values that the sign-in endpoints accept. Anything longer is refused before it is looked up or hashed.
/// </summary>
internal static class InputLimits
{
    public const int ClientId = 100;
    public const int ClientSecret = 100;
    public const int ClientAssertion = 4_000;
    public const int GrantType = 100;
    public const int Scope = 300;
    public const int UserName = 256;
    public const int Password = 100;
    public const int GrantHandle = 100;
    public const int RedirectUri = 400;

    /// <summary>
    /// The lengths that RFC 7636 allows for a code verifier and for its challenge.
    /// </summary>
    public const int CodeVerifierMinimum = 43;
    public const int CodeVerifierMaximum = 128;
}
