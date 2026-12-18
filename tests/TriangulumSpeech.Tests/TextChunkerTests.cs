using TriangulumSpeech.Services;
using Xunit;

namespace TriangulumSpeech.Tests;

public sealed class TextChunkerTests
{
    [Fact]
    public void NormalizeForSpeech_ReplacesLigaturesAndControlChars()
    {
        var raw = "O\uFB03ce\u00A0\u200Bfile\r\n\r\n\r\n\r\nLine\u0007 two";
        var normalized = TextChunker.NormalizeForSpeech(raw);
        Assert.Equal("Office file\n\nLine two", normalized);
    }

    [Fact]
    public void SplitIntoChunks_PreservesAllWordsAcrossBoundaries()
    {
        var text = string.Join(" ", Enumerable.Range(1, 250).Select(i => $"Sentence {i} ends cleanly."));
        var chunks = TextChunker.SplitIntoChunks(text, maxChunkLength: 200);

        Assert.True(chunks.Count > 10);
        Assert.All(chunks, chunk => Assert.True(chunk.Length <= 200));
        Assert.Equal(text, string.Join(" ", chunks));
    }

    [Fact]
    public void SplitIntoChunks_HandlesBanglaSentenceDanda()
    {
        var sentence = "বাংলা পরীক্ষা বাক্য। ";
        var text = string.Concat(Enumerable.Repeat(sentence, 25)).Trim();
        var chunks = TextChunker.SplitIntoChunks(text, maxChunkLength: 120);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk => Assert.EndsWith("।", chunk));
    }

    [Fact]
    public void CountWords_HandlesWhitespaceAndPunctuation()
    {
        Assert.Equal(0, TextChunker.CountWords("   \n\t "));
        Assert.Equal(4, TextChunker.CountWords("One, two\nthree\tfour."));
    }
}

public sealed class PythonTextExtractorTests
{
    [Fact]
    public void ParseText_ReturnsUnicodeText()
    {
        Assert.Equal("Hello 世界", PythonTextExtractor.ParseText("{\"text\":\"Hello 世界\"}"));
    }

    [Fact]
    public void ParseText_RejectsMissingText()
    {
        Assert.Throws<InvalidDataException>(() => PythonTextExtractor.ParseText("{\"status\":\"ok\"}"));
    }

    [Fact]
    public void ParseText_RejectsInvalidJson()
    {
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => PythonTextExtractor.ParseText("not-json"));
    }

    [Fact]
    public void ParseText_HandlesEmptyValue() => Assert.Equal(string.Empty, PythonTextExtractor.ParseText("{\"text\":\"\"}"));

    [Fact]
    public void ParseError_ExtractsErrorMessage()
    {
        Assert.Equal("OCR failed", PythonTextExtractor.ParseError("{\"error\":\"OCR failed\"}"));
        Assert.Null(PythonTextExtractor.ParseError("not-json"));
    }

    [Theory]
    [InlineData("a.txt", true)]
    [InlineData("a.pdf", true)]
    [InlineData("a.PDF", true)]
    [InlineData("a.webp", true)]
    [InlineData("a.tiff", true)]
    [InlineData("a.docx", true)]
    [InlineData("a.doc", false)]
    [InlineData("a.exe", false)]
    public void IsSupportedFile_MatchesBackendSupport(string fileName, bool expected)
    {
        Assert.Equal(expected, PythonTextExtractor.IsSupportedFile(fileName));
    }
}
