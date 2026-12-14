using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class RowGroupingParityTests
{
    // Python group_into_rows до восстановления маркеров и последующей обработки строк.
    private static readonly string[] Expected =
    [
        "6cba9fa4589337c3cfe092595dc5195086e75b4ff41a320b6d72c92dee94c890",
        "bbb3675ba0a51147d097d0abaa84496331061f9a0b208d4583d142da479eeb68",
        "57bbc0fbd69092f21394970ff59ef205226f205e9552349631e82f2a7be399e7",
        "8499917354efd631539cf37dc92a82cfa568ece8c723e06f675bdd1e6019fbb0",
        "4208fba1e39636a986d09fcc00c4240080e3b78e79383709c585a6918b3461e7",
        "5f5ecfc4688afaaf4e37484f728caa7f959e8bde1c941b0545af65159d94c9b2",
        "bcb38798920656616a8a70d243476b4c1431a25a1e661fce16143da581440552",
        "44c78324d475fb8657986d270781d21c58df129606af2d436809a811f596dbaa",
        "4747fc8408a7aa2c1f789f034bf179280033b9e010d68cff1178f74f59032d22",
        "3adc2d42f904ec1ef99fa67ad1270f4544851b2e06062d68da551c7997d32378",
        "570c15ab546b8aa21cc08026c1cde8ea46676d81860ea446f6b0fcf81f37b97c",
        "566166fb1cadf8e55fc5d811c4494eaa3e7bb9c86c4e17eee7c9efc3670a095b",
        "4318464460c23f2e089a60c267d70dbb5f0df6038307e2e8d742e6194170eac6",
        "a63467a9dd78135cfa96d7fcb681351617524fd73dc568536b09d996ae57656a",
        "f46c91fffd5803ceddd9842d290fedb0453441f3454ae03ecac7f98c9d910c7f",
        "ca85cd79aa202620efea45498e4aff72605a79b886c4b93d35d80db301bff0fd",
        "0b4aca48a85d20723c5ea2d84bf12c702e4cdd558618df4e3f69f9f8edae23b0",
        "421888a43714b1b957d3c81ede878aaffcb4571828adf5b8c28a27739bdf8dd5",
        "ccf1d3487593b04a7f68a8c1dcc88e5e6b0f92fc565c913672e61abf1cdc44db",
        "e28cd9f92b75a8cd4f04fb34c7083c058d2fa469c058d08342084bf60142d93c",
        "30ed41376f72d1ff7aef4e2297ae9363b39dbabfb306477e1cce60c6f2b28a67",
        "9ed8b07ea50ed282bc4fcda6b7125da2c9e5e8c9747e9f67c1b3aafc34b43fb2",
        "1e7078b3f521905dc80f22f0c3324bb6ceb618688ccf4eef5a769907586cf033",
        "8826e1d1dd5dcb5131d0cdb4a8b8de2c48795fe85ad707f1347e0e0ac75041a6",
        "3f3f065108ffeefcbee47bd68dad2c67416a17caa5d837b2ddcf7040dcf4fae5",
        "15e77eec68194ea00a9aee548d830f0d112fdf644a0f82364dfea4e71ffb66fa",
        "d26309ab4d8aad8bb3eccc99763745e9e4eac85704e83d1966451d83b988ee0c",
        "f13fd6b3440a0dab6153103f870c70fb5e6919c34f4c11b72e471892efb5e181",
        "82634114f02d928c114d33e68a1ee066de2e383b50111e4f85279c7d4d43ea84",
        "61f10e252e791a3515c964c2aa0eab6a5e685cacb75254f37f2461fce2fd89cb",
        "2316774db373225cc295eb0abbf986c9f2a4540ff25ada99970f01428bb9bf82",
        "992f7c0119e56a787daef681d1ed96ad415e508031e5cf3d8be364c08325a431",
        "c7b83b23368758d56cd8e5aa803fa81fd7df3156b11ffb67848636c3ab3972c3",
        "a516f5f8fe22a39d8324edc5d6bf5f91cbb817c63e00bb633ce2d8120bbdbadf",
        "fcb1096efae3a2c8f480d8adad10faf2066a54a110598b660acc480f17899176",
        "e584903fd7de0c61af40e0922fa1c63cb798f1d0453d1391220fd8be373604ec",
        "7c2a68c40bd2d3ee230daa9358e487184011431a22d8e26bfd2d0626384dfcd4",
        "569d3fb7da514213a2a23ed333676c52f8ef34859180502f933924bcca3175a8",
        "65dfca167d1425596511dba8e525b178bece7a07137505c0e7ffbf58f023db31",
        "875064b103101acd8f494b453ca0dc5c5c4b3f497358bed8a98d395c6f7b3d10",
        "96c2151d63e4c6fd0ad58de5a470fce1c8074527b89ea941c43647504e01b2d4",
        "83cab58429b963c7b730a768ce20760c22aa50f51e67f7088c04844118eea1b6",
        "6d0b1bff78b34c653151631094a95f6772cfe4f2ad5c710058a972a72bb4f2bd",
        "34acc9704b25785002a551e44e6446bf08d09ba01a98f51d5ad6fa9312b909d7",
        "bad081e9f1d470a738ddff86278c0afbba2f8be072cbdc042659d011ae343b63",
        "67d47e263d7f618d3cbd699a5d3f22f18e7e773f56bb62b6d62c7ee8e326c991",
        "14c5d4cac59c49505c3b67c008e13fc96d8ddc1c0aee2862a7a34be3f3a5e924",
        "d289b384054fc399a81e1fc227ce78c4f78a9e7cef9fb386ff7aa4ff73ae2a6c",
        "e183c319166de9a8e6f6cb493110d7f254ea7ee928534bdedb55e72573833b5c",
        "d3ede8cec7897fc801bffa79faba7117ecfbb6e506c12dad6a3d161909337373",
        "592df3acf473a1d5a7c94af9aae69deae59c184170a9435e39c2bafeb6c80506",
        "cd7cb76ed2d04ab5cc2713b2de4c57cb08bd5b93f3c25a62454fbaa5cb824547",
        "86c3ad250b40c5c77a49ee9ad14ef950248dd69e27200207f0cd56722f76a85d",
        "d23028f24032d5cb3e92b54b2ceca2de24a7fa58565f3f7d700916167465a3c6",
        "4a61b79118887670a5809d9fac8e86f83659f41b743ed7bcf5dcce85729bb9e3",
        "47f6a9aebc63345b1faccea00e3c65ed0b1e75ad142411afbcae4ddc3024d6e1",
        "1062c6affa75af6c3461154de94a19b4b3eb035fdeb9080d73f0926cc9be6f0c",
        "1b4ff48844758067c3f92989bf54315d032ebfaa1d5167f8e1bfb129a2b994e5",
        "707f04e53c17d1c9dd492dbbdaa680d088b0896745485aa5b2e49c2de557e24a",
        "4833aa7755753662b94391c0d5cdcb4a9370a29d80a5bb5f9bfef5e82e9e8c95",
        "d433e6f5e00a66de97348ab9ea3795835d9db50e8460fa163997b291198a33d5",
        "edc5f63d7b5ffbecc00450e6c367605917ca9d751f70daccdfc8717dce98b20d",
        "d23028f24032d5cb3e92b54b2ceca2de24a7fa58565f3f7d700916167465a3c6",
        "9b018ca301427f8a794c9f9b8dcf3d3bddcb6851cbceec93114488877b42d2da",
        "6a0fbacb6dbc28ab89c417fc030eb447fb56831d92b87d7aad0b376828889a04",
        "e86b2f6be2548c8049bc5118f66acb6425c32e9bbb4d945276030104f863b141",
        "5cddb5cc483e53178ac84269f509ee42423e405c233e4c99da100da3d1ab23f0",
        "5cddb5cc483e53178ac84269f509ee42423e405c233e4c99da100da3d1ab23f0",
        "4b2eecae6c36a99bb40db655904e069ff87d3f84e8fe19fed39f773f07e3af3b",
        "2a1b50f7e90effa1dba2cb601b9c68c573d7a281a3682ed6a37cf78186972d32",
        "2a376967643f00fb3b75e7983caf2c6224ca8caa433262e5fc0fd928cbc3d1a4",
        "4c2d227443236a38fa74c35cce61124de40d3abb9cf510be755e78b71e69eb91",
        "2468276c3e3feea901fb502ecbd8b552fc7e4812434573fa4ccdc7b553261e00"
    ];
    [Fact]
    public void BaseRowsMatchFrozenPython()
    {
        var root=FindFixtureRoot();
        var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        using var manifest=JsonDocument.Parse(bytes);
        var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0, rowCount=0, kept=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i]; var relative=entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            bytes=File.ReadAllBytes(Path.Combine(root,relative));
            Assert.Equal(entry.GetProperty("sha256").GetString(),Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
            using var doc=JsonDocument.Parse(bytes);
            var raw=doc.RootElement.GetProperty("input").GetProperty("blocks"); total+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();
            foreach(var b in raw.EnumerateArray()) if(OcrBlockDecoder.TryDecode(b,out var decoded)) blocks.Add(decoded!);
            var rows=RowGrouper.GroupBase(blocks); rowCount+=rows.Count;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            AddInt(hash,rows.Count);
            foreach(var row in rows)
            {
                AddInt(hash,row.Blocks.Count); kept+=row.Blocks.Count;
                foreach(var b in row.Blocks)
                {
                    var text=Encoding.UTF8.GetBytes(b.Text); AddInt(hash,text.Length); hash.AppendData(text);
                    AddDouble(hash,b.Confidence);
                    foreach(var p in b.BoundingBox) { AddDouble(hash,p.X); AddDouble(hash,p.Y); }
                }
            }
            Assert.True(Expected[i]==Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),$"Base grouping mismatch #{i+1}.");
        }
        Assert.Equal(5620,total); Assert.Equal(2409,rowCount); Assert.Equal(4951,kept);
    }
    private static void AddInt(IncrementalHash hash,int value)
    { Span<byte> b=stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b,value); hash.AppendData(b); }
    private static void AddDouble(IncrementalHash hash,double value)
    { Span<byte> b=stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b,BitConverter.DoubleToInt64Bits(value)); hash.AppendData(b); }
    private static string FindFixtureRoot()
    {
        var explicitPath=Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");
        if(!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);
        for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir is not null;dir=dir.Parent)
        {
            var candidate=Path.Combine(dir.FullName,"tests","ocr","fixtures_private");
            if(File.Exists(Path.Combine(candidate,"manifest.json"))) return candidate;
        }
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found.");
    }
}
