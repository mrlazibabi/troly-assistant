
using System.Globalization;

namespace TroLy.Core.Reminders;

public static class ReminderTimeParser
{
    private const int MaxRelativeMinutes = 7 * 24 * 60; // 1 tuần
    private static readonly string[] TimeFormats = ["H:mm", "H'h'mm", "H'h'"];

    public static bool TryParse(string input, DateTimeOffset now, TimeZoneInfo zone,
        out DateTimeOffset dueAt, out string text)
    {
        dueAt = default;
        text = "";

        var parts = input.Split(' ', 2,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length < 2)
            return false;

        var first = parts[0].ToLowerInvariant();
        var rest = parts[1];

        // "30p": sau 30 phút
        if (first.EndsWith('p') && int.TryParse(first[..^1], out var minutes)
            && minutes > 0 && minutes <= MaxRelativeMinutes)
        {
            dueAt = now.AddMinutes(minutes);
            text = rest;
            return true;
        }

        var today = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(now, zone).DateTime);

        // "15:30", "7h30", "9h": hôm nay; nếu giờ đó đã qua thì ngày mai
        if (TryParseTime(first, out var time))
        {
            var due = ToUtc(today, time, zone);
            dueAt = due > now ? due : ToUtc(today.AddDays(1), time, zone);
            text = rest;
            return true;
        }

        // "25/12 9h sinh nhật"
        if (DateOnly.TryParseExact(
            $"{first}/2000",
            "d/M/yyyy",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date))
        {
            var dateParts = rest.Split(' ', 2,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (dateParts.Length < 2)
                return false;

            if (!TryParseTime(dateParts[0].ToLowerInvariant(), out var dateTime))
                return false;

            // Tìm năm gần nhất có ngày hợp lệ và nằm trong tương lai
            for (var year = today.Year; year <= today.Year + 8; year++)
            {
                if (date.Day > DateTime.DaysInMonth(year, date.Month))
                    continue;

                var due = ToUtc(
                    new DateOnly(year, date.Month, date.Day),
                    dateTime,
                    zone);

                if (due > now)
                {
                    dueAt = due;
                    text = dateParts[1];
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryParseTime(string token, out TimeOnly time) =>
        TimeOnly.TryParseExact(
            token,
            TimeFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out time);

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
