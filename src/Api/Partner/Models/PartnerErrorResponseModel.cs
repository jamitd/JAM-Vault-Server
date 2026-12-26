namespace Bit.Api.Partner.Models;

/// <summary>
/// The one shape that every error from the partner API has.
/// </summary>
public record PartnerErrorResponseModel(PartnerErrorBody Error);

public record PartnerErrorBody(string Code, string Message, string RequestId);
