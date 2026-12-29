namespace Akinci.Domain.ValueObjects;

/// <summary>
/// Sunucudan, bağlantıdan veya tarayıcıdan gelen dosya adını tek ve güvenli bir ada indirger.
/// Dizin bölümleri atılır; böylece "../" veya tam yol içeren bir ad indirme klasörünün dışına yazamaz.
/// </summary>
public static class SafeFileName
{
    public const string Fallback = "download.bin";

    private const int MaxLength = 200;

    // Windows kuralları her platformda uygulanır; ':' ayrıca NTFS alternatif veri akışlarını engeller.
    private const string InvalidCharacters = "<>:\"|?*";

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string Sanitize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Fallback;
        }

        var lastSegment = name.Trim().Split('/', '\\')[^1];
        var cleaned = new string(lastSegment
            .Where(c => !char.IsControl(c) && !IsBidiControl(c))
            .Select(c => InvalidCharacters.Contains(c) ? '_' : c)
            .ToArray());

        // Windows sondaki nokta ve boşlukları yok sayar; "." ve ".." da burada elenir
        cleaned = cleaned.Trim().TrimEnd('.', ' ');
        if (cleaned.Length == 0)
        {
            return Fallback;
        }

        if (ReservedNames.Contains(cleaned.Split('.')[0].TrimEnd()))
        {
            cleaned = "_" + cleaned;
        }

        if (cleaned.Length > MaxLength)
        {
            var extension = Path.GetExtension(cleaned);
            if (extension.Length > 20)
            {
                extension = "";
            }

            cleaned = cleaned[..(MaxLength - extension.Length)].TrimEnd('.', ' ') + extension;
        }

        return cleaned;
    }

    /// <summary>Metin yönünü değiştiren karakterler uzantıyı gizleyebilir ("fdp.exe" → "exe.pdf" görünür).</summary>
    private static bool IsBidiControl(char c) => c is (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');
}
