using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Api.Partner.Models;

/// <summary>
/// Writes <c>HalfPrice</c> as <c>half_price</c>, and refuses numbers.
/// </summary>
public class PartnerEnumConverter<TEnum>()
    : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)
    where TEnum : struct, Enum;
