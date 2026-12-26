namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// The paths that the sign-in service answers itself, instead of a controller.
/// </summary>
public static class SignInEndpoints
{
    public const string Configuration = "/.well-known/openid-configuration";
    public const string SigningKeys = "/.well-known/openid-configuration/jwks";
    public const string Authorize = "/connect/authorize";

    /// <summary>
    /// Where the browser returns to after the user signed in.
    /// </summary>
    public const string AuthorizeCallback = "/connect/authorize/callback";
    public const string Token = "/connect/token";

    public static readonly IReadOnlyList<PathString> All =
        [Configuration, SigningKeys, Authorize, AuthorizeCallback, Token];
}
