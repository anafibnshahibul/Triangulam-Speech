using System.Text;

namespace TriangulumSpeech.Services;

public static class TextChunker
{
    public const int DefaultMaxChunkLength = 2500;

    public static string NormalizeForSpeech(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var normalized = text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Replace("\uFB00", "ff", StringComparison.Ordinal)
            .Replace("\uFB01", "fi", StringComparison.Ordinal)
            .Replace("\uFB02", "fl", StringComparison.Ordinal)
            .Replace("\uFB03", "ffi", StringComparison.Ordinal)
            .Replace("\uFB04", "ffl", StringComparison.Ordinal)
            .Replace('\u00A0', ' ')
            .Replace("\u200B", string.Empty, StringComparison.Ordinal)
            .Replace("\uFEFF", string.Empty, StringComparison.Ordinal);

        var sb = new StringBuilder(normalized.Length);
        var consecutiveNewlines = 0;
        foreach (var ch in normalized)
        {
            if (ch == '\n')
            {
                consecutiveNewlines++;
                if (consecutiveNewlines <= 2) sb.Append('\n');
                continue;
            }
            if (char.IsControl(ch) && ch != '\t') continue;
            consecutiveNewlines = 0;
            sb.Append(ch);
        }

        return sb.ToString().Trim();
    }

    public static IReadOnlyList<string> SplitIntoChunks(string text, int maxChunkLength = DefaultMaxChunkLength)
    {
        if (maxChunkLength < 100)
            throw new ArgumentOutOfRangeException(nameof(maxChunkLength), "Chunk length must be at least 100 characters.");

        var normalized = NormalizeForSpeech(text);
        if (string.IsNullOrEmpty(normalized)) return Array.Empty<string>();
        if (normalized.Length <= maxChunkLength) return new[] { normalized };

        var chunks = new List<string>();
        var index = 0;
        while (index < normalized.Length)
        {
            var remaining = normalized.Length - index;
            if (remaining <= maxChunkLength)
            {
                var tail = normalized[index..].Trim();
                if (!string.IsNullOrEmpty(tail)) chunks.Add(tail);
                break;
            }

            var windowEnd = index + maxChunkLength;
            var splitAt = FindBestSplitPoint(normalized, index, windowEnd);
            var segment = normalized[index..splitAt].Trim();
            if (!string.IsNullOrEmpty(segment)) chunks.Add(segment);
            index = splitAt;
            while (index < normalized.Length && char.IsWhiteSpace(normalized[index])) index++;
        }

        return chunks;
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }
        return count;
    }

    private static int FindBestSplitPoint(string text, int start, int limit)
    {
        var minAcceptable = start + (limit - start) / 2;

        // 1. Paragraph break
        var paraBreak = text.LastIndexOf("\n\n", limit - 1, limit - start, StringComparison.Ordinal);
        if (paraBreak >= minAcceptable) return paraBreak;

        // 2. Line break
        var lineBreak = text.LastIndexOf('\n', limit - 1, limit - start);
        if (lineBreak >= minAcceptable) return lineBreak;

        // 3. Sentence boundary
        for (var i = limit - 1; i >= minAcceptable; i--)
        {
            var ch = text[i];
            if (ch is '.' or '!' or '?' or '।' or '。' or '！' or '？')
            {
                if (i + 1 >= text.Length || char.IsWhiteSpace(text[i + 1]))
                    return i + 1;
            }
        }

        // 4. Word boundary
        for (var i = limit - 1; i >= minAcceptable; i--)
        {
            if (char.IsWhiteSpace(text[i])) return i;
        }

        // 5. Hard boundary fallback
        return limit;
    }
}
