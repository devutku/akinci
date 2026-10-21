using Akinci.Domain.Exceptions;

namespace Akinci.Domain.ValueObjects;

/// <summary>
/// İndirme zamanlayıcısının başlangıç ve bitiş saatlerini (SS:dd) temsil eden değer nesnesi.
/// </summary>
public sealed record TimeSchedule
{
    public string StartTime { get; }
    public string StopTime { get; }
    public int StartMinute { get; }
    public int StopMinute { get; }
    public bool StopDownloadsOnTime { get; }

    private TimeSchedule(string startTime, string stopTime, int startMinute, int stopMinute, bool stopDownloadsOnTime)
    {
        StartTime = startTime;
        StopTime = stopTime;
        StartMinute = startMinute;
        StopMinute = stopMinute;
        StopDownloadsOnTime = stopDownloadsOnTime;
    }

    public static TimeSchedule Create(string startTime, string stopTime, bool stopDownloadsOnTime = true)
    {
        if (!TryParseTime(startTime, out int startMinute))
        {
            throw new DomainException($"Geçersiz başlangıç saati formatı: '{startTime}'. Beklenen biçim: 'SS:dd' (00:00 - 23:59).");
        }

        if (!TryParseTime(stopTime, out int stopMinute))
        {
            throw new DomainException($"Geçersiz bitiş saati formatı: '{stopTime}'. Beklenen biçim: 'SS:dd' (00:00 - 23:59).");
        }

        return new TimeSchedule(startTime.Trim(), stopTime.Trim(), startMinute, stopMinute, stopDownloadsOnTime);
    }

    public bool IsInStartMinute(DateTime time)
    {
        int minute = time.Hour * 60 + time.Minute;
        return minute == StartMinute;
    }

    public bool IsInStopMinute(DateTime time)
    {
        int minute = time.Hour * 60 + time.Minute;
        return minute == StopMinute;
    }

    public static bool TryParseTime(string? timeStr, out int totalMinutes)
    {
        totalMinutes = 0;
        if (string.IsNullOrWhiteSpace(timeStr)) return false;

        var parts = timeStr.Trim().Split(':');
        if (parts.Length != 2) return false;

        if (int.TryParse(parts[0], out int hours) && int.TryParse(parts[1], out int minutes))
        {
            if (hours is >= 0 and <= 23 && minutes is >= 0 and <= 59)
            {
                totalMinutes = hours * 60 + minutes;
                return true;
            }
        }

        return false;
    }
}
