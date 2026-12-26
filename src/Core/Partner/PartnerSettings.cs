namespace Bit.Core.Partner;

/// <summary>
/// Settings for the customer portal connection, read from <c>globalSettings:partner</c>.
/// </summary>
public class PartnerSettings
{
    /// <summary>The connection does not exist, as far as a caller can tell, until this is on.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The portal server's IP addresses, separated by commas. No call is accepted while this is empty.
    /// </summary>
    public string AllowedIpAddresses { get; set; } = string.Empty;
}
