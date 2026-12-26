using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Entities;
using Bit.Core.Models.Api;
using Bit.Core.Settings;

namespace Bit.Api.Auth.Models.Response;

public class MicrosoftSsoResponseModel : ResponseModel
{
    public MicrosoftSsoResponseModel(Organization organization, SsoConfig? config, GlobalSettings globalSettings)
        : base("microsoftSso")
    {
        Available = globalSettings.MicrosoftSso.IsConfigured;
        TenantId = config?.GetData().MicrosoftTenantId;
        // Settings that were saved for another kind of single sign-on do not work, so do not show them as turned on
        Enabled = config is { Enabled: true } && TenantId is not null;
        Identifier = organization.Identifier;
        ClientId = Available ? globalSettings.MicrosoftSso.ClientId : null;
        ApprovedUrl = Available ? $"{globalSettings.BaseServiceUri.Identity}/sso/Approved" : null;
    }

    /// <summary>False when this server has no app registration with Microsoft.</summary>
    public bool Available { get; }
    public bool Enabled { get; }
    public Guid? TenantId { get; }

    /// <summary>What people type when the app cannot find their organization from their email address.</summary>
    public string? Identifier { get; }

    /// <summary>JAM Vault's application ID at Microsoft, for the link where an administrator approves it.</summary>
    public string? ClientId { get; }

    /// <summary>Where Microsoft sends the administrator afterwards.</summary>
    public string? ApprovedUrl { get; }
}
