using System.Globalization;
using Microsoft.Extensions.Localization;

namespace PortableVoicemail.Models;

/// <summary>Formats timestamps as localized relative times ("vor 5 Min." / "5 min ago").</summary>
public static class RelativeTimeExtensions
{
    /// <summary>Returns a localized relative-time label for the given timestamp.</summary>
    public static string ToRelativeTime(this DateTime timestamp, IStringLocalizer localizer)
    {
        var delta = DateTime.Now - timestamp.ToLocalTime();
        if (delta.TotalMinutes < 1)
        {
            return localizer["Timing.JustNow"];
        }

        if (delta.TotalMinutes < 60)
        {
            return string.Format(CultureInfo.CurrentCulture, localizer["Timing.MinutesAgo"], (int)delta.TotalMinutes);
        }

        if (delta.TotalHours < 24)
        {
            return string.Format(CultureInfo.CurrentCulture, localizer["Timing.HoursAgo"], (int)delta.TotalHours);
        }

        if (delta.TotalDays < 2)
        {
            return localizer["Timing.DayAgo"];
        }

        return string.Format(CultureInfo.CurrentCulture, localizer["Timing.DaysAgo"], (int)delta.TotalDays);
    }
}
