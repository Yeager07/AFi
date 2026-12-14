using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class PythonNumericParityTests
{
    // Python 3.13.5, schema 2: единственный агрегированный SHA-256 по
    // результатам вычислений. Ни суммы конкретных чеков, ни тексты
    // OCR, ни содержимое приватных fixtures в исходник не включены.
    [Fact]
    public void NumericOperationsMatchPythonForAll392FixtureItems()
    {
        string root = FindFixtureRoot();
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
        var m = manifest.RootElement;
        Assert.Equal(2, m.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", m.GetProperty("as_of").GetString());
        Assert.Equal("1fc64093bc6d04b5786867b132e92e1dfaa8e7238e3c71f9333bbbe886921085",
            m.GetProperty("parser_sha256").GetString());
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int documents = 0, items = 0, differences = 0, roundedDifferences = 0;
        var ids = new HashSet<string>(StringComparer.Ordinal);

        void EmitDouble(double value)
        {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(value));
            hash.AppendData(bytes);
        }
        void EmitDecimal(decimal value)
        {
            // Сравниваем числовое значение, не масштаб представления.
            string text = value.ToString("0.############################", CultureInfo.InvariantCulture);
            hash.AppendData(Encoding.ASCII.GetBytes(text));
            hash.AppendData(new byte[] { 0 });
        }

        foreach (var entry in m.GetProperty("fixtures").EnumerateArray())
        {
            documents++;
            string relative = entry.GetProperty("path").GetString()!;
            Assert.True(relative.StartsWith("archive/", StringComparison.Ordinal) || relative.StartsWith("phone/", StringComparison.Ordinal));
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),
                entry.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase), $"Fixture hash mismatch #{documents}");
            using var doc = JsonDocument.Parse(bytes);
            var f = doc.RootElement;
            Assert.Equal(2, f.GetProperty("schema_version").GetInt32());
            Assert.True(ids.Add(f.GetProperty("id").GetString()!));
            var expected = f.GetProperty("expected");
            var totals = new List<double>();
            var products = new List<double>();
            var decimalTotals = new List<decimal>();
            var decimalProducts = new List<decimal>();
            foreach (var item in expected.GetProperty("items").EnumerateArray())
            {
                items++;
                double qty = item.GetProperty("quantity").GetDouble();
                double price = item.GetProperty("price").GetDouble();
                double total = item.GetProperty("total").GetDouble();
                totals.Add(total);
                products.Add(qty * price);
                foreach (double value in new[] { qty, price, total })
                {
                    decimal exact = PythonNumeric.DecimalFromFloat(value);
                    EmitDecimal(exact);
                    EmitDouble(PythonNumeric.FloatFromDecimal(exact));
                }
                decimal quantized = PythonNumeric.MultiplyAndQuantizeCents(
                    PythonNumeric.DecimalFromFloat(qty), PythonNumeric.DecimalFromFloat(price));
                decimalTotals.Add(PythonNumeric.DecimalFromFloat(total));
                decimalProducts.Add(quantized);
                EmitDouble(PythonNumeric.RoundFloat(price, 2));
                EmitDouble(PythonNumeric.FloatFromDecimal(quantized));
            }
            foreach (var series in new[] { totals, products })
            {
                double simple = PythonNumeric.SumSequential(series);
                double compensated = PythonNumeric.SumCompensated(series);
                double roundedSimple = PythonNumeric.RoundFloat(simple, 2);
                double roundedCompensated = PythonNumeric.RoundFloat(compensated, 2);
                if (simple != compensated) differences++;
                if (roundedSimple != roundedCompensated) roundedDifferences++;
                EmitDouble(simple);
                EmitDouble(compensated);
                EmitDouble(roundedSimple);
                EmitDouble(roundedCompensated);
            }
            EmitDecimal(PythonNumeric.SumDecimal(decimalTotals));
            EmitDecimal(PythonNumeric.SumDecimal(decimalProducts));
            double receiptTotal = expected.GetProperty("total").GetDouble();
            Assert.True(PythonNumeric.RoundFloat(PythonNumeric.SumSequential(totals), 2) == receiptTotal,
                $"Sequential receipt total mismatch #{documents}");
            Assert.True(PythonNumeric.RoundFloat(PythonNumeric.SumCompensated(totals), 2) == receiptTotal,
                $"Compensated receipt total mismatch #{documents}");
        }
        Assert.Equal(73, documents);
        Assert.Equal(392, items);
        Assert.Equal(11, differences);
        Assert.Equal(0, roundedDifferences);
        Assert.Equal("bc49a85089e042ee581ddb0a654c579807d66c7b7efc421b03de87f250f4369e",
            Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    private static string FindFixtureRoot()
    {
        var explicitPath = Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");
        if (!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "ocr", "fixtures_private");
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        }
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found. Set AFI_FIXTURES_DIR or restore tests/ocr/fixtures_private.");
    }
}
