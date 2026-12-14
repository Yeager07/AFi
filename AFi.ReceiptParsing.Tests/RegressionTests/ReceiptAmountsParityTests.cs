using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptAmountsParityTests
{
    // Решения parse_product_row для промежуточного разделения строк;
    // денежные значения извлекаются реальным C#-кодом; решения специальных форматов записаны из Python.
    private static readonly (string Answers,string Calls,string Confirmations,string AmountHash)[] Expected =
    [
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","dd05f312c89c0eab179eddd0d6a9fc72b01108742a07465000a12b48bf9c6034"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","00b14d069d168340d1dd4a4096c7ae4c15fc1a8c8bae9a372880bdeef3b499db"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b3a43d9e0dec88f71483efa52e8b76944def054475b0ffa5d684ae4b48358a16"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e90280cb4896fc9dfb8eea1e320e0b7dd1e75a58d55c30e10fdb1c8e2c951d39"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e5b6a18250a77425f9164f2117d966fe3ce587eeb9212070e64ef3465199afe8"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","a2edca9db8e48e0d0d99769b614145229c5d233bca5b8dd7b892445090e6979f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8f47a936dca2565f5d9210bc3b2506fc7c5f6ea84e5500244121404e7bc16f79"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8e9be2c9df79ddabd15a66b82c54a6a738762fea25de8e067b940599466c2655"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3f91cc9b931fbf330bf218f3a9e7375294912c6acf0862778c758527ff022e67"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","96551dca932f9de30ad7ebde3d1d16cc843d1c8a7f31cc7f08b6573625e83f57"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","f38ea2e3eca7bb1cefec23514b5f462bbe1587f76897201bb4f1d6541cba6302"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3525f22d446b7240d2e7663db4a3198859387d601639852e809ea13752935a28"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8ebab724aa6f8dd40299e47b0cf6941f242453d3e449c559dddc496653896a14"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c8acfe15efa3757aee57c056399ba653d4beee2dd21a4abc415ad4215c4fb48d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c3450812ac33cb7d24336917eec9bd81850d85cbd4f4ce82c099a1e87a19615a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2a4042bb2bc7d0318d1b3c4e9020429a43faa8ad9d16b834fee5bd0aef48e859"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","P","5593d19c1a60d2811efae3e0dbe9acda1088e283f8fb0eb3e4772540d5a93d53"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2dfd148f99e1e3d3e4df1015632ae4cb0bed4042504e20e775bfa0c0760b793a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","P","0e7ffa8279df02216d01b5ddeda6681701d60a6b06cbc524098010651d0fc06f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c2a5ad4534e60c78f8ab3bb7ef380c1cbb1b8efb2e532e29a7e497650b1af53d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","9c000cc263af7093e272a76580f26ca54c50128e8a147ce215dec5217c132da1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","pT","abef45fa37ae6d41696eb1f05bb84deca6b7b947534c809b749501f68119d14f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e528776c6c69b0af989475877f40ff2114a8c806b9351837ee6598d3303517dd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","4530f8e606120efe93ee99a91a216ef577f9d5b416e816091573ee1ae43048d9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6521f3bcd0b5c7ddc31fd0dd9cc1bb6824be2a901a6850ca9469f104d397bd07"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","9e8d61208048c03d932f0fd21f8f3d13e31be95db1e24b2a13702c6cc844b13b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","798b2a6bc8838025557bd359f49581b99d9eab823e91a2497c01fe0398942274"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","bd6c61de3fffcefec8920d99f95689aa5be0bdd5b7e218faaeb70849d185b22d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","fdea15236455f85e5dc08393184a030f9cc0ff1214b208832565c59eb3792fb1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","5fbbf1fa4b9055bc346ca764741b26f0c3237047c7194dec81e959b6d1ba5aa5"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e04842506f873c3622de5b7ec4ddbf65cf36b444d23b5d098d53c970a1908d8f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c8a4784dd169aee0a540a06390a98932a3bf204e4d7608aec9b8142431ffb4bd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b79fb887d7f7225d63db37b3498c9b894c65eaea41c0e322a132bd29f31d507c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","13d95cb1317a100e5d4f1a770f6b37e4a0fd3ac8f25714f724aafc36b5292c2f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","ef2b9bc47681f25ffe52f6065061a8aad1224bbc8ae5f70393ed32a6764c9f4c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","26662a2fc4a08b7604798ec8799fdff3d7341f6058ed6aa6d9b1b12a22b88964"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","4323390dd5e07408c41da286db0a8f0c88e11d1f5cac1d528183d1e215c4431e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","5ad6ce6e7e60788b1c9bce5a9f52dbaa14f26524a6d2980887fcf5fccd6f3c99"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","59c30a40d3b03d710daece9f75882693720593db96a50a779e868a6578b66559"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d4e9f59e5a6fcd0a800ea1b4bb4d279b90b07894d608df9e3f5b0dd0c674d985"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","a775daed8a5ec789528ccc084b52b2ea38154c961dd62f7646ca643a0b8248c7"),
        ("1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153","","a9e1f4361908da51b5158906adf719493414a4782b789abcda3bed3791e13136"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8356fb00b1138c60128424e7369bd866d14c8ce79fb49a2d6a7815df7aedd1cd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","67d6243fd70089ee46a76bf7ca13073e3bf2c3f267268af21907ac64d770736d"),
        ("11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9","","eead80ba5c7590fe8563f3e0021cd3f83211da629b8963ef898fe77a06a044d9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","9982c37cd31b8f5b309a44fe9918aa0808988289997d8ea89a254b18080501a1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","a7251475011846a11162ef6ee81b19909d128b805147ac378e64b73fb770641b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8d420f3d1066544799dd94205c43fc44e6f45d2d89ea16a4be0a45024b66a2ff"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d04f5a6e654f951d8a0ddb6e35416f3cd60bcca0a8cf1ff7c5833ca385671c65"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","dc8a4c34b8df79151d6900d2d31dcd51476fec895e018d44e23d2e25f254f3c7"),
        ("1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a","","f83a5c47c4f56ed33e75cf1853503ce3a2490a3997c1d8d18d109411a67c68dd"),
        ("111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403","","a9e1f4361908da51b5158906adf719493414a4782b789abcda3bed3791e13136"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","64ba1c395dc6046c45647dc2417b9a56ff9ff33e363093b7de0a86c99d635a99"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c5b2d476b2e00448b293244e93d8fb813a2c79b12276a20effb2d6a8c221225a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","15857520b2a35030a25c891fb86670a814062b93552a8f04eb6e12a723cd4e40"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","08fa30432f3c752a117338cb3a4c9ab94d8d736734e9a1c47e9f7729e8882a77"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6609ad6c21e75412667feaf1401b33ea2ce24c8acb2271b707239b57fccbec5c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","65cbb3a826a5051c994b5cf9a148713f01ca56ea80274c3abb63930aad1cd103"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","pT","b98ebe20cda8667ede4c93027089357a40b5870eee3d16081c4dd3651af4172a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","671a06d7e4265636371d41926dead2e9248758176cbb09e50eee4a6caad57eec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","076b64c0d53f5da8ea9066f7206b8b69f9955f4163e68ca5b05aa9fa4b01fb19"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","5a3d29d149a439dc1c68b3ef8d6e4a583c9e941930711c42c7f685f0630a5d75"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c5b2d476b2e00448b293244e93d8fb813a2c79b12276a20effb2d6a8c221225a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","21d3114902a2beb413ac18f1c2bbd42ff3b5889c464aa98dcf4bdace4105d0fc"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","bb000e6f23985d425a621f77f896cfc666d45b62f425cfa912448d1d0188e14a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","dc8a4c34b8df79151d6900d2d31dcd51476fec895e018d44e23d2e25f254f3c7"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","04a594b30dc2c4580317bec31de76222aa4448836a00b748631c8e8c54d7da2b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","04a594b30dc2c4580317bec31de76222aa4448836a00b748631c8e8c54d7da2b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","54a492a77e9f95cb1934a53ce3904fb336a3eb115b68e5c7c72c4b218278d6d0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","71723145f3109ab26b18d1054b4b88b06b17d01ce3207e512c895754fa21c0bf"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","41ba1f29a84f82e4f5fe25122f77a4e20dee838ea2d46b95250a2666780be960"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","92e0be3fa641bec7688f443319a5d5aa326bfcdda4f5377eaf79e846483ceace"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","982e0d0b8c3c41d71c6658b781445dc4381154e41ef9e38fa7cb30a9b0ac835d"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonAmounts()
    {
        var root=FindFixtureRoot(); var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes); var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0,rowCount=0,calls=0;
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
                var text=ReceiptClassifier.RowText(row);
                foreach(bool mode in new[]{false,true})
                {
                    var amounts=ReceiptAmounts.ExtractPrices(text,mode);
                    AddInt(hash,amounts.Count);
                    foreach(var amount in amounts) AddDouble(hash,amount);
                }
                AddInt(hash,ReceiptAmounts.IsCleanNumberRow(text)?1:0);
            }
            int confirmationCursor=0;
            bool Confirm(char positive,char negative)
            {
                Assert.True(confirmationCursor<expected.Confirmations.Length,$"Unexpected special-format call #{i+1}.");
                char c=expected.Confirmations[confirmationCursor++];
                Assert.True(c==positive||c==negative,$"Wrong special-format call #{i+1}.");
                return c==positive;
            }
            var totals=ReceiptAmounts.ExplicitTotals(rows,(_,_)=>Confirm('P','p'),_=>Confirm('T','t'));
            Assert.Equal(expected.Confirmations.Length,confirmationCursor);
            AddInt(hash,totals.Count);
            foreach(var amount in totals) AddDouble(hash,PythonNumeric.FloatFromDecimal(amount));
            AddInt(hash,ReceiptAmounts.HasAmbiguousTotalRow(rows)?1:0);
            Assert.Equal(expected.AmountHash,Hex(hash.GetHashAndReset()));
        }
        Assert.Equal(5620,total);Assert.Equal(2426,rowCount);Assert.Equal(25,calls);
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
