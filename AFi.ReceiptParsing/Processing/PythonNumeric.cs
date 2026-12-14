using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Числовые операции стабильного Python-парсера. Не является полной реализацией decimal.Decimal.</summary>
internal static class PythonNumeric
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private const NumberStyles NumericStyles = NumberStyles.AllowLeadingSign |
        NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
    private static readonly Regex NumberPattern = new(
        @"\A[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\z",
        RegexOptions.CultureInvariant);

    // ==================== Python float ====================

    // CPython округляет точное двоичное значение, а не предварительно
    // округлённое произведение value * 10^digits (например, 2.675 -> 2.67).
    internal static double RoundFloat(double value, int digits = 2)
    {
        if (!double.IsFinite(value) || value == 0 || digits > 323) return value;
        if (digits < -308) return Math.CopySign(0.0, value);
        ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
        int exponent = (int)((bits >> 52) & 0x7ff);
        ulong mantissa = bits & ((1UL << 52) - 1);
        if (exponent != 0) mantissa |= 1UL << 52;
        int power = exponent == 0 ? -1074 : exponent - 1023 - 52;
        BigInteger numerator = mantissa, denominator = BigInteger.One;
        if (power >= 0) numerator <<= power;
        else denominator <<= -power;
        if (digits >= 0) numerator *= BigInteger.Pow(10, digits);
        else denominator *= BigInteger.Pow(10, -digits);
        BigInteger rounded = RoundRatio(numerator, denominator);
        if (rounded.IsZero) return Math.CopySign(0.0, value);
        double result = double.Parse(rounded.ToString(Invariant) + "e" + (-digits).ToString(Invariant), NumericStyles, Invariant);
        if (!double.IsFinite(result)) throw new OverflowException("Rounded float exceeds binary64 range.");
        return Math.CopySign(result, value);
    }

    private static BigInteger RoundRatio(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        int comparison = (remainder << 1).CompareTo(denominator);
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven)) quotient++;
        return quotient;
    }

    // Python 3.11: обычное сложение слева направо. Используется для
    // float sum в режиме 3.11; агрегация += тоже обычная.
    internal static double SumSequential(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        double sum = 0;
        foreach (var value in values) sum += value;
        return sum;
    }

    // Python 3.12/3.13: компенсированное суммирование float (Neumaier).
    // Не использовать для веток, где исходник явно выполняет +=.
    internal static double SumCompensated(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        double hi = 0, lo = 0;
        foreach (var value in values)
        {
            double t = hi + value;
            lo += Math.Abs(hi) >= Math.Abs(value) ? (hi - t) + value : (value - t) + hi;
            hi = t;
        }
        return lo != 0 && double.IsFinite(lo) ? hi + lo : hi;
    }

    // ==================== Десятичные числа ====================

    // Принимаем числовые токены после нормализации конкретной веткой
    // парсера. Запятая/минус OCR не исправляются глобально.
    internal static double ParseFloat(string text)
    {
        string token = NormalizeNumericToken(text);
        return double.Parse(token, NumericStyles, Invariant);
    }

    internal static decimal ParseDecimal(string text)
    {
        string token = NormalizeNumericToken(text);
        decimal result = decimal.Parse(token, NumericStyles, Invariant);
        // Decimal в .NET ограничен 96-битным коэффициентом и масштабом 28.
        // Не принимаем незаметно округлённое/обнулённое значение.
        var expected = DecimalParts(token);
        var actual = DecimalParts(result.ToString("G29", Invariant));
        if (expected != actual)
            throw new OverflowException("Decimal token cannot be represented exactly in System.Decimal.");
        return result;
    }

    // Decimal(str(float)), не (decimal)float: прямой cast теряет часть
    // значащих цифр. Используется только для представимого диапазона.
    internal static decimal DecimalFromFloat(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return ParseDecimal(value.ToString("R", Invariant));
    }

    internal static double FloatFromDecimal(decimal value) =>
        double.Parse(value.ToString(Invariant), NumericStyles, Invariant);

    internal static decimal QuantizeCents(decimal value)
    {
        var (coefficient, exponent) = DecimalParts(value.ToString("G29", Invariant));
        return QuantizePartsToCents(coefficient, exponent);
    }

    // Для сумм Decimal, когда все промежуточные значения точно
    // представимы в поддерживаемом денежном диапазоне.
    internal static decimal SumDecimal(IEnumerable<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        decimal sum = 0;
        foreach (var value in values)
        {
            var (a, ea) = DecimalParts(sum.ToString("G29", Invariant));
            var (b, eb) = DecimalParts(value.ToString("G29", Invariant));
            int exponent = Math.Min(ea, eb);
            BigInteger coefficient = a * BigInteger.Pow(10, ea - exponent)
                                   + b * BigInteger.Pow(10, eb - exponent);
            while (!coefficient.IsZero && coefficient % 10 == 0) { coefficient /= 10; exponent++; }
            if (BigInteger.Abs(coefficient).ToString(Invariant).Length > 28)
                throw new OverflowException("Sum exceeds supported Python Decimal precision.");
            sum = ParseDecimal(coefficient.ToString(Invariant) + "e" + exponent.ToString(Invariant));
        }
        return sum;
    }

    // Точный продукт и округление до копеек для денежного диапазона.
    // Python Decimal имеет контекст 28 значащих цифр. Если произведение
    // выходит за него, не подменяем контекст неявным округлением .NET.
    internal static decimal MultiplyAndQuantizeCents(decimal quantity, decimal price)
    {
        var (a, ea) = DecimalParts(quantity.ToString("G29", Invariant));
        var (b, eb) = DecimalParts(price.ToString("G29", Invariant));
        BigInteger product = a * b;
        int exponent = checked(ea + eb);
        while (!product.IsZero && product % 10 == 0) { product /= 10; exponent++; }
        if (BigInteger.Abs(product).ToString(Invariant).Length > 28)
            throw new OverflowException("Product exceeds supported Python Decimal precision.");
        return QuantizePartsToCents(product, exponent);
    }

    private static decimal QuantizePartsToCents(BigInteger coefficient, int exponent)
    {
        int centsPower = exponent + 2;
        BigInteger abs = BigInteger.Abs(coefficient);
        BigInteger cents = centsPower >= 0 ? abs * BigInteger.Pow(10, centsPower) :
            RoundRatio(abs, BigInteger.Pow(10, -centsPower));
        if (cents.ToString(Invariant).Length > 28)
            throw new OverflowException("Quantized result exceeds Python Decimal precision.");
        if (coefficient.Sign < 0) cents = -cents;
        return ParseDecimal(cents.ToString(Invariant) + "e-2");
    }

    // Явный локальный допуск, только там, где он есть в Python.
    internal static bool WithinFloatTolerance(double actual, double expected, double tolerance) =>
        double.IsFinite(actual) && double.IsFinite(expected) && double.IsFinite(tolerance) &&
        tolerance >= 0 && Math.Abs(actual - expected) <= tolerance;

    internal static bool WithinDecimalTolerance(decimal actual, decimal expected, decimal tolerance) =>
        tolerance >= 0 && Math.Abs(actual - expected) <= tolerance;

    private static string NormalizeNumericToken(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // Python float/Decimal принимают Unicode decimal digits. Входные
        // regex могут выделять такие цифры. Прочие знаки не преобразуем.
        var buffer = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.DecimalDigitNumber)
                buffer.Append((char)('0' + (int)Rune.GetNumericValue(rune)));
            else buffer.Append(rune.ToString());
        }
        string token = buffer.ToString();
        if (!NumberPattern.IsMatch(token)) throw new FormatException("Invalid normalized numeric token.");
        return token;
    }

    // Каноническое представление числа: коэффициент и степень десяти.
    // Сравнение не зависит от масштаба decimal (1.00 == 1).
    private static (BigInteger Coefficient, int Exponent) DecimalParts(string token)
    {
        int e = token.IndexOfAny(new[] { 'e', 'E' });
        int exponent = e < 0 ? 0 : int.Parse(token[(e + 1)..], Invariant);
        string mantissa = e < 0 ? token : token[..e];
        int point = mantissa.IndexOf('.');
        if (point >= 0)
        {
            exponent = checked(exponent - (mantissa.Length - point - 1));
            mantissa = mantissa.Remove(point, 1);
        }
        BigInteger coefficient = BigInteger.Parse(mantissa, NumberStyles.AllowLeadingSign, Invariant);
        if (coefficient.IsZero) return (BigInteger.Zero, 0);
        while (coefficient % 10 == 0) { coefficient /= 10; exponent = checked(exponent + 1); }
        return (coefficient, exponent);
    }
}
