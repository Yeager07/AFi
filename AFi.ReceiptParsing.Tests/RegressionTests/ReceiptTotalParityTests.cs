using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptTotalParityTests
{
    // Решения parse_product_row для промежуточного разделения строк;
    // денежные значения извлекаются реальным C#-кодом; решения специальных форматов записаны из Python.
    private static readonly (string Answers,string Calls,string Confirmations,string AmountHash)[] Expected =
    [
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","1481725cdbdfc5745073fa67a845f6aa8abe16781926659e9fa329b362599dc7"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","80f3ab3e12ebe6c29895fbdb179db46922a5c4d70fd94be69adea84e6e79edc9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","37227a187a2b3de47801fdce229a547aa19aa7dfe5fa2924805c1e772a91bb9a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","cf578a96d3a722a60d41322c4d0ef8119e0af0171504801a74f88364d2cce878"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6511d354b1923d75ba27f28e41a6c94c037fe35a6a8f8ab2ac82ddf94fa5d99b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c6f852680273d21eb6cec08cd63728684a1f53591946be885d27c0a0479a4a63"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d498a67c65b51b89c264ddfdff06790ca6e3192f2c4c1efcd121cfe99aa9b4e3"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","da3da86b872fd965cbf831b15bfc7c1ebfa00094319b125606f6fcc97827bc3a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","bf93d84b968005d16ecaf628a0660486334aea8fba8a0e04fca5e42ef355bfb6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d498a67c65b51b89c264ddfdff06790ca6e3192f2c4c1efcd121cfe99aa9b4e3"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","05ae2942ce99ef10e154330ea2323d31caa1499ded66ba2133f5c36ae537976d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e3578069dc3a30a49c330890624cfe92f4c0df3066d95d1b389e45d48a75b067"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","82ffc3f611ed2ab86e764d563524f63b51af14d20d86e1babee15e414eb30925"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","24d71c9a06347b95cc3cfa499af3e2bca947930b5485fde1a060202a7d8e73e0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3480a50d098722ab3412ea68f38e9d75327f4a54e0ea3590978cc477c4eb9d98"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","869b7e98340620d2b41cc4de220b81941d94d2758dc4a508aad4c959586af725"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","P","eb58f095d2224bd289113b5767b58133e00c5b51a5c9b1724ee5aa611ee7cd2e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","57a544e9c6b0d0015663bc565ab7a6b16a0d66bfa675a81a0c68c9a7dafb108a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","P","03b173bb0760bf7eb3065160884f59e473088b26ebfd177392b16bb9ecd9deb2"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6a536db22b4da520f87a27064e9fff4e2bab7ea22c0c70aa2584dbebfcb39306"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2a2dae2ab177ee66f141907bad1d4f2382590eacd0fc1a8b49e5f777ac8a3171"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","pT","13c1c4c150e93f4c8306b82e43755f3396c3bf8f54144c321bae6b88dca5feca"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","838e5b967e200a47eba100a22a9f169e23b849c07a7e793a1973eedc175dfaf5"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","0a1ad8e33f3d60ecfa3e9429c9b4476642e5c14c33dc2b9d7c9ec15026f98b72"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","1fbecfc6a43be58cf9a01bea4e3454574dc6d9bb43c62b2bf19767c97306b36c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","431ea4a37d970d93a6d39bfb91e11faf47840085626b67af93ca425398f1e691"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","0671dfaf32e47e99b84eb9e6e5b0f0f43fa227b54346a936c1dbc9d1b0b63e24"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","807599000f5e23f18d2a2d4be5af5f4d20f540461b3290aa4a766a6ae74a1096"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8d7add5858dfc272168b7166a05ba1097f334399dcc32445e2a670c482c87574"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","29b269478376f4cb05604767df341413e93bbbebffb531aa3ade6aad1d7d46f0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","628be7ec8fe01e16836aa76917050f2a33fa4e6ba5fdd9991f51d3615419d57a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","deecd9bc6481f976afe38da5f9efdca885fda6bd051034e7714f8d9d246ebc0f"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6921cab7b31e8bd763c2df46c2f317bdcd6359b5e09de33f611c2c932183e77c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b68c61196741885a417e9cd3631032467150e5d5c2e846375804fe42c403c225"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2f9e1f0fcf33b6ed6af54763ff1bff1f448cb579e4db019892702b36a4ebba6d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","0db5dc6c4fcf8c87f72c431d702ce77a29cb2d58cb09eedd0bb3ce9dad0089aa"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b7ef50b7f5f0b7ce7dcfbc4834592f27cbe71970f8010ccab341113f2de4f909"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","910189e698c06daabcffa03bd537d12e11fc149442142b990abddec65dc5809c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","1299150bf000c3020f971d53c612293b41226da050d6157a75be242b5cb27d25"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","7ca0b0768eab6b3be0019247a920b0244a70f8e9bc4693d4f937b63e7f652696"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","35729e32cbae7194a1d8c84e23c78fbf542724b45db8cfef29cd9be315387999"),
        ("1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153","","89cf8a832e59aa8d850c57734fe823a21ae651dc55d3142a9295975747141732"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","70e7b3b29c604c3dfc5469c81299b3338e137da420487342450579ed323e9f9e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b96631bd558f443c4f5f6a21262745833f9e1485bb0e389c3e1b0da8dd52d27c"),
        ("11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9","","99139f90a035132a42ffa2467f3067a949981f534da3562555c2ceaf218bd107"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e51746e4873e94e5ed0640e8ac92b3d00acc7fdca1da5063aae2ee43cdc4bcf0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c0b8a1f9829234c2af98f589c67f24c1c90657d066d6f98af2402942968fc546"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c34d66442e5838f065d626412998c54f2cce0e6e80a2e14eff9263c2ea37f474"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","a6f377ad2a221025f8f3d2fa53e2b938fbb5b4209b199a27b92a755a70843abf"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","97cc245acb487505c3fb1193caa35f0a7a10938ccc1a1a8c68ac5337349cfe3a"),
        ("1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a","","a2a8879823c06e1daf65b6bc1ba76497916d95a0c01348f21427e190b1f0c71e"),
        ("111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403","","89cf8a832e59aa8d850c57734fe823a21ae651dc55d3142a9295975747141732"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","59c35852560758b3d063a8429c47dec15541c4cbfe98758deec4469bf32463bb"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2f9e1f0fcf33b6ed6af54763ff1bff1f448cb579e4db019892702b36a4ebba6d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","0a1ad8e33f3d60ecfa3e9429c9b4476642e5c14c33dc2b9d7c9ec15026f98b72"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","05ae2942ce99ef10e154330ea2323d31caa1499ded66ba2133f5c36ae537976d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","82ffc3f611ed2ab86e764d563524f63b51af14d20d86e1babee15e414eb30925"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e3578069dc3a30a49c330890624cfe92f4c0df3066d95d1b389e45d48a75b067"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","pT","13c1c4c150e93f4c8306b82e43755f3396c3bf8f54144c321bae6b88dca5feca"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","0fb5f8fe0d04007d76ce0fc2b6b02803749d2fd8185f51677703e9c6dab47eb4"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2a2dae2ab177ee66f141907bad1d4f2382590eacd0fc1a8b49e5f777ac8a3171"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","279926fb103b8fdb559ce37f9121978ed497375ff3ef74428575c9a969aace2d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2f9e1f0fcf33b6ed6af54763ff1bff1f448cb579e4db019892702b36a4ebba6d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3484a9459dd2099ea5bc0ad5cc005f2358e3847aa97d4a3d418729ace5658249"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c0b8a1f9829234c2af98f589c67f24c1c90657d066d6f98af2402942968fc546"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","97cc245acb487505c3fb1193caa35f0a7a10938ccc1a1a8c68ac5337349cfe3a"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","1fbecfc6a43be58cf9a01bea4e3454574dc6d9bb43c62b2bf19767c97306b36c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","1fbecfc6a43be58cf9a01bea4e3454574dc6d9bb43c62b2bf19767c97306b36c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d498a67c65b51b89c264ddfdff06790ca6e3192f2c4c1efcd121cfe99aa9b4e3"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","854b1781f3e3bbfab001ada5a1d34d6cddb90bd02e1adea8a2f15e1718e73fbd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","bf93d84b968005d16ecaf628a0660486334aea8fba8a0e04fca5e42ef355bfb6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3480a50d098722ab3412ea68f38e9d75327f4a54e0ea3590978cc477c4eb9d98"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","869b7e98340620d2b41cc4de220b81941d94d2758dc4a508aad4c959586af725"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonTotalResolver()
    {
        var root=FindFixtureRoot(); var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes); var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0,rowCount=0,calls=0,discountCount=0,specialCalls=0;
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
            // Повторяем независимое подтверждение скидки на исходных блоках,
            // как в полном group_into_rows; зависимые товарные ветки пока не подключены.
            var discount=DiscountTotalRecovery.RecoverDiscountTotal(blocks);
            if(discount is not null && rows.Count>0)
            {
                discountCount++;
                var copy=rows.ToArray(); var first=copy[0].Blocks;
                copy[0]=new OcrRow{Blocks=new[]{first[0].CopyForProcessing(discountConfirmation:discount)}.Concat(first.Skip(1)).ToArray()};
                rows=copy;
            }
            int confirmationCursor=0;
            bool Confirm(char positive,char negative)
            {
                Assert.True(confirmationCursor<expected.Confirmations.Length,$"Unexpected special-format call #{i+1}.");
                specialCalls++;
                char c=expected.Confirmations[confirmationCursor++];
                Assert.True(c==positive||c==negative,$"Wrong special-format call #{i+1}.");
                return c==positive;
            }
            var result=ReceiptTotalResolver.FindTotal(rows,(_,_)=>Confirm('P','p'),_=>Confirm('T','t'));
            Assert.Equal(expected.Confirmations.Length,confirmationCursor);
            Assert.Equal((double?)doc.RootElement.GetProperty("expected").GetProperty("receipt_total").GetDouble(),result.Amount);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            AddInt(hash,result.Amount.HasValue?1:0);
            if(result.Amount.HasValue) AddDouble(hash,result.Amount.Value);
            if(result.Line is null) AddInt(hash,-1); else AddText(hash,result.Line);
            Assert.Equal(expected.AmountHash,Hex(hash.GetHashAndReset()));
        }
        Assert.Equal(5620,total);Assert.Equal(2426,rowCount);Assert.Equal(25,calls);Assert.Equal(3,discountCount);Assert.Equal(6,specialCalls);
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
