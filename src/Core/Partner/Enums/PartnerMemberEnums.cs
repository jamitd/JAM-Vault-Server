namespace Bit.Core.Partner.Enums;

public enum PartnerMemberType : byte
{
    Staff = 0,
    Student = 1,
}

public enum PartnerMemberStatus : byte
{
    Active = 0,

    /// <summary>The person has left, or will leave on a date that has been set.</summary>
    Left = 1,
}

/// <summary>How far a person has got with their work vault, as the portal is told.</summary>
public enum PartnerMemberVaultState : byte
{
    None = 0,
    WaitingForDomain = 1,
    WaitingForApproval = 2,
    Invited = 3,
    WaitingForAdmin = 4,
    Ready = 5,
    Locked = 6,
    Deleted = 7,
}

public enum PartnerFamilyVaultState : byte
{
    NotEligible = 0,
    NotClaimed = 1,
    Claimed = 2,
}

/// <summary>What will happen if an owner approves.</summary>
public enum PartnerPendingChange : byte
{
    Join = 0,
    Role = 1,
    Left = 2,
    WorkVaultOff = 3,
    Closed = 4,
    Email = 5,
    Domain = 6,
}

/// <summary>Why an owner has to approve.</summary>
public enum PartnerPendingReason : byte
{
    AdminOrOwner = 0,
    BulkLimit = 1,
    OwnerRemoval = 2,
    Closing = 3,
    NewDomain = 4,
}
