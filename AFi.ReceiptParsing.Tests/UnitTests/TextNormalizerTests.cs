using System.Globalization;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class TextNormalizerTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("Ha\u0418MeHoBaH\u0418e", "\u041d\u0410\u0418\u041c\u0415\u041d\u041e\u0412\u0410\u041d\u0418\u0415")]
    [InlineData("K\u041e\u041b-BO", "\u041a\u041e\u041b-\u0412\u041e")]
    [InlineData("\u0446\u0435\u043d\u0430 \u0441\u043e \u0441\u043a\u0438\u0434\u043a\u043e\u0439", "\u0426\u0415\u041d\u0410 \u0421\u041e \u0421\u041a\u0418\u0414\u041a\u041e\u0419")]
    [InlineData("HAC 22%", "\u041d\u0410\u0421 22%")]
    [InlineData("BURN LOVE IS", "\u0412URN L\u041eV\u0415 IS")]
    [InlineData("\u043c\u043e\u043b\u043e\u043a\u043e 3,2%", "\u041c\u041e\u041b\u041e\u041a\u041e 3,2%")]
    [InlineData("\u00df \ufb03 \u0131 \u017f", "SS FFI I S")]
    [InlineData("\u0390 \u1ff3", "\u0399\u0308\u0301 \u03a9\u0399")]
    [InlineData("\ud801\udc28", "\ud801\udc00")]
    [InlineData("  a\tB\n", "  \u0410\t\u0412\n")]
    [InlineData("\u0451 \u0439 \u01f0", "\u0401 \u0419 J\u030c")]
    [InlineData("123.45", "123.45")]
    public void NormalizeHeaderMatchesPython(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.NormalizeHeader(input));

    [Theory]
    [InlineData("", "")]
    [InlineData("HAC22%", "\u041d\u0414\u0421 22%")]
    [InlineData("\u041d\u0410\u0421 10%", "\u041d\u0414\u0421 10%")]
    [InlineData("\u041d\u0410c\t20%", "\u041d\u0414\u0421 20%")]
    [InlineData("H\u0410C\u001c22%", "\u041d\u0414\u0421 22%")]
    [InlineData("\u041d\u0414\u042122%", "\u041d\u0414\u042122%")]
    [InlineData("\u041d\u0414522%", "\u041d\u0414\u042122%")]
    [InlineData("\u041d\u0414c22%", "\u041d\u0414\u042122%")]
    [InlineData("\u041d\u0414C22%", "\u041d\u0414\u042122%")]
    [InlineData("\u041d\u0414\u0441 22%", "\u041d\u0414\u0441 22%")]
    [InlineData("\u043d\u0430\u044122%", "\u043d\u0430\u044122%")]
    [InlineData("HAC \u0431\u0435\u0437 \u0446\u0438\u0444\u0440\u044b", "HAC \u0431\u0435\u0437 \u0446\u0438\u0444\u0440\u044b")]
    [InlineData("  \u041d\u0414\u0421\t22%\n", " \u041d\u0414\u0421 22% ")]
    [InlineData("HAC\u0661\u0662%", "\u041d\u0414\u0421 \u0661\u0662%")]
    [InlineData("HAC\ud835\udfd9\ud835\udfda%", "\u041d\u0414\u0421 \ud835\udfd9\ud835\udfda%")]
    [InlineData("HAC\u00b2%", "HAC\u00b2%")]
    [InlineData("HAC0HAC1", "\u041d\u0414\u0421 0\u041d\u0414\u0421 1")]
    [InlineData("HAC\u200b22", "HAC\u200b22")]
    [InlineData("HAC\n2 \u041d\u041455", "\u041d\u0414\u0421 2 \u041d\u0414\u04215")]
    public void NormalizeVatMatchesPython(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.NormalizeVat(input));

    [Theory]
    [InlineData("", "")]
    [InlineData("1\u041e2", "102")]
    [InlineData("1O2", "102")]
    [InlineData("1o2", "102")]
    [InlineData("1\u043e2", "1\u043e2")]
    [InlineData("1\u041e\u0413", "10\u0413")]
    [InlineData("1O00\u043c\u043b", "1000\u043c\u043b")]
    [InlineData("1o\u043a\u0433", "10\u043a\u0433")]
    [InlineData("1Oml", "1Oml")]
    [InlineData("1\u041e 2", "1\u041e 2")]
    [InlineData("\u041e12", "\u041e12")]
    [InlineData("12O", "12O")]
    [InlineData("1OO2", "1OO2")]
    [InlineData("1O2O\u0413", "1020\u0413")]
    [InlineData("\u0661O\u0662", "\u06610\u0662")]
    [InlineData("\ud835\udfd9O\ud835\udfda", "\ud835\udfd90\ud835\udfda")]
    [InlineData("\u00b2O2", "\u00b2O2")]
    [InlineData("1O\u00b2\u0413", "1O\u00b2\u0413")]
    [InlineData("1O\u0413 HAC22%", "10\u0413 \u041d\u0414\u0421 22%")]
    [InlineData("LOUE IS", "LOUE IS")]
    [InlineData("1O2 \u041d\u0414522%", "102 \u041d\u0414\u042122%")]
    [InlineData("1O2O3", "10203")]
    [InlineData("1O2\u001c3", "102 3")]
    public void NormalizeOcrMatchesPython(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.NormalizeOcr(input));

    [Theory]
    [InlineData("", "")]
    [InlineData("*.,;: \t", "")]
    [InlineData("** \u041c\u041e\u041b\u041e\u041a\u041e **", "\u041c\u041e\u041b\u041e\u041a\u041e")]
    [InlineData("  \u041c\u041e\u041b\u041e\u041a\u041e  X  ", "\u041c\u041e\u041b\u041e\u041a\u041e")]
    [InlineData("\u041c\u041e\u041b\u041e\u041a\u041e\t\u0445", "\u041c\u041e\u041b\u041e\u041a\u041e")]
    [InlineData("\u041c\u041e\u041b\u041e\u041a\u041e X\n", "\u041c\u041e\u041b\u041e\u041a\u041e")]
    [InlineData("\u041c\u041e\u041b\u041e\u041a\u041e X\n\n", "\u041c\u041e\u041b\u041e\u041a\u041e X")]
    [InlineData("\u0425", "\u0425")]
    [InlineData(" \tX ", "X")]
    [InlineData("  A\u001cB\u0085C  ", "A B C")]
    [InlineData("\n*ABC*\n", "*ABC*")]
    [InlineData(" .  \u0410  \u0411 , ", "\u0410 \u0411")]
    [InlineData("MIX", "MIX")]
    [InlineData("MIX x", "MIX")]
    [InlineData("\u00a0\u041c\u041e\u041b\u041e\u041a\u041e\u00a0X\u00a0", "\u041c\u041e\u041b\u041e\u041a\u041e X")]
    [InlineData("A\u200bB", "A\u200bB")]
    [InlineData("A\r\nX", "A")]
    [InlineData("A X\r\n", "A X")]
    [InlineData("A\tX;", "A")]
    public void CleanEdgesMatchesPython(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.CleanEdges(input));

    [Fact]
    public void HeaderNormalizationIsCultureIndependent()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "ru-RU", "en-US", "tr-TR" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                Assert.Equal("I I SS НАС", TextNormalizer.NormalizeHeader("i ı ß HAC"));
            }
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
