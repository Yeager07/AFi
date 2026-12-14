using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class PriceFirstParityTests
{
    private static readonly (string Tax,string Hash)[] Expected =
    [
        ("","6d0fac40418f47aef76182a252b63a2f2771d44ebc159f1998354d732f59ff7b"),
        ("","c84e3b76f679c0c0ca54b5baa3f8f4dcbeb38ff4349603f9f88efdf64f9814d2"),
        ("","f6b5303bad8a2301ee6999ba1c313355041b583b6e18b37c55176690f532472c"),
        ("","d928537a93932750708c7010b3888f5a4d98ed9a47927d76b1970e10a4946773"),
        ("","22dcd9766a07b439d28d56c109358dcfc92f8526a6c6db3b341b16a63c397e55"),
        ("","03c4e7ccea94562471aa1842649615d109ee99c099448b6324f4465fdca69fc5"),
        ("","4dc5087af5f99ae665ea6a41a384c31023f2b9c5d6b6f36a1c85778ddef7bcf2"),
        ("","b168aa4c20dd41031fa38baef05e73062f887deba4a51305ff80b50284a12d1a"),
        ("","64a5a2a98d37f9b0458ff73d344dba00f05a01fcc99048bac21d2122b6a83562"),
        ("","4dc5087af5f99ae665ea6a41a384c31023f2b9c5d6b6f36a1c85778ddef7bcf2"),
        ("","712d5ae0b09fe9d2562c8ac61c58a021487e5a84bb43dae1f90e2ffe0811f2da"),
        ("","8701503b5fcf3f79c6a14905b0669ac37e82103bbd444981f34eb72de0775b7a"),
        ("","d8f74f4406aa5dbc48d8099fd4a041593b3d3caeb4e51b9bc4651ee25b61c66a"),
        ("","3cba1e719f2c84a30d0426d62f2292beffac92fc488de68507c7fe753aa377ce"),
        ("","6be4131132307b4309df2205c20454c72364fea7b07c6c0abaa15d3b9b84abf2"),
        ("","131f28246c99b945ee9aa350b4b523ad479e6169f5c69c401aeadd5b3c877478"),
        ("","fea33c901131a4dceb388401725a6bb2dfad6280aeeb28a4d33cc4edbf9261b3"),
        ("","3fb24490e0b7cf205e1bd5f828075562d3bfc869ceded886a74085a3ea02c9df"),
        ("","7a30031a091c0146dfbfbf7d519979a39551ef6ee23e2bced9976eb2ca23ada2"),
        ("","6922913d7fc11fc99e47e839bbf0248a1ac74ea4367f7001487d906ed07b8214"),
        ("","59987762a6a07fc199bfff9c9fa599d3885469787ca911a3877335d95962ec3c"),
        ("1","4c88a448e1662883bf3911b136e0adfb966736c2fc7312fe534199bea38e79f6"),
        ("","795f86e7a88e83a15d049e9e5af823f32619f9f365f45defa9e530ae2c526b80"),
        ("","0b66622afb06348c6afd2e6ec08d762a8a46bbf14700b1a3d622150c9b8476a3"),
        ("","0fccdb04a91b5d56f7a976c64c34c73ab918ae1a8a9926f794d6d273f7c35f51"),
        ("","3763e946562115bbb60a796e50f96656d03c7325cf13a2607af9218d0707c025"),
        ("","a4110ed6e3932af62176c7f75bba76d416f8cc6c82d1fa711491711e3b4adcf2"),
        ("","32481cea47067a89348897abc37d25e089087a34d79e15c0b30fd9a0632b7cf4"),
        ("","d3ebcaadf0d2132519c48cd0a108cc23347f3d4a253c4d192ba9c58c24645aaf"),
        ("","cd83ad367bba3799b018f47c945115c478c492b87b755c3f6433d2b420be1a7a"),
        ("","1bdcaea8e8bc519620cc0edb79c66a1e217711876733fcb4a24e15e5883972b6"),
        ("","e8e3e3ba8c96092c4672248beb47dbfde3d00652ac2b4e27e139b539f39a6ee6"),
        ("","d7bc81ba762f54986b15bc1dd6f6233baace4b6849921eb0d8491dbd73f087ce"),
        ("","f510c6f4be2a3fa2b4c846e988c42ad7f7a57a7d3228144518dcb5bbdffea4da"),
        ("","771051f73ad77d5e560717b332a7ded8eab4cd6f66f96ee4e797c270349d56df"),
        ("","14cf0b895a7d1e719b4d6d87ce56ec1ae9da1dea9600d7fd6cf8b187dfa82b79"),
        ("","210fceb6fcf7a3317c221c70d0825ef170550b3bd2c3bdae60ad39a0ecd3e435"),
        ("","facda9802212d51b3a9d9f4656ad70baea75ead0b8ea2cb0a2e507075e2c67c0"),
        ("","f812a2cd4d846203b3817125bf1d23d6336bf208889f6a1a42ef45d1dfe15301"),
        ("","22c1a8a3527166516da7aaf4f1701286cf9cc4057fe8629ec9a0bc6436e1fe0b"),
        ("","7f34bd699dee7918dd5baca4e4995055ef0a637ca01566aaac61cb149cdbff1d"),
        ("","b59044ddf623e2b30c746223d44ed24b21fb339be80e5693d52c74c5a4db6bba"),
        ("","a34754fd13519761cf160e14b006abd89b3033f45176a1b525e60e42669dc0a7"),
        ("","27ecefbacd27f8d47ce4318bfb815caf14b371278de1a29e9d58f3ce540532df"),
        ("","c19dfb0bf0e5be2bf2d4e7010a51cf6b0a7d2cdc7c35f91f692a5aea79abeea5"),
        ("","ce11c0d4cdfe5f27c688b256b298830515e97eba1a9c0888234f4123d131a21b"),
        ("","5b306d58a0ff0c1588992405883160f62b4ba6af475d9616251d152565942c81"),
        ("","a30980149892483e9018938b109b0b9a2fc899b5cbe04c3372fde6e8154351af"),
        ("","3c75d5336a9f64e17e70d0f06e672279c3a80e528f48b3b7ec7948b1832d90d5"),
        ("","6053de658faae3186d2d8d067217c096e91f38c5c37ee686eb7b890fa71aa694"),
        ("","28c619d64b4cf78e65018f4b2f94b031a4f39a7c33eca5c9f8b530a484b8c95e"),
        ("","b59044ddf623e2b30c746223d44ed24b21fb339be80e5693d52c74c5a4db6bba"),
        ("","40236376e8e904bcbef6a4aecd598605decfefda326351bcd9a45720ab9d0a66"),
        ("","771051f73ad77d5e560717b332a7ded8eab4cd6f66f96ee4e797c270349d56df"),
        ("","0b66622afb06348c6afd2e6ec08d762a8a46bbf14700b1a3d622150c9b8476a3"),
        ("","712d5ae0b09fe9d2562c8ac61c58a021487e5a84bb43dae1f90e2ffe0811f2da"),
        ("","d8f74f4406aa5dbc48d8099fd4a041593b3d3caeb4e51b9bc4651ee25b61c66a"),
        ("","8701503b5fcf3f79c6a14905b0669ac37e82103bbd444981f34eb72de0775b7a"),
        ("1","4c88a448e1662883bf3911b136e0adfb966736c2fc7312fe534199bea38e79f6"),
        ("","3ecb51acf787bb8124113bad448b2c51858a6b7d7d87844683174e85d94794f5"),
        ("","59987762a6a07fc199bfff9c9fa599d3885469787ca911a3877335d95962ec3c"),
        ("","c44700393b68ecae586894eec70f8cb4d882ade1255fd91880936e825031feff"),
        ("","771051f73ad77d5e560717b332a7ded8eab4cd6f66f96ee4e797c270349d56df"),
        ("","4388d183cbd442142d248415c1fb0b58f67952d0380f4fe12c08e8e76ec5d8c3"),
        ("","5b306d58a0ff0c1588992405883160f62b4ba6af475d9616251d152565942c81"),
        ("","6053de658faae3186d2d8d067217c096e91f38c5c37ee686eb7b890fa71aa694"),
        ("","0fccdb04a91b5d56f7a976c64c34c73ab918ae1a8a9926f794d6d273f7c35f51"),
        ("","0fccdb04a91b5d56f7a976c64c34c73ab918ae1a8a9926f794d6d273f7c35f51"),
        ("","4dc5087af5f99ae665ea6a41a384c31023f2b9c5d6b6f36a1c85778ddef7bcf2"),
        ("","8cf4856aa71d2cf9386afad3be773f47ef2fd9f1f2a26e7e18fc8c6f0d7b3fef"),
        ("","64a5a2a98d37f9b0458ff73d344dba00f05a01fcc99048bac21d2122b6a83562"),
        ("","6be4131132307b4309df2205c20454c72364fea7b07c6c0abaa15d3b9b84abf2"),
        ("","131f28246c99b945ee9aa350b4b523ad479e6169f5c69c401aeadd5b3c877478"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonPriceFirstAndTotals()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0,itemCount=0,docs=0,corrections=0,calls=0,totals=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var rawBlock in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(rawBlock,out var decoded))blocks.Add(decoded!);
            var rows=RowPreparationPipeline.PreparePrefix(blocks,s=>ProductRowParser.ParseProductRow(s)).ToArray();rowCount+=rows.Length;
            var discount=DiscountTotalRecovery.RecoverDiscountTotal(blocks);
            if(discount is not null&&rows.Length>0)rows[0]=new OcrRow{Blocks=new[]{rows[0].Blocks[0].CopyForProcessing(discountConfirmation:discount)}.Concat(rows[0].Blocks.Skip(1)).ToArray()};
            var expected=Expected[i];int cursor=0;
            bool Tax(IReadOnlyList<OcrRow> rr){Assert.True(cursor<expected.Tax.Length,$"Unexpected tax confirmation #{i+1}.");calls++;return expected.Tax[cursor++]=='1';}
            var items=PriceFirstProductParser.ParsePriceFirstProducts(rows,Tax);
            var result=ReceiptTotalResolver.FindTotal(rows,(r,e)=>PriceFirstProductParser.ConfirmPriceFirst(r,e,Tax),Tax);
            Assert.Equal(expected.Tax.Length,cursor);
            itemCount+=items.Count;if(items.Count>0)docs++;if(result.Amount.HasValue)totals++;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);AddInt(hash,items.Count);
            foreach(var item in items)
            {
                AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);
                if(item.AdditionalFields is not null&&item.AdditionalFields.TryGetValue("total_raw",out var v)){AddInt(hash,1);AddDouble(hash,v.GetDouble());corrections++;}
                else AddInt(hash,0);
            }
            AddInt(hash,result.Amount.HasValue?1:0);if(result.Amount.HasValue)AddDouble(hash,result.Amount.Value);AddText(hash,result.Line??"");
            Assert.True(expected.Hash==Hex(hash.GetHashAndReset()),$"Price-first mismatch #{i+1}.");
        }
        Assert.Equal(5620,blocksCount);
        Assert.Equal(2426,rowCount);
        Assert.Equal(6,itemCount);
        Assert.Equal(4,docs);
        Assert.Equal(1,corrections);
        Assert.Equal(2,calls);
        Assert.Equal(73,totals);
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
