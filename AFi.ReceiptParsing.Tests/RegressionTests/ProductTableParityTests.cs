using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ProductTableParityTests
{
    private static readonly (string Confirmations,string Hash)[] Expected =
    [
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","f69ac625133f9ede17ef5e65c41562df3a99965cc12e577c341362d0be242715"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","e3f58e6c13bfccbb3f652ab3de0bf25eb85f12db2552b69fad021cba7bf073bd"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","4313c09248bb23f83d55ca866c4e518bf030afa3be692cd9610f6ed1cefb39c9"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","f4cc84e7422fceec55a3a135aa888760f2dcfe9a5e9b8ac8d9a5d493531422b2"),
        ("","7f83f1b95f66d87617871826f1e0976c6663ec6c5aa7d00e641638ce8cfb402f"),
        ("","997b826b58dd415b40d54034f3f850451f0522dcc42a1b99c7d1f2feb9fe93fe"),
        ("","be27c40157255596fbb969bfc75e06a39b3bb196954109cd6e7090a6446ae9e6"),
        ("","dd3997574ab38575da554bfd966f1e2e6ce77a36578b0ea410e6bf3ea5a1d5c9"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","4f7aa8c0805bd2c1ba14fa154e6d46f3cba18a110fd40f8bec9a193f49a71a56"),
        ("","df6bdf4884f3f3dbd6875519321e2ee9cca71c87ada8490d36ebb7ac96f5e574"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","63921e3c064782c55fc06433f061692840ba6e227e4e7ff7b56494d467883a29"),
        ("","fbc21890fd56a1966e5bd995198f2188cdd4b7f4941e71e2108f6777e19e8352"),
        ("","f091b06117894b94aa806e5b76d60ab0af9a2d17b759819a82723530dfffce23"),
        ("","dbd3581a11e8d7dafe8d6cd141dc6160e6b3b223aff8b410c3d59aaf8f6e9d97"),
        ("","34201b184bb377a9d188c32a0e1172c6016d7618e4e174046196351263efd632"),
        ("","3f99f2499b5ae04e2c5a62fda0d82f20ae9184f574b3d382ca96edc028c8fefa"),
        ("","817b66f3f69cc8143ffc89676da19738c8eb56326eda090f8ff1ffdaeb2353c2"),
        ("","8ca10d539fe8e4d99378badbf7d316e9bd2108833d8e4b86805f142bd61d4124"),
        ("","9af3e426d4bed4044173c7383942fdbdd0c3abd2785f19365084398f39576c4a"),
        ("","96dff281ee0cd7341fffa9ebbc4937c80e04360d2226516e64ce134cc8ae2a33"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","ad9d323621dd1e2feeaebddf4d290d21230d1675510005a6ff95939e059c7846"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","c29522405f3f9478690d1645308afa0ecd30465f29f9d3d1ab23efc8bb6e9f0a"),
        ("","d1b5355ef200c5f02d363d4de88702fdcb51ae661617afc175b58e589aeafc44"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","a32a1ceba0768f29ca7cd3eb80d2e47152eab7e992d5ead6e47aee76437bd1d1"),
        ("","eb8f214ef5eab98a93f9d9ea55df5b3016fc4c48d0ead3320f93aff404fe9b59"),
        ("","7aa2485e722b106ee63f87219a41639ba8a0cc6c3be3c56f60c501b501fb9aff"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","d9965523c65d98e192abf9a0c16449236d752ab45f5a57103767230c9781f871"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","a32a1ceba0768f29ca7cd3eb80d2e47152eab7e992d5ead6e47aee76437bd1d1"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
        ("","df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonProductTablePrefix()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0,itemCount=0,nonempty=0,corrections=0,calls=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var b in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(b,out var decoded))blocks.Add(decoded!);
            var rows=RowPreparationPipeline.PreparePrefix(blocks,s=>ProductRowParser.ParseProductRow(s)).ToArray();rowCount+=rows.Length;
            var discount=DiscountTotalRecovery.RecoverDiscountTotal(blocks);
            if(discount is not null&&rows.Length>0)rows[0]=new OcrRow{Blocks=new[]{rows[0].Blocks[0].CopyForProcessing(discountConfirmation:discount)}.Concat(rows[0].Blocks.Skip(1)).ToArray()};
            var expected=Expected[i];int cursor=0;
            bool Confirm(char c)
            {
                Assert.True(cursor<expected.Confirmations.Length,$"Unexpected confirmation #{i+1}.");
                char answer=expected.Confirmations[cursor++];calls++;Assert.Equal(c,char.ToLowerInvariant(answer));return char.IsUpper(answer);
            }
            var items=ProductTableParser.ParseProducts(rows,(_,_)=>Confirm('p'),_=>Confirm('t'));
            Assert.Equal(expected.Confirmations.Length,cursor);
            itemCount+=items.Count;if(items.Count>0)nonempty++;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);AddInt(hash,items.Count);
            foreach(var item in items)
            {
                AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);
                if(item.AdditionalFields is not null&&item.AdditionalFields.TryGetValue("total_raw",out var value)){AddInt(hash,1);AddDouble(hash,value.GetDouble());corrections++;}
                else AddInt(hash,0);
            }
            Assert.True(expected.Hash==Hex(hash.GetHashAndReset()),$"Product table mismatch #{i+1}.");
        }
        Assert.Equal(5620,blocksCount);Assert.Equal(2426,rowCount);Assert.Equal(219,itemCount);Assert.Equal(28,nonempty);Assert.Equal(9,corrections);Assert.Equal(0,calls);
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
