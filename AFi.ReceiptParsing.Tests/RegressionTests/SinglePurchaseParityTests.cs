using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class SinglePurchaseParityTests
{
    private static readonly string[] Expected =
    [
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "74ab58ab191ff1e5b1ff73a1670c6ec9f03d7bac7d1c7689728dd499e65a1847",
        "5496f42841b0355adf385adc0ef119d9b97eb143e10e17b9be66ca0ecc027a64",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "9dc6c918a4072cf00cbc54b9f256312d44485c6277b775efbb13a2a90e1625eb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "4aed21ee4d5039a80a816035d99550b714be697635886457453d3a9aad7bca29",
        "5496f42841b0355adf385adc0ef119d9b97eb143e10e17b9be66ca0ecc027a64",
        "9dc6c918a4072cf00cbc54b9f256312d44485c6277b775efbb13a2a90e1625eb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
        "374708fff7719dd5979ec875d56cd2286f6d3cf7ec317a3b25632aab28ec37bb",
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonSinglePurchases()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0;var counts=new int[4];
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var rawBlock in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(rawBlock,out var decoded))blocks.Add(decoded!);
            var valid=blocks.Where(OcrBlockValidator.IsValid).ToArray();
            var weak=valid.Where(b=>b.Confidence>=.5&&b.Confidence<.6).ToArray();
            var before=RowPreparationPipeline.PreparePrefix(valid,s=>ProductRowParser.ParseProductRow(s)).ToArray();rowCount+=before.Length;
            var after=WeakNameRecovery.RecoverWeakPurchaseName(before,weak,SinglePurchaseParser.ParseMultilinePurchase).ToArray();
            var discount=DiscountTotalRecovery.RecoverDiscountTotal(valid);
            if(discount is not null&&before.Length>0)
            {
                before[0]=new OcrRow{Blocks=new[]{before[0].Blocks[0].CopyForProcessing(discountConfirmation:discount)}.Concat(before[0].Blocks.Skip(1)).ToArray()};
                after[0]=new OcrRow{Blocks=new[]{after[0].Blocks[0].CopyForProcessing(discountConfirmation:discount)}.Concat(after[0].Blocks.Skip(1)).ToArray()};
            }
            var results=new[]{SinglePurchaseParser.ParseMultilinePurchase(before),SinglePurchaseParser.ParseAdvancePayment(before),SinglePurchaseParser.ParseMultilinePurchase(after),SinglePurchaseParser.ParseAdvancePayment(after)};
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            for(int j=0;j<results.Length;j++)
            {
                var items=results[j];counts[j]+=items.Count;AddInt(hash,items.Count);
                foreach(var item in items){AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);}
            }
            Assert.True(Expected[i]==Hex(hash.GetHashAndReset()),$"Single purchase mismatch #{i+1}.");
        }
        Assert.Equal(5620,blocksCount);Assert.Equal(2426,rowCount);Assert.Equal(new int[]{4,2,4,2},counts);
    }
    private static string Hex(byte[] b)=>Convert.ToHexString(b).ToLowerInvariant();
    private static void AddInt(IncrementalHash h,int n){Span<byte> b=stackalloc byte[4];BinaryPrimitives.WriteInt32LittleEndian(b,n);h.AppendData(b);}
    private static void AddDouble(IncrementalHash h,double n){Span<byte> b=stackalloc byte[8];BinaryPrimitives.WriteInt64LittleEndian(b,BitConverter.DoubleToInt64Bits(n));h.AppendData(b);}
    private static void AddText(IncrementalHash h,string s){var b=Encoding.UTF8.GetBytes(s);AddInt(h,b.Length);h.AppendData(b);}
    private static string FindFixtureRoot()
    {
        var path=Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");if(!string.IsNullOrWhiteSpace(path))return Path.GetFullPath(path);
        for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir is not null;dir=dir.Parent)
        {var candidate=Path.Combine(dir.FullName,"tests","ocr","fixtures_private");if(File.Exists(Path.Combine(candidate,"manifest.json")))return candidate;}
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found.");
    }
}
