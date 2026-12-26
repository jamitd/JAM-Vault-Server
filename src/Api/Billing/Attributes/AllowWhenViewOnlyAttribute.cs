namespace Bit.Api.Billing.Attributes;

/// <summary>
/// Lets an action run while the account plan is view-only. Use it for actions that only read, or that take away
/// items or access.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class AllowWhenViewOnlyAttribute : Attribute;
