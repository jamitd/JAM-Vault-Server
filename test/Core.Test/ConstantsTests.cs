using Xunit;

namespace Bit.Core.Test;

public class ConstantsTests
{
    [Fact]
    public void BitwardenCloudDomains_OnlyContainsJamDomain()
    {
        Assert.Equal(new[] { "jamitd.co.uk" }, Constants.BitwardenCloudDomains);
    }

    /// <summary>
    /// Sign-in codes are sent to these addresses, so none may belong to anyone but JAM IT &amp; Design.
    /// </summary>
    [Fact]
    public void BitwardenMobileSsoCallbackUris_OnlyContainsJamCallbacks()
    {
        Assert.Equal(
            new[] { "jamvault://sso-callback", "https://vault.jamitd.co.uk/sso-callback" },
            Constants.BitwardenMobileSsoCallbackUris);
    }
}
