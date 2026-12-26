namespace Bit.Core.Partner.Enums;

public enum PartnerVaultState : byte
{
    /// <summary>The business has no shared vault, because it has no seats.</summary>
    None = 0,
    WaitingForOwner = 1,
    Ready = 2,
    ViewOnly = 3,
    Deleted = 4,

    /// <summary>The first owner cannot be invited until their email domain is verified.</summary>
    WaitingForDomain = 5,
}
