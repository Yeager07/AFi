using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ProductPipelineParityTests
{
    private static readonly string[] Expected =
    [
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "fde6a35e308535dd3a0beaecacb1f65b56fcb1231cdbf802be21865d9e471ee3",
        "6f4b8ab9d3de3197dadc502140ba917769785aa3e259509602d7a9b5779cb338",
        "60e48a4047ef98489b56742fc24bb3e4ad9062f366db20ea0349702c783a9009",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "2efab716d084dd918ac98a2d4905fb6a4a1102881299c7ce2bce5593d652046b",
        "6afef5040bf178df4d47e2977dcf785a4ecea902b0d4adccb083b1aa194e2f07",
        "d11be5291b4d1173f191ac74c5fcf500ab0e5483809c344cfada90cf88093017",
        "3c389668df6f79e94a66ee2520bc0fc60ef9bd437e90621646c147f7f3953972",
        "aec834c8b5086fc571b15e4abf00b409c4f6eaab2842dd9cda086e914a75144b",
        "53422bfe57c575e92affebd3d2371982b6898bdc1d89c715421f579962056757",
        "85adc6a07934d5f48829346c6a5224fa418fd2d1b6605e3b756394c9d08b3b16",
        "08909acdc3e2575c9729a93ced4f5d3e07e6e7ff473e12948193ff8acb3b79b5",
        "e78494b3445eeb44358d27d1355318cb20e5036ef42fb0c4569d592f0b9495f2",
        "0bca793e6d9acad7422c26cc7c0bbd03f31fbf7623f15708fdf0af5ec51fa2e2",
        "d21894a310570f9540e713122066a4d1021d422934177e916e04b3e0c64417ba",
        "528a45e280b6be1a43a1ba464d9708166cdd3d7cf367506b76d86ffe1f9c791e",
        "f407d86f3410b0ac6a6d75ae15f2894d37583a4dff9acb20216b2208513838b1",
        "28f1c3e1e894791aa4d664aa0a7ca5e0aa2e37f22ae2974d2d98256e18820a94",
        "5d4bb807617d82eeadd9f428b86663169f4da5489e5218388e670125349b0148",
        "8d0225e3fe4be5cd6c35db3d59f8232967721c57c69683ae827be3d76287b5bb",
        "04cf2441c587c39919cb5d6ecc3b46ab02b8b703f5a6c1f35d244203740c757a",
        "af9566ae13d758d3b19a69dd66558d329cacfea3742245ae91f41cab20312089",
        "35c12ee30e3397118bbfbe82a0f695a6b1c1aeb0fb26e795903b1f5d715b6214",
        "ce4f3322fc71fcfac86df8ede6c114b3ad5a6111bda36db9ca2d026e2d869cd5",
        "ae9b50c45246fe23c92af1ff50e30fa48d0535cf7ec50ed6d9e30980181df1e0",
        "094a80aad3e932000a532f403fb38642fe9742ec4a2d519c2ce328b134abbea6",
        "d0c679d0c66e1ea417511b3bc1dcb6aa08e49508b10881bd4414f2de9c10a7e6",
        "bdfc95d549c0081e58472cdc7666dcc6442c12780a209a558ddc503f88c2529c",
        "133cfc9f27d609f5140bee3093ece103e807b2695ad57c6feb137e35d1da344a",
        "20e6f324d7e607ec461d3279d9ed4a7686c4080bb2507314b5c83f1cda29831e",
        "9dfe0d3cad2345ec0c01ec784269f25db03ef2e97a0a00ae61e014f13c031442",
        "dabd1778bde1eb5df9ff0f2164ce8ee74d9baa402b74099916e2c26460c190c5",
        "3b9f6dafab528942ae97478051e8ffa30f627accc15d405085750906809c1aaf",
        "29b3a7ce252c06a417c4482eccd9a1d8c6ab0ff15403a6ef8c609e7c3d8dce27",
        "a94af101ed5b8b4f7fd078867095115a72af9b0d993402c77bebda427104e4aa",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "8f7a3d3526f539e0e30799565bbb446339048259dcf0bdda3c3f5c601c424af7",
        "e515c01796a9ae92597ef915a9c9030a377fc68d80afb32d85829378f6a8c18d",
        "e6320270e4c176376b83ea9ac33b9ecc6f6e8171d8bc64d664b2515039f6c8dc",
        "a489008d7a505b1f7532c279c24fe3940bfad386363435cb10ae46455773d6a9",
        "28b8843fad598940e6ff427a64f724b22ab10689231f5b778d1c10740095bbaf",
        "0c8e8ecbbbca55655d41caec41e12db5aecce09cc9e72291310b00c8b70f2ba2",
        "45fff9f42afa2a1f943b75f3da67e0dd7a00a70ae2999a14ffa75230d7b17d6b",
        "2449a93c503e5dea9ed73c59c2bb47204275cae0d3c625ff04b408cf4aa461d1",
        "ecfb7f7de502f1e89584b5efa185849134400f6c30b4a63088a883075c72330a",
        "b02adff4a2d8f71c84cee9ebb06234dfdca5ceafd2a3cc52b7d910f371b29d2d",
        "9c57ff4d1ec396d4a48faaee87dabb7f38f73c868a81a91530ec36dfcd78146c",
        "a97b5a2a4b956f39f8d8acda7b6dc6c9992004c4086fa1caab744275452dfbfe",
        "099d87bc09c36f7675a5a534b38ce052fceeea7449f9798d0b78d7bd00849df0",
        "4554ea92613845ecb04b22316ab49869ef7ee2c9887acdd7a6149f6ff411f348",
        "0c8e8ecbbbca55655d41caec41e12db5aecce09cc9e72291310b00c8b70f2ba2",
        "57eef36bba706ed991dfe65a401d6e4b344be926f46d9e53bfce42a28b7a5fec",
        "a94af101ed5b8b4f7fd078867095115a72af9b0d993402c77bebda427104e4aa",
        "e515c01796a9ae92597ef915a9c9030a377fc68d80afb32d85829378f6a8c18d",
        "baf9f57b353c92ea9d3e30264d18b57ef79895c469f909543e07c0b80e04b520",
        "baf9f57b353c92ea9d3e30264d18b57ef79895c469f909543e07c0b80e04b520",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
        "af5570f5a1810b7af78caf4bc70a660f0df51e42baf91d4de5b2328de0e83dfc",
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonProductCandidates()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0,itemCount=0,docs=0,singleCount=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var rawBlock in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(rawBlock,out var decoded))blocks.Add(decoded!);
            // Бланки заказов — единственная ещё не перенесённая зависимость группировки.
            var rows=ProductParsingPipeline.Prepare(blocks,_=>[]);rowCount+=rows.Count;
            var items=ProductParsingPipeline.ParseProductCandidates(rows);itemCount+=items.Count;if(items.Count>0)docs++;
            var single=ProductParsingPipeline.RecoverSingleMultilineName(rows);if(single is not null)singleCount++;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);AddItems(hash,items);AddItems(hash,single is null?[]:[single]);
            Assert.True(Expected[i]==Hex(hash.GetHashAndReset()),$"Product candidate mismatch #{i+1}.");
        }
        Assert.Equal(5620,blocksCount);Assert.Equal(2426,rowCount);Assert.Equal(311,itemCount);Assert.Equal(54,docs);Assert.Equal(2,singleCount);
    }
    private static void AddItems(IncrementalHash hash,IReadOnlyList<ReceiptItem> items)
    {
        AddInt(hash,items.Count);
        foreach(var item in items)
        {
            AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);
            var extra=item.AdditionalFields??new Dictionary<string,JsonElement>();
            foreach(var key in new[]{"price_raw","total_raw","payment_raw","price_before_discount","discount","receipt_total_raw"})
            {if(extra.TryGetValue(key,out var v)){AddInt(hash,1);AddDouble(hash,v.GetDouble());}else AddInt(hash,0);}
            AddText(hash,extra.TryGetValue("total_raw_text",out var text)?text.GetString()??"":"");
            AddInt(hash,extra.TryGetValue("price_inferred",out var inferred)&&inferred.GetBoolean()?1:0);
            if(extra.TryGetValue("ocr_price_tokens",out var tokens)){AddInt(hash,tokens.GetArrayLength());foreach(var token in tokens.EnumerateArray())AddText(hash,token.GetString()!);}else AddInt(hash,0);
        }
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
