using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class PythonSequenceMatcherTests
{
    [Theory]
    [InlineData("", "", 1.0, 1.0)]
    [InlineData("", "a", 0.0, 0.0)]
    [InlineData("tide", "diet", 0.25, 0.25)]
    [InlineData("diet", "tide", 0.5, 0.5)]
    [InlineData("\ud83d\ude00a", "\ud83d\ude00b", 0.5, 0.5)]
    [InlineData("\u041c\u041e\u041b\u041e\u041a\u041e", "\u041c\u041e\u041b\u041e\u0427\u041a\u041e", 0.92307692307692313, 0.92307692307692313)]
    [InlineData("baaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaab", 0.0047393364928909956, 0.99526066350710896)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaab", "baaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", 0.0047393364928909956, 0.99526066350710896)]
    [InlineData("abababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababab", "babababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababababa", 0, 0.995)]
    [InlineData("2\ud83d\ude0010c\u0411\ud801\udc00\u0412\u0411c2\ud83d\ude002\ud801\udc00a\ud801\udc002cb2cabcaa\ud83d\ude00\u0412\ud83d\ude001\u0410\u04102", "b\ud83d\ude00\u0411\ud83d\ude00\ud83d\ude002\u0413\u04110\ud83d\ude00\u0413a2c2b\u04102\u04101c\u0410c\u0411aa", 0.23728813559322035, 0.23728813559322035)]
    [InlineData("\ud83d\ude00\ud801\udc00b\u0413c\u041312a1b\u0410\u04132\ud801\udc00\u0413c", "\u0413\u0410\u0413c\ud801\udc00c\u0410\u0410\u0410\u0411\u0412\u0412b\u0412\ud801\udc00\u0413\u0413c\u0411\ud83d\ude00\u0411\ud83d\ude00bb\u0411b", 0.27906976744186046, 0.27906976744186046)]
    [InlineData("a0\u04121c\ud801\udc000\ud83d\ude00\u0412ba\u04112b1\u0412\u0412c\u04130\u0412b\u0410a\u0410\u0412b\ud801\udc00c\u0412\ud801\udc00\ud801\udc00\u0411\u041102", "b\u04112c\u0411c\u0410c\u0412a\u0413a1\ud801\udc000110a\u04122c\u04122a\u0413\u0413", 0.2857142857142857, 0.2857142857142857)]
    [InlineData("1\u0411\u0413\u0413\ud83d\ude00\ud801\udc00", "\u0411c2a\u04111\u04102\ud83d\ude00a\u0412", 0.23529411764705882, 0.23529411764705882)]
    [InlineData("0\u041302210\ud801\udc00\ud801\udc00a0\u0411a2aa\u0411a\u0410\u0410\ud83d\ude001\ud83d\ude00\ud801\udc00\u0410b\u0413b\u0413\u04102", "1aa\u0413\ud801\udc00\ud801\udc00", 0.16216216216216217, 0.16216216216216217)]
    [InlineData("2\u04110\u0413acb\u04131\u0411bb\u0413\u0413\ud801\udc002c0\ud801\udc001\u0412c0\u0413\u0411cc\u0410\u0411c\u0412\u0410c\u0410b", "2\u04120\u0413c0c\u0413\u04132\u0410ca\u0410\ud83d\ude002\ud83d\ude00\u0412\u0411\u0411c0c0\u0410\u0413\u0413b1\u0410a\ud83d\ude00\ud801\udc00\u0412\u0411\u0410c\ud83d\ude00\ud83d\ude00", 0.40540540540540543, 0.40540540540540543)]
    [InlineData("2\u0411a", "1\u0410c\u0410\u04131a0\ud83d\ude00a\u0411\u0413\u0413\ud83d\ude000\ud83d\ude00ba20aa10ca\u0411\ud801\udc00\u0410\u0410\ud801\udc00bb2", 0.10810810810810811, 0.10810810810810811)]
    [InlineData("bc\ud83d\ude00\ud83d\ude00\ud801\udc001\ud83d\ude00\ud83d\ude00c01\u0411\u0410\u0412\u04101\ud801\udc00bb", "b2c0abbb0\u0413c1cb\u0411a0cc\ud801\udc00\u0410\u0411\u0411abb1\u0410b0a1\u0411\u0411\u0412", 0.22222222222222221, 0.22222222222222221)]
    [InlineData("\u04132b0\u0410\u04120a\u0411b11\u0412\u04110\u0410\u04110\ud801\udc001\ud83d\ude00acb\ud801\udc0001", "\u04122c\ud801\udc000\u0411\u04102a2\ud83d\ude00\ud801\udc00\u0410\u0412\u0411b\u04112a\ud83d\ude002\u04120\u0411cbbc2a\ud83d\ude000", 0.3728813559322034, 0.3728813559322034)]
    [InlineData("\ud801\udc00c\u0412\u04120b1\u04130\ud83d\ude00\ud801\udc00\u0412\ud801\udc00\u0412\u0413b2b2\u041111c\u0412", "01b\ud801\udc00cb\ud83d\ude00\u0411cb\u0413ca\u0410\u0413\ud83d\ude000\u0413221a\u0410a2b\u0412\u04132ab1", 0.17857142857142858, 0.17857142857142858)]
    [InlineData("01\ud83d\ude00201\u0411a0b\ud801\udc00\u0413b\u0413b\u0411\u0412bbb\ud83d\ude000\u0412\ud801\udc00\u04132\u0413\ud801\udc00b", "b\u0413\ud801\udc00\u0413a2\ud83d\ude00c\u0412\u0412\u0411\u0412cb\u04122\u04130110\ud83d\ude00\u0412ab\u041011\u0413", 0.17241379310344829, 0.17241379310344829)]
    [InlineData("a\ud83d\ude00b\u0411", "\ud83d\ude000\u04132\u0411\u04122\ud83d\ude002\u0410\u0411\u0413a11", 0.10526315789473684, 0.10526315789473684)]
    [InlineData("12\u0413\u04130011\u0410\u041111\ud801\udc00\u0412\ud801\udc00\u0413\u0411cb0\ud801\udc00\u0410a1\ud83d\ude00", "\u0410a1\u0410\u0413b0\u0410\ud801\udc00\u0410\ud83d\ude002a1c", 0.20000000000000001, 0.20000000000000001)]
    [InlineData("1\ud801\udc00", "\u04122ac", 0.0, 0.0)]
    [InlineData("\u0412b\u0410c0b0221\u0413\u0412c\u0410\u0413\u0412\u04102\u0413bb", "00", 0.17391304347826086, 0.17391304347826086)]
    [InlineData("\u0411b\ud801\udc00\ud83d\ude00\u0410\u04132\u0412012\u0411c1\ud801\udc001\u0413\u0410\u0412b0", "\u0410\u0411a\ud83d\ude00\ud83d\ude00a\u0412\u0413\u0413\u0410\u0411c", 0.30303030303030304, 0.30303030303030304)]
    [InlineData("\ud801\udc001\u0413\u0410aa\u041301c0\u04102a1b", "\u0412\u0412a\u0412\ud801\udc001aa\u0410\ud83d\ude00\u04120\ud801\udc00b\u0410c\ud801\udc000", 0.41176470588235292, 0.41176470588235292)]
    [InlineData("\u0413bab\ud801\udc00\u0411c0\u04101\ud83d\ude00\u04131a\ud801\udc00\u04100c\u04100\u0410\ud801\udc00\u0410\ud83d\ude00\u0411b\u0413\u04110\u0413", "\ud801\udc001\u0412ab\u04111\u0412\ud801\udc002\u0412\ud83d\ude00ab\u0410\u0410c\u04110\u0413\ud83d\ude00b10c\ud801\udc00\ud83d\ude00ccc\u0413\u0412c0c\u0412\u0412\u04120", 0.20289855072463769, 0.20289855072463769)]
    [InlineData("0\u0412\ud83d\ude00c\u0413\u0410\u0411\ud83d\ude000\u0411\u04120b\u0412\u04120\u0411\ud83d\ude00\u0412\u0413\ud801\udc002\u0413a\ud801\udc00\u0411cab2\u0411\u0413\u0412\u0413", "ba0\u04131c\u0413cccc1a\u0410\u0412b\u0410a\u04112bc\ud801\udc00\u04132c0\u04112c\u0410\ud83d\ude00a\u0410aa\ud83d\ude00\ud83d\ude00", 0.27777777777777779, 0.27777777777777779)]
    [InlineData("ba1b0\u0411c\u0412\ud801\udc0000a1\u041321\u0411b\ud83d\ude00\ud83d\ude00\u04131\u0412\u0412b\ud83d\ude00aa\ud83d\ude001\u0410a\ud801\udc00\ud801\udc00\u04132\u0411c", "1\u0413\ud83d\ude00c\u0412a\ud83d\ude00a1\u04130\u0413\u0413b\u0412aa00\u041021cb02\u0413\u041220\ud801\udc00\u0413c\u0413a", 0.38356164383561642, 0.38356164383561642)]
    [InlineData("21ab\ud801\udc00b\u0412\u0413b\u0412\u0412\ud801\udc002\u0410", "\u0410\u04132\u0411a111b\u0410\ud83d\ude00\ud801\udc00\u0412\u0410\ud83d\ude002\ud83d\ude00a\u0411\u0413\ud801\udc00\u0410bababa\ud83d\ude00\u0410c2\ud801\udc0021", 0.081632653061224483, 0.081632653061224483)]
    [InlineData("12c0\u04112\u04112b\u0411\u0413\u0412bc\u0413\u0411\u0411b1\ud801\udc00b\ud801\udc00", "\u0413\ud83d\ude00\u0410\ud83d\ude00\ud83d\ude00\u04102\ud801\udc00\u04102\ud83d\ude000\ud83d\ude00\u0412b\ud801\udc00\ud83d\ude00\u0410c\u0413", 0.2857142857142857, 0.2857142857142857)]
    [InlineData("2\ud801\udc00c\u0411b0\ud83d\ude00\u0413\ud83d\ude00110\u04101cb\u0411\u04101\u0412\ud83d\ude001a\u0411", "\u0412\u041022\ud83d\ude000\u0412\u0410\u0411211ca00\ud801\udc00aa\u04121\ud801\udc00\ud83d\ude00c\ud801\udc000\u041301", 0.30188679245283018, 0.30188679245283018)]
    [InlineData("0\ud83d\ude00\u04112\ud83d\ude00b0\u0410\u0410a2c\u0410c\u0413\ud83d\ude00b\u0412\u04132\ud801\udc00\u0413", "\u0410a\ud801\udc00ac\ud83d\ude00\u0413\ud83d\ude002\ud83d\ude00c\u0411\u0413\ud83d\ude00b2b2a\u0411\ud83d\ude00b\ud83d\ude00cc21", 0.32653061224489793, 0.32653061224489793)]
    [InlineData("2\ud801\udc00\u0413c\ud83d\ude0000\ud801\udc000\ud801\udc00c\u0410c", "0\ud801\udc00\u0412a\ud83d\ude00\u0411a\u0412a021b", 0.23076923076923078, 0.23076923076923078)]
    [InlineData("\u0411a\ud801\udc00\ud801\udc001\ud83d\ude00\ud83d\ude00c\ud83d\ude00b\u0413a\ud801\udc000\u0413\u0413\u0411b\u0413b", "ca\u0413c\u0412c\u0410\u04102\ud83d\ude00c\u0413ccaa", 0.27777777777777779, 0.27777777777777779)]
    [InlineData("1\u0413\ud83d\ude00\u0412a\u0411a2\ud801\udc0001\u0410\u0412\u0411", "\u0410\u04131\u0413\ud83d\ude00\ud83d\ude00\u0411\ud83d\ude00c1bc02\u0410", 0.41379310344827586, 0.41379310344827586)]
    [InlineData("0a\ud801\udc002\u0413\ud801\udc00ca\u0410\u0412a20c\u04130cb\u04101", "\u0410\u0411\u0411\u0410\ud83d\ude002c\u0411c022a22\u0412\u0412b0", 0.25641025641025639, 0.25641025641025639)]
    [InlineData("a\ud83d\ude00b\u0411\u0411120\u0412\u0413b\u0412\ud801\udc00\ud83d\ude001c\ud801\udc00a\ud801\udc00\ud83d\ude00c\u0413\u0412", "b", 0.083333333333333329, 0.083333333333333329)]
    [InlineData("\u0410\u0412a0\u0412\ud83d\ude00a0\u0410\u04121aa\u0412\ud83d\ude00\u0411\ud83d\ude00\ud83d\ude00\u0411a\u0412\u0411c\ud83d\ude00\u0412c0aa\u0412\u0410cb", "\u04132\u0410\u0411b\ud83d\ude002a\u0411", 0.14285714285714285, 0.14285714285714285)]
    [InlineData("12b\ud801\udc00a\u0410\u0413\ud801\udc00abba\ud83d\ude00\u0413\ud83d\ude00", "b\u0412\u0413\u0410\u04100\u0413\ud801\udc00\u0410c", 0.32000000000000001, 0.32000000000000001)]
    [InlineData("b21\u04111\u0413\u0412\ud801\udc00\u0413\ud83d\ude00\u0412\ud83d\ude001b1\ud83d\ude00\ud83d\ude002", "cc\ud801\udc002b\u0410c\u0413\u0412\u0413\ud83d\ude00\u041200\u0411bc2\u0410\ud801\udc001c\u041020\ud801\udc00\u0410\u0412c0c1\ud83d\ude00aca\ud801\udc00\ud801\udc001", 0.31578947368421051, 0.31578947368421051)]
    [InlineData("\u0413\ud801\udc00\ud801\udc00\u0413\u0410\u0411\u041010\u0412ba\u04110\u0412\u0413\u04101\ud801\udc00\u04120\u0413", "\ud83d\ude00\u0413\u0411\u0411\ud83d\ude00\u0410\u0412\u04120c\u04120\ud83d\ude0011\u0413\u0410\u0411a00bc", 0.26666666666666666, 0.26666666666666666)]
    [InlineData("\u04102\ud83d\ude002cc\u0410\ud801\udc00\ud83d\ude00", "\u0410\ud801\udc00c\u04110ba\ud83d\ude00aabb\u0413\u0411\ud801\udc001221ac", 0.20000000000000001, 0.20000000000000001)]
    [InlineData("\u041101\u0413\u0413111\ud83d\ude00c\u0411\u04102\u0411\ud83d\ude00b\u0411b\ud801\udc00\u0411\ud83d\ude00c0\u0413\u0413\u0410\u0411cc0b12\u0410\u0413", "\u0410\ud83d\ude00\u0410a\u0410\u04100\ud83d\ude00\u0410\u041212\ud83d\ude00\u0411\u04132\ud801\udc0001ab0c02", 0.23333333333333334, 0.23333333333333334)]
    [InlineData("0", "\u0412\ud801\udc000a\u0413aa1\ud83d\ude00a\u0412b1\u0411\u0412\u04102a", 0.10526315789473684, 0.10526315789473684)]
    [InlineData("01\u0412\ud801\udc00\u0410\ud83d\ude00\u0411\u04100\u0410b\u0413\ud83d\ude00", "b\ud83d\ude000a0\u0410\u0411\u0413\u0410\u0411\ud83d\ude00\u0411\u0413\u0410\ud83d\ude00\u0411\u0413\u04110\u04102\u041011\u0410\u0412\u04131\ud83d\ude00", 0.38095238095238093, 0.38095238095238093)]
    [InlineData("\ud83d\ude00\u0412\u0413aa\ud801\udc00\u041020\u0413\ud83d\ude00\u0412\u0411\ud83d\ude00\u0413a\u0412bb\u0413\u04110ba\u0410\u0411", "b100\u04110\ud83d\ude00\u0412\u0410\u04120\ud801\udc00\u0412cbb1ca\ud801\udc00\u0410\u0412a1\u0412\u0413\u0413\ud83d\ude00b\u0412\u0410", 0.31578947368421051, 0.31578947368421051)]
    [InlineData("2\u0413c20b\u0412\u0410\u04122b\u0412\ud83d\ude00\u0413", "\ud801\udc00ac\u0410\u0413\u0411b\ud83d\ude00\u0412b\u04100\ud83d\ude00a\u0412a\u04121a01a\ud83d\ude00\u0411", 0.26315789473684209, 0.26315789473684209)]
    [InlineData("\u0413\ud801\udc00a\u0410\ud801\udc00\u04102\u0413\u04102\ud83d\ude00\u0412ab\u04130b\u04131\u0410a", "c\u0412c02\u0412b\u0413\u0412\u0410\ud801\udc002\u041310\u0410\u04120\u0410\u0410\u0413c\u0410\ud801\udc00\ud801\udc00\u0411bb\u0410b\ud83d\ude00c\ud801\udc00\u04110a", 0.2807017543859649, 0.2807017543859649)]
    public void RatiosMatchPython(string a, string b, double auto, double noAuto)
    {
        Assert.Equal(auto, PythonSequenceMatcher.Ratio(a, b));
        Assert.Equal(noAuto, PythonSequenceMatcher.Ratio(a, b, false));
    }

    [Fact]
    public void RankingUsesPythonCodePointOrderAndKeepsDuplicates()
    {
        Assert.Equal(new[] { "\ud83d\ude00", "\ue000", "a", "a" },
            PythonSequenceMatcher.GetCloseMatches("x", new[] { "a", "\ue000", "a", "\ud83d\ude00" }, 4, 0));
        Assert.Equal(new[] { "ab" }, PythonSequenceMatcher.GetCloseMatches("ab", new[] { "a", "ab", "abc" }, 2, 1));
        Assert.Empty(PythonSequenceMatcher.GetCloseMatches("x", Array.Empty<string>()));
    }

    [Fact]
    public void InvalidParametersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PythonSequenceMatcher.GetCloseMatches("a", new[] { "a" }, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PythonSequenceMatcher.GetCloseMatches("a", new[] { "a" }, cutoff: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => PythonSequenceMatcher.GetCloseMatches("a", new[] { "a" }, cutoff: 1.1));
    }

    [Fact]
    public void DictionariesMatchStablePython()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AddSequence(hash, ReceiptLexicon.ProtectedWords.OrderBy(s => s, StringComparer.Ordinal));
        AddSequence(hash, ReceiptLexicon.OcrFixes.OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => new[] { p.Key, p.Value }));
        AddSequence(hash, ReceiptLexicon.OcrPhraseFixes.SelectMany(p => new[] { p.Key, p.Value }));
        AddSequence(hash, ReceiptLexicon.CommonProducts);
        AddSequence(hash, ReceiptLexicon.CommonBrands);
        AddSequence(hash, ReceiptLexicon.FuzzyDictionary.OrderBy(s => s, StringComparer.Ordinal));
        Assert.Equal("93f4c7589d14addbbee626d9bae147c09bb18b5b54d75002d9c7fe2f27ab5230", Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    [Fact]
    public void DictionaryMutationsMatchPythonRanking()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var word in ReceiptLexicon.FuzzyDictionary.OrderBy(s => s, StringComparer.Ordinal))
        {
            var middle = word.Length / 2;
            foreach (var candidate in new[] { word, word[..^1], word.Insert(middle, "Х"), new string(word.Reverse().ToArray()) })
                foreach (double cutoff in new[] { 0.6, 0.8, 0.85 })
                    AddSequence(hash, PythonSequenceMatcher.GetCloseMatches(candidate, ReceiptLexicon.FuzzyDictionary, 2, cutoff));
        }
        Assert.Equal("6f3b46a82b03d9ba12baebfcf71b25cddebb391f7e76f102a2958fb15f1946a8", Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    private static void AddSequence(IncrementalHash hash, IEnumerable<string> values)
    {
        var array = values.ToArray();
        AddText(hash, array.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (string value in array) AddText(hash, value);
    }

    private static void AddText(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
}
