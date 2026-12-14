using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class PythonNumericTests
{
    private static void EqualBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));

    [Theory]
    [InlineData(2.675, 2, 2.67)]
    [InlineData(1.005, 2, 1.0)]
    [InlineData(2.625, 2, 2.62)]
    [InlineData(2.635, 2, 2.63)]
    [InlineData(-2.675, 2, -2.67)]
    [InlineData(-0.005, 2, -0.01)]
    [InlineData(2.5, 0, 2.0)]
    [InlineData(3.5, 0, 4.0)]
    [InlineData(125.0, -1, 120.0)]
    [InlineData(135.0, -1, 140.0)]
    [InlineData(0.30000000000000004, 2, 0.3)]
    [InlineData(1.2345678901234567, 15, 1.234567890123457)]
    [InlineData(1.2345678901234567, 16, 1.2345678901234567)]
    public void FloatRoundMatchesPython(double value, int digits, double expected) =>
        EqualBits(expected, PythonNumeric.RoundFloat(value, digits));

    [Fact]
    public void FloatRoundPreservesNegativeZero()
    {
        double negativeZero = BitConverter.Int64BitsToDouble(long.MinValue);
        EqualBits(negativeZero, PythonNumeric.RoundFloat(-0.004, 2));
        EqualBits(negativeZero, PythonNumeric.RoundFloat(-1e-300, 2));
        EqualBits(negativeZero, PythonNumeric.RoundFloat(negativeZero, 2));
        EqualBits(0.0, PythonNumeric.RoundFloat(0.004, 2));
    }

    [Fact]
    public void FloatRoundHandlesBinary64Boundaries()
    {
        EqualBits(0.0, PythonNumeric.RoundFloat(double.Epsilon, 323));
        EqualBits(double.Epsilon, PythonNumeric.RoundFloat(double.Epsilon, 324));
        EqualBits(double.MaxValue, PythonNumeric.RoundFloat(double.MaxValue, 2));
        EqualBits(0.0, PythonNumeric.RoundFloat(1e308, -309));
        Assert.Throws<OverflowException>(() => PythonNumeric.RoundFloat(double.MaxValue, -308));
        Assert.Throws<OverflowException>(() => PythonNumeric.RoundFloat(-double.MaxValue, -308));
    }

    [Fact]
    public void FloatRoundWithDigitsPreservesNonFiniteValues()
    {
        Assert.True(double.IsNaN(PythonNumeric.RoundFloat(double.NaN, 2)));
        Assert.Equal(double.PositiveInfinity, PythonNumeric.RoundFloat(double.PositiveInfinity, 2));
        Assert.Equal(double.NegativeInfinity, PythonNumeric.RoundFloat(double.NegativeInfinity, 2));
    }

    [Fact]
    public void FloatRoundMatches4239SyntheticPythonCases()
    {
        // SHA-256 по little-endian binary64 ответам CPython 3.13.5.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bytes = stackalloc byte[8];
        int count = 0;
        int[] digits = [-2, -1, 0, 1, 2, 3, 6, 15, 22];
        for (int i = -4000; i <= 4000; i += 17)
        foreach (int d in digits)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes,
                BitConverter.DoubleToInt64Bits(PythonNumeric.RoundFloat(i / 1000.0, d)));
            hash.AppendData(bytes);
            count++;
        }
        Assert.Equal(4239, count);
        Assert.Equal("01d9984ef2c876aadebfd2d4e77d88359437aadfe9f4a5351a1f4ee4dae01368",
            Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    [Fact]
    public void FloatSumsPreserveBothPythonVersionSemantics()
    {
        double[] tenths = Enumerable.Repeat(0.1, 10).ToArray();
        EqualBits(0.9999999999999999, PythonNumeric.SumSequential(tenths));
        EqualBits(1.0, PythonNumeric.SumCompensated(tenths));
        double[] cancellation = [1e16, 1.0, -1e16];
        EqualBits(0.0, PythonNumeric.SumSequential(cancellation));
        EqualBits(1.0, PythonNumeric.SumCompensated(cancellation));
        EqualBits(0.30000000000000004, PythonNumeric.SumSequential([0.1, 0.2]));
        EqualBits(0.0, PythonNumeric.SumSequential([]));
        EqualBits(0.0, PythonNumeric.SumCompensated([]));
    }

    [Fact]
    public void FloatSumsHandleNonFiniteValues()
    {
        foreach (Func<IEnumerable<double>, double> sum in new Func<IEnumerable<double>, double>[]
                 { PythonNumeric.SumSequential, PythonNumeric.SumCompensated })
        {
            Assert.Equal(double.PositiveInfinity, sum([double.PositiveInfinity, 1.0]));
            Assert.Equal(double.NegativeInfinity, sum([double.NegativeInfinity, 1.0]));
            Assert.True(double.IsNaN(sum([double.PositiveInfinity, double.NegativeInfinity])));
            Assert.True(double.IsNaN(sum([double.NaN, 1.0])));
        }
    }

    [Theory]
    [InlineData("2.675", "2.68")]
    [InlineData("2.625", "2.62")]
    [InlineData("1.005", "1.00")]
    [InlineData("-2.675", "-2.68")]
    [InlineData("0.005", "0.00")]
    [InlineData("0.015", "0.02")]
    [InlineData("12.3400", "12.34")]
    public void DecimalQuantizeUsesHalfEven(string value, string expected) =>
        Assert.Equal(PythonNumeric.ParseDecimal(expected),
            PythonNumeric.QuantizeCents(PythonNumeric.ParseDecimal(value)));

    [Theory]
    [InlineData("0.954", "123.45", "117.77")]
    [InlineData("2.020", "42.11", "85.06")]
    [InlineData("1", "2.675", "2.68")]
    [InlineData("1", "2.625", "2.62")]
    [InlineData("-1", "2.675", "-2.68")]
    [InlineData("0", "10.99", "0")]
    [InlineData("0.0001", "50", "0")]
    public void DecimalProductIsQuantizedOnlyAfterMultiplication(string qty, string price, string expected) =>
        Assert.Equal(PythonNumeric.ParseDecimal(expected), PythonNumeric.MultiplyAndQuantizeCents(
            PythonNumeric.ParseDecimal(qty), PythonNumeric.ParseDecimal(price)));

    [Fact]
    public void FloatToDecimalUsesShortestRoundTripRepresentation()
    {
        Assert.Equal(0.30000000000000004m, PythonNumeric.DecimalFromFloat(0.1 + 0.2));
        Assert.Equal(2.675m, PythonNumeric.DecimalFromFloat(2.675));
        Assert.Equal(0.0000001m, PythonNumeric.DecimalFromFloat(1e-7));
        EqualBits(0.30000000000000004, PythonNumeric.FloatFromDecimal(0.30000000000000004m));
        Assert.Throws<ArgumentOutOfRangeException>(() => PythonNumeric.DecimalFromFloat(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => PythonNumeric.DecimalFromFloat(double.PositiveInfinity));
    }

    [Fact]
    public void ExactDecimalSumDoesNotAccumulateBinaryRounding()
    {
        Assert.Equal(0.3m, PythonNumeric.SumDecimal([0.1m, 0.2m]));
        Assert.Equal(1.0m, PythonNumeric.SumDecimal(Enumerable.Repeat(0.1m, 10)));
        Assert.Equal(1m, PythonNumeric.SumDecimal([10000000000000000m, 1m, -10000000000000000m]));
        Assert.Equal(0m, PythonNumeric.SumDecimal([]));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ru-RU")]
    public void ParsingDoesNotDependOnCurrentCulture(string culture)
    {
        CultureInfo old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            Assert.Equal(123.45m, PythonNumeric.ParseDecimal("123.45"));
            Assert.Equal(123.45m, PythonNumeric.ParseDecimal("١٢٣.٤٥"));
            Assert.Equal(123.45m, PythonNumeric.ParseDecimal("１２３.４５"));
            EqualBits(123.45, PythonNumeric.ParseFloat("١٢٣.٤٥"));
            Assert.Equal(-0.5m, PythonNumeric.ParseDecimal("-.5"));
            Assert.Equal(100m, PythonNumeric.ParseDecimal("1e2"));
            Assert.Equal(0.000001m, PythonNumeric.ParseDecimal("+1e-6"));
            EqualBits(2.67, PythonNumeric.RoundFloat(2.675));
            Assert.Throws<FormatException>(() => PythonNumeric.ParseDecimal("123,45"));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Theory]
    [InlineData("")]
    [InlineData("1 234.50")]
    [InlineData("1_000")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("−12.30")]
    [InlineData("12,30")]
    [InlineData("12.30\n")]
    public void NormalizedTokenContractRejectsUnsupportedSyntax(string token)
    {
        Assert.Throws<FormatException>(() => PythonNumeric.ParseFloat(token));
        Assert.Throws<FormatException>(() => PythonNumeric.ParseDecimal(token));
    }

    [Fact]
    public void DecimalOperationsRejectUnrepresentableValuesInsteadOfSilentlyRounding()
    {
        Assert.Throws<OverflowException>(() => PythonNumeric.ParseDecimal("1e-29"));
        Assert.Throws<OverflowException>(() => PythonNumeric.ParseDecimal("1.00000000000000000000000000001"));
        Assert.Throws<OverflowException>(() => PythonNumeric.DecimalFromFloat(double.Epsilon));
        Assert.Throws<OverflowException>(() => PythonNumeric.MultiplyAndQuantizeCents(123456789012345m, 123456789012345m));
        Assert.Throws<OverflowException>(() => PythonNumeric.QuantizeCents(100000000000000000000000000m));
        Assert.Throws<OverflowException>(() => PythonNumeric.SumDecimal([12345678901234567890123456789m]));
        Assert.Equal(0.0000000000000000000000000001m, PythonNumeric.ParseDecimal("1e-28"));
        Assert.Equal(decimal.MaxValue, PythonNumeric.ParseDecimal(decimal.MaxValue.ToString(CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void TolerancesAreExplicitAndFinite()
    {
        Assert.True(PythonNumeric.WithinFloatTolerance(0.125, 0.0, 0.125));
        Assert.False(PythonNumeric.WithinFloatTolerance(Math.BitIncrement(0.125), 0.0, 0.125));
        Assert.False(PythonNumeric.WithinFloatTolerance(double.NaN, 0.0, 0.125));
        Assert.False(PythonNumeric.WithinFloatTolerance(1.0, 1.0, -1.0));
        Assert.False(PythonNumeric.WithinFloatTolerance(1.0, 1.0, double.PositiveInfinity));
        Assert.True(PythonNumeric.WithinDecimalTolerance(1.01m, 1.00m, 0.01m));
        Assert.False(PythonNumeric.WithinDecimalTolerance(1.011m, 1.00m, 0.01m));
    }
}
