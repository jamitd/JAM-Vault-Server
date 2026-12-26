namespace Bit.Api.Auth.Models.Request;

public class MicrosoftSsoRequestModel
{
    public bool Enabled { get; set; }

    /// <summary>
    /// The organization's own tenant in Microsoft Entra. Required to turn the feature on.
    /// </summary>
    public Guid? TenantId { get; set; }
}
