using System.Text.RegularExpressions;

namespace Akinci.Domain.ValueObjects;

/// <summary>
/// Toplu indirmeler için sayı veya harf deseni içeren URL şablonlarını (örn: http://site.com/file_[01-20].zip)
/// geçerli indirme bağlantıları listesine genişleten yardımcı sınıf.
/// </summary>
public static class BatchUrlExpander
{
    private static readonly Regex NumberRangeRegex = new(@"\[(?<start>\d+)-(?<end>\d+)\]", RegexOptions.Compiled);
    private static readonly Regex LetterRangeRegex = new(@"\[(?<start>[a-zA-Z])-(?<end>[a-zA-Z])\]", RegexOptions.Compiled);

    /// <summary>
    /// Verilen desen veya çok satırlı metni ayrıştırarak tekil URL listesi üretir.
    /// </summary>
    /// <param name="input">Desen veya çok satırlı URL listesi.</param>
    /// <param name="maxItems">Üretilebilecek maksimum bağlantı sayısı (Varsayılan: 500).</param>
    /// <returns>Genişletilmiş URL listesi.</returns>
    public static IReadOnlyList<string> Expand(string? input, int maxItems = 500)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Array.Empty<string>();
        }

        var lines = input.Split(new[] { '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = new List<string>();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var expandedForLine = ExpandSingleLine(line, maxItems - result.Count);
            foreach (var url in expandedForLine)
            {
                if (result.Count >= maxItems) break;
                if (!string.IsNullOrWhiteSpace(url))
                {
                    result.Add(url);
                }
            }

            if (result.Count >= maxItems) break;
        }

        return result;
    }

    private static List<string> ExpandSingleLine(string line, int remainingCapacity)
    {
        if (remainingCapacity <= 0) return new List<string>();

        // 1. Sayı aralığı kontrolü: [01-20] veya [1-100]
        var numMatch = NumberRangeRegex.Match(line);
        if (numMatch.Success)
        {
            string startStr = numMatch.Groups["start"].Value;
            string endStr = numMatch.Groups["end"].Value;

            if (long.TryParse(startStr, out long start) && long.TryParse(endStr, out long end))
            {
                bool isReversed = start > end;
                long count = Math.Abs(end - start) + 1;
                count = Math.Min(count, remainingCapacity);

                int padLength = Math.Max(startStr.Length, endStr.Length);
                bool shouldPad = startStr.StartsWith('0') || endStr.StartsWith('0');

                var list = new List<string>((int)count);
                long current = start;

                for (int i = 0; i < count; i++)
                {
                    string replacement = shouldPad
                        ? current.ToString($"D{padLength}")
                        : current.ToString();

                    string expandedUrl = line.Substring(0, numMatch.Index) + replacement + line.Substring(numMatch.Index + numMatch.Length);
                    list.Add(expandedUrl);

                    current = isReversed ? current - 1 : current + 1;
                }

                return list;
            }
        }

        // 2. Harf aralığı kontrolü: [a-z] veya [A-Z]
        var letterMatch = LetterRangeRegex.Match(line);
        if (letterMatch.Success)
        {
            char startChar = letterMatch.Groups["start"].Value[0];
            char endChar = letterMatch.Groups["end"].Value[0];

            bool isReversed = startChar > endChar;
            int count = Math.Abs(endChar - startChar) + 1;
            count = Math.Min(count, remainingCapacity);

            var list = new List<string>(count);
            char current = startChar;

            for (int i = 0; i < count; i++)
            {
                string expandedUrl = line.Substring(0, letterMatch.Index) + current + line.Substring(letterMatch.Index + letterMatch.Length);
                list.Add(expandedUrl);

                current = isReversed ? (char)(current - 1) : (char)(current + 1);
            }

            return list;
        }

        // Desen yoksa tek URL olarak dön
        return new List<string> { line };
    }
}
