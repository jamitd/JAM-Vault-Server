using System.Text.RegularExpressions;

namespace Bit.Api.Partner.Models;

/// <summary>
/// The IDs that the portal gives to its own records.
/// </summary>
public static partial class PartnerId
{
    public const string Pattern = @"\A[A-Za-z0-9_-]{1,64}\z";

    public static bool IsValid(string id) => IdRegex().IsMatch(id);

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex IdRegex();
}
