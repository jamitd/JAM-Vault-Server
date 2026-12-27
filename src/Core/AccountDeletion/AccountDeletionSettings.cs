namespace Bit.Core.AccountDeletion;

/// <summary>
/// Settings for deleting accounts that are no longer used or paid for, read from
/// <c>globalSettings:accountDeletion</c>.
/// </summary>
public class AccountDeletionSettings
{
    /// <summary>While this is off, no warnings are sent and nothing is deleted.</summary>
    public bool Enabled { get; set; }
}
