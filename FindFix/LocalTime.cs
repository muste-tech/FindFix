using System.Globalization;

namespace FindFix;

/// <summary>
/// Job times are stored in UTC, which is what databases and servers should use.
/// People reading the app are in Nigeria (WAT, UTC+1), so every date shown in a
/// view goes through here instead of printing the raw UTC value.
/// </summary>
public static class LocalTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(1);

    public static DateTime FromUtc(DateTime utc)
    {
        var value = utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc;
        if (value.Kind == DateTimeKind.Unspecified)
        {
            value = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
        return value.Add(Offset);
    }

    public static string Format(DateTime utc, string format = "dd MMM yyyy")
        => FromUtc(utc).ToString(format, CultureInfo.InvariantCulture);

    public static string Format(DateTime? utc, string format = "dd MMM yyyy", string fallback = "None")
        => utc.HasValue ? Format(utc.Value, format) : fallback;

    /// <summary>Short relative wording, e.g. "Today", "Yesterday", "3 Oct 2026".</summary>
    public static string Relative(DateTime utc)
    {
        var local = FromUtc(utc);
        var today = FromUtc(DateTime.UtcNow).Date;
        var days = (today - local.Date).Days;
        return days switch
        {
            0 => "Today",
            1 => "Yesterday",
            < 7 => local.ToString("dddd", CultureInfo.InvariantCulture),
            _ => local.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
        };
    }
}
