using System.Globalization;

namespace Bit.Admin.Customers;

/// <summary>
/// Plans store the moment they end. The admin site shows and asks for the last day instead.
/// </summary>
public static class CustomerDates
{
    private static readonly CultureInfo _culture = CultureInfo.GetCultureInfo("en-GB");

    // Images without time zone data fall back to UTC.
    private static readonly TimeZoneInfo _london =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/London", out var zone) ? zone : TimeZoneInfo.Utc;

    public static DateTime? ToValidUntil(DateOnly? lastDay) =>
        lastDay?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public static DateOnly? ToLastDay(DateTime? validUntil) =>
        validUntil is null ? null : DateOnly.FromDateTime(validUntil.Value.AddTicks(-1));

    public static string FormatLastDay(DateTime? validUntil) =>
        ToLastDay(validUntil)?.ToString("d MMMM yyyy", _culture) ?? "No end date";

    public static string FormatDay(DateTime utc) => ToLondon(utc).ToString("d MMMM yyyy", _culture);

    public static string FormatDay(DateTime? utc) => utc is null ? "-" : FormatDay(utc.Value);

    public static string FormatWeekday(DateTime utc) => ToLondon(utc).ToString("dddd d MMMM yyyy", _culture);

    public static string FormatTime(DateTime utc, DateTime now)
    {
        var (local, today) = (ToLondon(utc), ToLondon(now).Date);
        var time = local.ToString("HH:mm", _culture);
        return local.Date == today ? $"today at {time}"
            : local.Date == today.AddDays(-1) ? $"yesterday at {time}"
            : $"{local.ToString("d MMMM yyyy", _culture)} at {time}";
    }

    private static DateTime ToLondon(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _london);
}
