using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class PurchaseQuantityParityTests
{
    private static readonly (string Answers,string Calls,string QuantityHash)[] Expected =
    [
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","041f54dee07b1fc9b2b273e183015ae43e728e3b2b22cb071ccbfd8283521f83"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b9ecaf38e6aebd74b6b9b07c2605ab2673fee80e228c1bf42c34cc9ee2fc6431"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","81fb47aaa00a05938d0315979f2a86edc8a9982f2fe6de7529a993e7be63205b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","041f54dee07b1fc9b2b273e183015ae43e728e3b2b22cb071ccbfd8283521f83"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8cb46018648fff7312c399e71e388efea4c3e65fb7bea0e46c987bb38e27741a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8cb46018648fff7312c399e71e388efea4c3e65fb7bea0e46c987bb38e27741a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3d267295fcfbccbad47b9e9fbc02dfb9dcad0f2262da2bba3c4ef7ca56b89e45"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","c1c6e2e29e63a889e321c15b9559fb8f9f4d69f95c5413fe9b627b5d4498dde0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","456d59f794f2a24f9ca562a6801d6e0888f4dcbd21f7debab514c031596765eb"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3d267295fcfbccbad47b9e9fbc02dfb9dcad0f2262da2bba3c4ef7ca56b89e45"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","40d840fd2f69b70973251b4fa869c273f788be4ec4af45545fa8b904985334fa"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","aa684c86f6ff78f4ebde8ab9941a82a6498027d1754bdbb90d01a0165b4c3799"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","71a5bc30f7405c7264124efa32e6bf5c5618cd355d76e8611664d48bf260a283"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6c9a3ebde74e7fd2eda4ae23e028b45cec59ba94a7a91e914f2a1157a24f1452"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","80cfa73a741871c731e5cd00c3af3e557051c485f8302b0a2a4b926990bcdcb7"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f2df949274b49287ebc003b67fcf44a6a91a3a9851f4ee78f8354062c8d5a830"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","e4245321691556ae92073209dde4b0008502ad9c07e89c10e90fd70db6ec61c0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","c772d5eb95c5ff83fec22be9e1d4b48fa79bd610ada3b09005ddc57e71434d38"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","69257b8d06f6ff2cd5ef9274e50c0a3924020b70134402be0686657fa11fb34d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2a3a610f52b53d65bfdd2e35dd356817e55812d355f80603fb792d63edf6e912"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d886fed3719c9edbbe6f2e2942e49787ee3b5a7f28e13e56f79253ee67f811f0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","4256c22d9d2819595e81e5fc27e505d60b1b41600c23e7abef32dde2c8bd785f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","0bbd2f436b3265cda3441d72bc031ea31e452bc16e3f80947ef8251fa224e5c2"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2615d2b1dce8ee412347bd1c79a41418a7a472873e9077e53e290e62729305f9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8cb46018648fff7312c399e71e388efea4c3e65fb7bea0e46c987bb38e27741a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","5b7fcb98a105cc63a02b4266e8484ae56972cd5eb1983ff19d2abdada5602f10"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2273a6697f7095f40bfb80c4fb7ffe241a6eb5981d3aa80f8d20acf60e16ea05"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8d6b4bbb8530bbd1a5bc7ba80ce8824558044e82ca6fbb29f8f6522293e7c434"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","402faabf10277f05e5e21317de0ee5f38099895f907d2f8c070e7894fd36c61a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b96c6402205ace499431633a4fd03a2aba9fe2d8c04c5c448bf881ce43406c00"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3f4c01d9cc7c35d3f7b314fa55d48b7529a09f04c35d79c06674e6a09a46c36d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","899934d8eaaf4ab4bc9d0cc4fa4c945dee3dddd6936f165c7c283decf3c42b33"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","391baa387ee0adcd2931ce7eac8e4b3003fb3a26b0c572675d12cdda45bf389d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f264e0766730adaa2740dae949a4eab4aee9a33f44b2f4e38e301ba086270369"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3b509d5ec78b1da5a520e987014297f03100694e3f34a7505d1191ec1fdf844c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","dbdb348f38061b5e893dc3109c73ddf02cf805f7c6b079d128d388c393bb18db"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","5eed2d4d330f601247d84e76896d329d944563b1e7b84515d5f686c6d61ddad8"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","087c837a960d66f8b7a88f2606caff82c567ca40ec7fd1231135a06d342988ef"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","34c6582424bb01739b919e76efb008f8560ed983b8170c0202259db6df98f8d5"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","ee90d8e188215a5c6e546b8d142dc04f832865f588f65c39131d6445d1576227"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","a89140290d078a44027a33b8a16dee39b7b61f7520594859a98da9b73177fed1"),
        ("1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153","fa5615be19589118c4595949453b75bfa1ef78f89e72ebd2047ccd706f42b235"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","9a7d6f6f2bcddd72f654b11c8349de3ad82f1aec4a2086abc8ebb3f0a5c7c2f0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","788e33ece36ad40d1d33e467628fb16a3f11d5b0e1438564c2f6a9a0772b5d3a"),
        ("11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9","b6fd98c4aff916e6c832dc3e57ad49c85348eb4326bdf214799731fafa0b7ebb"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","73b0087a8a7ac721a8e22a28cf489d5787e2a6dcefdd8e58720d1d31b17ee467"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d20f1216eb45d0cd54450a40a06afe906b33437d052638871edb22fb6c7df581"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8cb46018648fff7312c399e71e388efea4c3e65fb7bea0e46c987bb38e27741a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","db17c83ac1b1c66ee079796d6c116fb993a12eee9f0d76849fccde6506f42690"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","041f54dee07b1fc9b2b273e183015ae43e728e3b2b22cb071ccbfd8283521f83"),
        ("1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a","7f7d23b66ba6d68066c45e1c050ef03be75ccbd364e59dcd6ab2d5c76a1ff630"),
        ("111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403","b21dd7dcd6aee0b29d302177ceff01e7d6407ba13b4ba7e45baf72d7de8fa315"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","15b2d336d5f2181f14e77f592e6ef0e3bd095539db416224d0bfcbba5200cedd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","66c0c677347a1083c9f5b24dd7ba7d416292836f8c841898e73bf6cfdb06b3db"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3a618edde5213c7737a5b9ab36b333080a06a9783a02c8f32aac1dfdf052ba62"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","40d840fd2f69b70973251b4fa869c273f788be4ec4af45545fa8b904985334fa"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","47a1625b86a13e3c2abfd4dfac14880113279658126f5da1c238efa3f121ade6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","7c2a0522e9f6c86faf558c8592cff4868b90ff13d1c48cfb7cc1c37eabc02aec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","4256c22d9d2819595e81e5fc27e505d60b1b41600c23e7abef32dde2c8bd785f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","0bbd2f436b3265cda3441d72bc031ea31e452bc16e3f80947ef8251fa224e5c2"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f84e0c8b25546aec5191cc5ce3f17d0bd41f485c4e9b7502a497a6d88ca8f5d9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","533f9a84d79b6293bbffe469eef70c90ae735c8e6e395b0f574740d903d6c927"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","66c0c677347a1083c9f5b24dd7ba7d416292836f8c841898e73bf6cfdb06b3db"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3a2cf35280fe4ec90867a5086ba173ed096db208f36b2f4d2f4d346763dc29c5"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d20f1216eb45d0cd54450a40a06afe906b33437d052638871edb22fb6c7df581"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","041f54dee07b1fc9b2b273e183015ae43e728e3b2b22cb071ccbfd8283521f83"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6c9a3ebde74e7fd2eda4ae23e028b45cec59ba94a7a91e914f2a1157a24f1452"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6c9a3ebde74e7fd2eda4ae23e028b45cec59ba94a7a91e914f2a1157a24f1452"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","e152fdbdfe661f86c414ed74e093f579002d12fa245d349f3d2aeeda2010665c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","0e5412d02d33d5f83157392da58770728d22853ca7f42590c3d092a407e121b2"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f5469d4f8456fc793a7cf40981a10d33cf60e7d78dc290307ff8fdd19629fba7"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","80cfa73a741871c731e5cd00c3af3e557051c485f8302b0a2a4b926990bcdcb7"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f2df949274b49287ebc003b67fcf44a6a91a3a9851f4ee78f8354062c8d5a830"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonTotalResolver()
    {
        var root=FindFixtureRoot(); var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes); var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0,rowCount=0,calls=0,foundCount=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i]; var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path)); Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes); var raw=doc.RootElement.GetProperty("input").GetProperty("blocks"); total+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>(); foreach(var b in raw.EnumerateArray()) if(OcrBlockDecoder.TryDecode(b,out var decoded)) blocks.Add(decoded!);
            var expected=Expected[i]; int cursor=0; using var callHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            ReceiptItem? Oracle(string s)
            {
                AddText(callHash,s); Assert.True(cursor<expected.Answers.Length,$"Unexpected parser call #{i+1}.");
                calls++; if(expected.Answers[cursor++]!='1') return null;
                return new ReceiptItem{Name="Подтверждён",NameRaw="Подтверждён",Quantity=1,Price=1,Total=1};
            }
            var rows=RowPreparationPipeline.PreparePrefix(blocks,Oracle);
            Assert.Equal(expected.Answers.Length,cursor); Assert.Equal(expected.Calls,Hex(callHash.GetHashAndReset()));
            rowCount+=rows.Count;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach(var row in rows)
            {
                var r=PurchaseQuantityParser.Parse(string.Join(" ",row.Blocks.Select(b=>b.Text)));
                var m=r.Match; if(m is not null)foundCount++;
                AddInt(hash,m is null?0:1);AddDouble(hash,r.Quantity);AddInt(hash,m?.Index??-1);AddInt(hash,m?.Length??0);
                foreach(var key in new[]{"num","unit","mult"})AddText(hash,m?.Groups[key].Value??"");
            }
            Assert.Equal(expected.QuantityHash,Hex(hash.GetHashAndReset()));
        }
        Assert.Equal(5620,total);Assert.Equal(2426,rowCount);Assert.Equal(25,calls);Assert.Equal(297,foundCount);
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
