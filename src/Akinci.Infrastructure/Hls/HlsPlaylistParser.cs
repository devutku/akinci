using System.Globalization;
using System.Text.RegularExpressions;

namespace Akinci.Infrastructure.Hls;

/// <summary>
/// HLS (.m3u8) Master ve Media oynatma listelerini ayrıştıran yüksek performanslı parser.
/// </summary>
public static class HlsPlaylistParser
{
    private static readonly Regex BandwidthRegex = new(@"BANDWIDTH=(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ResolutionRegex = new(@"RESOLUTION=(\d+x\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex AttributeRegex = new(@"([A-Z0-9-]+)=(""[^""]*""|[^,]*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static HlsPlaylist Parse(string m3u8Content, Uri baseUri)
    {
        if (string.IsNullOrWhiteSpace(m3u8Content))
        {
            return new HlsPlaylist(false, Array.Empty<HlsVariant>(), Array.Empty<HlsSegment>(), true, 0);
        }

        var lines = m3u8Content
            .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();

        bool isMaster = lines.Any(l => l.StartsWith("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase));

        if (isMaster)
        {
            return ParseMasterPlaylist(lines, baseUri);
        }

        return ParseMediaPlaylist(lines, baseUri);
    }

    private static HlsPlaylist ParseMasterPlaylist(List<string> lines, Uri baseUri)
    {
        var variants = new List<HlsVariant>();

        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.StartsWith("#EXT-X-STREAM-INF:", StringComparison.OrdinalIgnoreCase))
            {
                int bandwidth = 0;
                string? resolution = null;

                var bwMatch = BandwidthRegex.Match(line);
                if (bwMatch.Success && int.TryParse(bwMatch.Groups[1].Value, out var bw))
                {
                    bandwidth = bw;
                }

                var resMatch = ResolutionRegex.Match(line);
                if (resMatch.Success)
                {
                    resolution = resMatch.Groups[1].Value;
                }

                // Bir sonraki satır varyantın URL'idir
                if (i + 1 < lines.Count && !lines[i + 1].StartsWith("#"))
                {
                    var variantUrl = ResolveUrl(lines[i + 1], baseUri);
                    variants.Add(new HlsVariant(bandwidth, resolution, variantUrl));
                    i++;
                }
            }
        }

        // En yüksek çözünürlük / bant genişliğine göre sırala
        var sortedVariants = variants.OrderByDescending(v => v.Bandwidth).ToList();

        return new HlsPlaylist(
            IsMaster: true,
            Variants: sortedVariants,
            Segments: Array.Empty<HlsSegment>(),
            HasEndList: false,
            TargetDuration: 0);
    }

    private static HlsPlaylist ParseMediaPlaylist(List<string> lines, Uri baseUri)
    {
        var segments = new List<HlsSegment>();
        bool hasEndList = false;
        bool hasMediaSequence = false;
        double targetDuration = 0;
        long firstSequence = 0;

        // Bir sonraki segment adresine uygulanacak durum. #EXTINF ile adres arasında başka etiketler bulunabilir.
        double? duration = null;
        HlsKey? key = null;
        HlsInitSection? initSection = null;
        (long Length, long? Offset)? pendingRange = null;
        string? previousUrl = null;
        long previousRangeEnd = 0;

        foreach (var line in lines)
        {
            if (!line.StartsWith('#'))
            {
                if (duration == null)
                {
                    continue;
                }

                var url = ResolveUrl(line, baseUri);
                HlsByteRange? byteRange = null;
                if (pendingRange is { } range)
                {
                    // Başlangıç verilmemişse aynı kaynağın önceki aralığının bittiği yerden devam eder
                    var offset = range.Offset ?? (url == previousUrl ? previousRangeEnd : 0);
                    byteRange = new HlsByteRange(offset, range.Length);
                    previousRangeEnd = offset + range.Length;
                }

                segments.Add(new HlsSegment(
                    segments.Count, duration.Value, url, firstSequence + segments.Count, key, byteRange, initSection));
                previousUrl = url;
                duration = null;
                pendingRange = null;
            }
            else if (TryGetValue(line, "#EXT-X-ENDLIST", out _))
            {
                hasEndList = true;
            }
            else if (TryGetValue(line, "#EXT-X-TARGETDURATION:", out var target))
            {
                targetDuration = ParseSeconds(target) ?? targetDuration;
            }
            else if (TryGetValue(line, "#EXT-X-MEDIA-SEQUENCE:", out var sequence))
            {
                hasMediaSequence = long.TryParse(sequence, NumberStyles.None, CultureInfo.InvariantCulture, out firstSequence);
            }
            else if (TryGetValue(line, "#EXTINF:", out var info))
            {
                duration = ParseSeconds(info.Split(',')[0]) ?? (targetDuration > 0 ? targetDuration : 4.0);
            }
            else if (TryGetValue(line, "#EXT-X-BYTERANGE:", out var rangeText))
            {
                pendingRange = ParseByteRange(rangeText);
            }
            else if (TryGetValue(line, "#EXT-X-KEY:", out var keyText))
            {
                key = ParseKey(keyText, baseUri);
            }
            else if (TryGetValue(line, "#EXT-X-MAP:", out var mapText))
            {
                var attributes = ParseAttributes(mapText);
                if (attributes.TryGetValue("URI", out var mapUri))
                {
                    var mapRange = attributes.TryGetValue("BYTERANGE", out var r) ? ParseByteRange(r) : null;
                    initSection = new HlsInitSection(
                        ResolveUrl(mapUri, baseUri),
                        mapRange is { } m ? new HlsByteRange(m.Offset ?? 0, m.Length) : null,
                        key);
                }
            }
        }

        return new HlsPlaylist(
            IsMaster: false,
            Variants: Array.Empty<HlsVariant>(),
            Segments: segments,
            HasEndList: hasEndList,
            TargetDuration: targetDuration,
            HasMediaSequence: hasMediaSequence);
    }

    private static bool TryGetValue(string line, string tag, out string value)
    {
        bool matches = line.StartsWith(tag, StringComparison.OrdinalIgnoreCase);
        value = matches ? line[tag.Length..].Trim() : "";
        return matches;
    }

    private static double? ParseSeconds(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var seconds) ? seconds : null;

    /// <summary>"uzunluk[@başlangıç]" biçimini çözer.</summary>
    private static (long Length, long? Offset)? ParseByteRange(string text)
    {
        var parts = text.Split('@');
        if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var length) || length <= 0)
        {
            return null;
        }

        return parts.Length > 1 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var offset)
            ? (length, offset)
            : (length, null);
    }

    private static HlsKey? ParseKey(string text, Uri baseUri)
    {
        var attributes = ParseAttributes(text);
        var method = attributes.GetValueOrDefault("METHOD", "NONE");
        if (method.Equals("NONE", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // "identity" dışındaki anahtar biçimleri DRM sistemlerine aittir; anahtar düz olarak indirilemez
        if (attributes.TryGetValue("KEYFORMAT", out var format) && !format.Equals("identity", StringComparison.OrdinalIgnoreCase))
        {
            return new HlsKey("DRM", null, null);
        }

        byte[]? iv = null;
        if (attributes.TryGetValue("IV", out var ivText) && ivText.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && ivText.Length <= 34)
        {
            iv = Convert.FromHexString(ivText[2..].PadLeft(32, '0'));
        }

        return new HlsKey(
            method.ToUpperInvariant(),
            attributes.TryGetValue("URI", out var uri) ? ResolveUrl(uri, baseUri) : null,
            iv);
    }

    private static Dictionary<string, string> ParseAttributes(string text)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in AttributeRegex.Matches(text))
        {
            attributes[match.Groups[1].Value] = match.Groups[2].Value.Trim('"');
        }
        return attributes;
    }

    private static string ResolveUrl(string pathOrUrl, Uri baseUri)
    {
        if (Uri.IsWellFormedUriString(pathOrUrl, UriKind.Absolute))
        {
            return pathOrUrl;
        }

        if (Uri.TryCreate(baseUri, pathOrUrl, out var combined))
        {
            return combined.AbsoluteUri;
        }

        return pathOrUrl;
    }
}
