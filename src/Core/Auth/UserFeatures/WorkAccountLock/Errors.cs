using Bit.Core.AdminConsole.Utilities.v2;

namespace Bit.Core.Auth.UserFeatures.WorkAccountLock;

public record MemberNotFound() : NotFoundError("The member was not found.");
public record AccountNotClaimed()
    : BadRequestError("Only an account that the organization has claimed can be locked.");
public record LockedByAnotherOrganization() : ConflictError("The account is locked by another organization.");
public record RestoreFailed(string Message) : BadRequestError(Message);
