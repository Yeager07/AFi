using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptPaymentParityTests
{
    // Решения parse_product_row для промежуточного разделения строк;
    // денежные значения извлекаются реальным C#-кодом; решения специальных форматов записаны из Python.
    private static readonly (string Answers,string Calls,string Confirmations,string AmountHash)[] Expected =
    [
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3aa7ae932ef10c0d466ff3db84a25521739aca2cdcb6615e1bc2f2df45e40e61"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","ef330fcb26ccc1fec251cd7284f20f828bd374e4a4c48507813175ef81fbca5e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","58e5c1e2a118bc40e97ec009e4fdb5522553a31ca47f87a10e9cedbb042dc7f9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","8097b08703ea7d2ef653e6795c675349447669e1e5c460f0db6a541ea7a882da"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","38e3bcb2fb59875f7def82fca55f992a4f5e96d2a3515c4da8f6b01f5e928255"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","38e3bcb2fb59875f7def82fca55f992a4f5e96d2a3515c4da8f6b01f5e928255"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","18263db1bed6e1022976614c84c5557eae34a3f8bb5cbdc34c0ecb2075c6356b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","9ec2d4ea2e40019fb5fe2aff8e531eaeb7f73f75caf4dd55e2d8022623702ba0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","f12d1074b38753b57aa0f390c245d2c4721159adedb7efa4832e06b2c4e904b9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","18263db1bed6e1022976614c84c5557eae34a3f8bb5cbdc34c0ecb2075c6356b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","69d5f073a363c4d75031bb17b3eaa6c30c464274ebb328a5e2003a37220032bd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2215aa6f895d4660c526f9b6a913ff94959a307f1a77dc10810fc2cabc5a0869"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b3047eb1254687d185d2cbbd8f260961c278be128f58977b6467d2d51a59edf5"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","234ce543973d0690c4f466d837996554066db51bad16ef5855928a9ec02f6156"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","857295e3934361f10cda3045808a4d5311f22f1b854863ad76eb09b526cd6d25"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6fd4326e5226d31756a4d6815c02f0b0431c0d5b5408e061e6f48b8610d42c32"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6d8b571deda4af6188ef7af5f4e2258848dd410fd783fa9dd2dc88221fabceb6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","18263db1bed6e1022976614c84c5557eae34a3f8bb5cbdc34c0ecb2075c6356b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","acae751ef436ebdeb518db99ef9b4615359812847475eefd407ae0151a65f06c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c0204691a36adb74a1765867a74286df979d1fb5bdf969869dd1deb2d7104895"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2328ed98222b471246b3bfe93c480e011d86e2dd561d38ab31a9eb47f921f95c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","9bd9513fec9d9b1dc8a5e6c59e8696948624610cb135fca630ae16899086bcc0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","54d57f7e0cfd292a8d114c4fde0115fb8074287b9b9b73a8991e394b4a351c74"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","69d5f073a363c4d75031bb17b3eaa6c30c464274ebb328a5e2003a37220032bd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","18263db1bed6e1022976614c84c5557eae34a3f8bb5cbdc34c0ecb2075c6356b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3aa7ae932ef10c0d466ff3db84a25521739aca2cdcb6615e1bc2f2df45e40e61"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","f12d1074b38753b57aa0f390c245d2c4721159adedb7efa4832e06b2c4e904b9"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","26e8cc800d4a717abeab66a4e2b2a9fc6c7c24b17645ae81eab1979e7394a2e1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","26e8cc800d4a717abeab66a4e2b2a9fc6c7c24b17645ae81eab1979e7394a2e1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","985d52f2b4faa507b1cf728ef62339e44c6263e22b3c874fd2d4359f8ae4b7ac"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","b9a002ce891e437dd207b4b423d0889925c6e5df3c1c947d4cb4f56ca2605a8b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","f6568e4fc5f7d768c95422ebacea468bd23c415eb2f05d0e3d0b657099633c50"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","acae751ef436ebdeb518db99ef9b4615359812847475eefd407ae0151a65f06c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","d8ac32455124c08e524f60666b8d94a791ba52e67395747961b2f7a62df7569e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","20178e25e5ed2d28fe751c6534e7bf5dafa82ae4d77c0651bf15c9dc39b25d91"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","be93eb4ecd678ff63c963798a51677140a287608ceea115fb042b63905471a9b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","5cf68b988d6219a8b84c370f030cd15b2af5c439c883bdf55db96005fc174179"),
        ("1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153","","2328ed98222b471246b3bfe93c480e011d86e2dd561d38ab31a9eb47f921f95c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","614d3072e7da3586bc342f185041c9582d5cca71e16906a94288d5f30c16099e"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","a3072644dd106074e1bee650b3e15c6ca85d94ac1d762313223719299f1e4b94"),
        ("11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9","","82fa2da949d62ef39f93667c96b745dda4f26461fc3bc9f884dbc6c17d54ccad"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6965675b6d3d84c3c35518fc44294986429b0e8cca67ce2e9172f6fb1678f31b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6965675b6d3d84c3c35518fc44294986429b0e8cca67ce2e9172f6fb1678f31b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","e94a98f68d372632aaf66d928625b71be048ed2eb4a8c8cb6bac40ef33b93019"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","f18bf8851a76ea36d26b331387e28deea4c280ca5e6c240cfe8b678507c9dadb"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3aa7ae932ef10c0d466ff3db84a25521739aca2cdcb6615e1bc2f2df45e40e61"),
        ("1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a","","82fa2da949d62ef39f93667c96b745dda4f26461fc3bc9f884dbc6c17d54ccad"),
        ("111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403","","2328ed98222b471246b3bfe93c480e011d86e2dd561d38ab31a9eb47f921f95c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","acae751ef436ebdeb518db99ef9b4615359812847475eefd407ae0151a65f06c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","5cf68b988d6219a8b84c370f030cd15b2af5c439c883bdf55db96005fc174179"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","69d5f073a363c4d75031bb17b3eaa6c30c464274ebb328a5e2003a37220032bd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","685457d56a33dd4e66a236140bda6ee447a9c783499d9526bf6356a43d730058"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2215aa6f895d4660c526f9b6a913ff94959a307f1a77dc10810fc2cabc5a0869"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","7f6a73afa4c30af4ae61f8ab50463e3065bd2835b4947f071176db621c078e6d"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","81e077f2e37a2356c64b27d5b4c8ebb7e76ea2d635fa8f8aefc43f94d0bddfec"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","c0204691a36adb74a1765867a74286df979d1fb5bdf969869dd1deb2d7104895"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","666af68af45fbac1875fee3061aa19dc32bb99ee80a2d72ff9578f9e050035cd"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","acae751ef436ebdeb518db99ef9b4615359812847475eefd407ae0151a65f06c"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6965675b6d3d84c3c35518fc44294986429b0e8cca67ce2e9172f6fb1678f31b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6965675b6d3d84c3c35518fc44294986429b0e8cca67ce2e9172f6fb1678f31b"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","3aa7ae932ef10c0d466ff3db84a25521739aca2cdcb6615e1bc2f2df45e40e61"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","74e3d772703a1ead47c162dcc7d9cc3ad11d71c11cec005527104c8084fa7bd6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","74e3d772703a1ead47c162dcc7d9cc3ad11d71c11cec005527104c8084fa7bd6"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","26e8cc800d4a717abeab66a4e2b2a9fc6c7c24b17645ae81eab1979e7394a2e1"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","306b63b0b80b44bd5792a15260170b12b88f5d7de748f3364da9048475162ff8"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","2c8ac7ad4a7040704df009e1596501b0008fd80a8f892e00e27d3342f976d3e0"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","857295e3934361f10cda3045808a4d5311f22f1b854863ad76eb09b526cd6d25"),
        ("","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","","6fd4326e5226d31756a4d6815c02f0b0431c0d5b5408e061e6f48b8610d42c32"),
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonPayments()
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
            void AddAmount(double? a){AddInt(hash,a.HasValue?1:0);if(a.HasValue)AddDouble(hash,a.Value);}
            void AddNullableText(string? s){if(s is null)AddInt(hash,-1);else AddText(hash,s);}
            foreach(var row in rows) AddAmount(ReceiptPaymentAnalyzer.PaymentAmount(ReceiptClassifier.RowText(row)));
            foreach(var type in new[]{ReceiptType.Transfer,ReceiptType.Terminal})
            {
                var p=ReceiptPaymentAnalyzer.FindPaymentTotal(rows,type);AddAmount(p.Amount);AddNullableText(p.Line);
            }
            var product=ReceiptPaymentAnalyzer.ConfirmedProductPayment(rows);AddAmount(product.Amount);AddNullableText(product.Line);AddInt(hash,product.RowIndex??-1);
            int confirmationCursor=0;
            bool Confirm(IReadOnlyList<OcrRow> _)
            {
                Assert.True(confirmationCursor<expected.Confirmations.Length,$"Unexpected payment confirmation #{i+1}.");
                return expected.Confirmations[confirmationCursor++]=='1';
            }
            double sum=doc.RootElement.GetProperty("expected").GetProperty("total").GetDouble();
            AddInt(hash,ReceiptPaymentAnalyzer.RetailPaymentConflict(rows,sum,Confirm)?1:0);
            AddInt(hash,ReceiptPaymentAnalyzer.FallbackFinanciallyConfirmed(rows,sum,Confirm)?1:0);
            Assert.Equal(expected.Confirmations.Length,confirmationCursor);
            foreach(var type in new[]{ReceiptType.Products,ReceiptType.Pharmacy,ReceiptType.Tickets,ReceiptType.Fastfood,ReceiptType.Form,ReceiptType.Terminal,ReceiptType.Transfer,ReceiptType.Unknown})
                AddInt(hash,ReceiptPaymentAnalyzer.HasRejectedOperation(rows,type)?1:0);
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
