using System.Globalization;
using System.Text;
using Akinci.UI.Localization;

namespace Akinci.UI.Services;

/// <summary>
/// Arayüzde görünen sayı, süre ve tarihleri arayüz dilinin yazımıyla üretir:
/// 4,57 MB/sn, %30,8, 20 dk 51 sn ya da 4.57 MB/s, 30.8%, 20 min 51 s.
/// Sonuç, bilgisayarın bölge ayarından etkilenmez.
/// </summary>
public static class DisplayFormat
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];
    private static readonly string[] TurkishMonths = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];
    private static readonly string[] EnglishMonths = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private static bool IsTurkish => Loc.Current == AppLanguage.Turkish;
    private static string DecimalSeparator => IsTurkish ? "," : ".";

    public static string Bytes(double bytes)
    {
        bytes = Math.Max(0, bytes);
        int unit = 0;
        while (bytes >= 1000 && unit < Units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        // Üç anlamlı basamak: canlı güncellenen sayılar yerinden oynamasın
        string format = unit == 0 || bytes >= 100 ? "F0" : bytes >= 10 ? "F1" : "F2";
        return $"{Number(bytes, format)} {Units[unit]}";
    }

    public static string Rate(double bytesPerSecond) => Bytes(bytesPerSecond) + (IsTurkish ? "/sn" : "/s");

    /// <summary>Kullanıcının seçtiği yuvarlak sınırlar için: "2 MB/sn".</summary>
    public static string RateLimit(long bytesPerSecond) =>
        bytesPerSecond <= 0
            ? Strings.SpeedLimitOff
            : Rate(bytesPerSecond).Replace($"{DecimalSeparator}00 ", " ").Replace($"{DecimalSeparator}0 ", " ");

    public static string Percent(double value)
    {
        string number = value >= 100 ? "100" : Number(Math.Floor(Math.Max(0, value) * 10) / 10, "F1");
        return IsTurkish ? $"%{number}" : $"{number}%";
    }

    public static string Duration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds > 359_999)
        {
            return "";
        }

        long total = Math.Max(1, (long)Math.Round(seconds));
        var (hour, minute, second) = IsTurkish ? ("sa", "dk", "sn") : ("h", "min", "s");
        if (total < 60) return $"{total} {second}";
        if (total < 3600) return $"{total / 60} {minute} {total % 60} {second}";
        return $"{total / 3600} {hour} {total % 3600 / 60} {minute}";
    }

    /// <summary>Bugün ise saat, dün ise "Dün", daha eskiyse gün ve ay.</summary>
    public static string FinishedAt(DateTime? time, DateTime now)
    {
        if (time is not { } value) return "";

        var local = value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
        if (local.Date == now.Date) return Time(local.ToString("HH:mm", CultureInfo.InvariantCulture));
        if (local.Date == now.Date.AddDays(-1)) return IsTurkish ? "Dün" : "Yesterday";

        string day = $"{local.Day} {(IsTurkish ? TurkishMonths : EnglishMonths)[local.Month - 1]}";
        return local.Year == now.Year ? day : $"{day} {local.Year}";
    }

    /// <summary>24 saatlik "07:30", Türkçede noktayla yazılır: 07.30.</summary>
    public static string Time(string? hoursAndMinutes) =>
        IsTurkish ? (hoursAndMinutes ?? "").Replace(':', '.') : hoursAndMinutes ?? "";

    /// <summary>ISO/iso, İ/ı ve ş/s farkı aramayı bozmasın diye metni ortak bir biçime indirger.</summary>
    public static string SearchKey(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        var decomposed = text.Replace('İ', 'i').Replace('ı', 'i').ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string Number(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture).Replace(".", DecimalSeparator);
}
