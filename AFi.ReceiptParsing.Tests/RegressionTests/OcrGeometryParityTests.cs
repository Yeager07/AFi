using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class OcrGeometryParityTests
{
    // SHA-256 вычислены Python по геометрии и порядку блоков, без OCR-текста.
    private static readonly string[] Expected = [
        "cfd5bff380e7a1a8475dc5025b87e1e9a369d4b3b515cdb0477c173519662e2c",
        "185475d05d4a24fa6600607e32829a1d9dc5ca8ec1f173d04d097d39edbd443c",
        "267f18ebe423e971a40dc37f297f72152d8ca079de2687ff5e14d3da00e66706",
        "0357e539e7887b7da3bbfcb9b5969b3c9cdf8b20a2a3426541295f1fbcdc38be",
        "fad324f08cd277870435f0c308dc633942231d781f4430a87b81af7045f4df37",
        "a049d02efaf539bbc3339ceb6a9fe15318884d44b05de1807e1ed2b382200e6d",
        "172325b065613a3b23b254b9a5c7c439c1126e0fab5c5acc6c486e2adca3918a",
        "40d54d6083dd373fc353666b49e63b809564360ed914a5b4f501fa092c059345",
        "d3b5e4e09252637038fddc38319386c9623206b2b74ffcfe81390c2a07136700",
        "8f42a67ecc1190bf1864236c7147c443adda12c55a5b1dc4bdd81960b3b2f2dc",
        "60f28fcd9ff88fb3920f0350b5e945e370737f982142ebd1e399e3faaefb550c",
        "e215670da6d8e6b59e0616cf7cfc220f8114cc3f8f962930d951991151aa8327",
        "deff1592b5c34f5698d0e179ad4083bfe76e59ddfedfa0184f314280bfffa588",
        "2a90f6feead5c476d6eadce99a29c84021a36879ecb4eb91615f58e5f02cd64f",
        "47460d73f171348af378473fd6a4d58407cebfa44f4bca7a7083fb7f1584b529",
        "ffae5be3838e8c9831d603fcd8b33872288bfc7705aa6b3d7444c92e5fd7520d",
        "686478af9c6a395e72c4eaaa5c823c58b8b304290c79bbe3b26c08296430a34a",
        "ef360b9f2b70ba4dd7f01497f19e10a74c03b095cb189ad631c6b895d014fee5",
        "c9b198e37fb84f2e13e57116ad62a8d5a8b8036efc33dfdd1310edb4f212fd59",
        "e5620d27c95090ff7f8025a035f985f58e5fa0da03436024696fdb4664b346f8",
        "260dcc3d6d234cd5f69f291e920b945e9f83bbc687cde9ff7ea44d64cb6f388c",
        "381887e15460bb17a4bd1ecd248dd157be58822a800a10bfe28c750ca9af91db",
        "5ba120517b1bb2c88818f01f7b0f4aaaf440ed81d9a84dd55faed1e7ef420837",
        "b44ffa3e960260c6f589a9bcb06a21b1b184d6a59cc12b5ce2c09d0fbccc6385",
        "0bbe23bbdb113274a184c430826e49d069f265351bcb9dbc718514403fbbcc0d",
        "2997f05d0e9ce779c914a544e12c5a61a5ec5229d8f0cc085e5a19b04f31ca8d",
        "3736d89ef1960315c8c30d4dde671480d639c7907728e0f552d5fe70d4a35e8e",
        "b11bad3be7353bfe3b057faa4c43faea0a3baf2d80667779528c0134faceb276",
        "944f4d2d07b7e2fc55e382d4292db7d99723f530840caddaa3cad8d34e481de2",
        "957bcce84d301699917749d78284e733eb6f8d5e9355b567b25b9a67f1ebfe29",
        "8fce6a9862a019ac2acbc48ce02ab49a8dde1b7aa0d048cf50b282e467f50d3d",
        "575feab86ff08fb89775c6da854fa6f84d74d322a4ad719ef9be9a57386580e9",
        "c4cb811dcc594f2b5a68ae3861753b5470d37f7db905351c38dff0632ca4f09d",
        "df3c892942585ac559d668261948ed6b78d1552078249c1076b2d36414f469af",
        "5ad83e956af1d2991dea299202c90c549bf297039da15e06f877aa79a97ebb05",
        "113175735e20afa87139c2ab9cfd07065df3c89b59a1a7e5c54a9291aa2490ef",
        "4188a20523369760adb75a559e6bd98bb7088dca5a59d718dcd7a611be64fdc6",
        "0a1b06088979825938fb0e8702c98973aa9c815699cd54636bdb95f4717f5021",
        "fc5a925d81ef04be2a48bfbb37f181af4e1aad50afbf8060dc31a6a388f45548",
        "6c1029bd12863fefb28e102e81b6aa6471634b0c1a36cc116aead64b2cc60c70",
        "2bfc6458aa4886e5702d2f9c8bf8da632f9ceb9867aecf5aad840aeaa7edc87e",
        "34ded51e9ff723d01a3c9b6f924bbe7e9c784ca156e0add722f6cfd862580d65",
        "cea2d5d85034fcb7b62edf41fe1513eb7feb2ff3af36541fceead7ce9e652ff5",
        "68dec17a5ba016cdcf7ba50a129d475e0330a53075423f5e50b4106668a25495",
        "3da75a73e6e1d223ecfd57fa88f41ef56aae31eda93d09295d410f805a13e02b",
        "c6e0cac1d1810435587a98a0651caf94a783f4554058758f087ffe9c680bd393",
        "6eef6eff6a3774b7c5627adb4b5c05de513781e53facb03a665bb29ff6ccf47d",
        "1286f2330b984eb5ef1d7a0812176bd4f386ec4104acd130ee31e979cb2a8985",
        "b7d6b682d7ff871e0be140d10efc19d641446b7bf908b9b4814020b82bbb463d",
        "907281674613bae0753c20edf3fd5e8b64bc50bf16967130a729ef19093aee93",
        "6d9ed793a85520ed1ab9b255fc29c75a85290837ffb3a4e5ef48448cd3da7c79",
        "9a34523b09c2f250812ae34d309d49d8028d56d0eee4b27e738a36d0dc6f6717",
        "f2121999b0e1416ec653b019c4e182e5ed1c850c6f95f315e86c8616e853b541",
        "938cc8719f6f07d07975c4037f2482b5bdfa1ab872a6098ff1f6db63fe39458a",
        "182933e80b1dd715a15523a68114f125c3705771527e931baffd8aa82afc85cd",
        "a922102ecc42c8d808d77e24eb3f45cf92f2421ff6b1b8a591578d221c0d4dba",
        "fdb2e431e070c12c4fdf8bf5e304a8ad7c56688a7300d308cd8318e3481815e9",
        "6841cbe8b8b7ba2d9f2175acaad3c9ace97f58b8a4239abd5c0ac1d9c471915b",
        "9d12ef776603e071503a695f799670a525b43d99c335aa3113d8d5e9f2428c2d",
        "557d1fcc1a5fb922465774626615257b957941d4451da775542b28493e3a2937",
        "8985e363485266f1155c2c72527f1e63accacd3566da1706da6ce25355620c74",
        "9628dce633741bb2398a3d9e6dc354d82a364e00be944cd3c27748fa38667e39",
        "938cc8719f6f07d07975c4037f2482b5bdfa1ab872a6098ff1f6db63fe39458a",
        "cf2ee3c59f6a77f335e08eadeae2bd42496df3c9e39a37c57ff375a88728b4b5",
        "cc06da6fbfb9b48b7d722be71a4edcfa4ebcd73fa6d3876820073ad5693a871e",
        "2f6bee5319d70e54dfe4a1852123a08816b26cc8dfa312b03291dc0a34986b7a",
        "ad2f52e8b0ba121ae22e64516a553501a78e7d86ae3994803a3a9441cc90478c",
        "ad2f52e8b0ba121ae22e64516a553501a78e7d86ae3994803a3a9441cc90478c",
        "42e210b944ddcb51ec5912836431679cb9a5d8e97c900c2745080d6f7c81e7f2",
        "86c65c01007c4bdbd99f1594ed6aa23ea48c0ca7daa5ef7fd53161019da5dcc6",
        "54897f0f39e6d20f0083ecf384b109c5bc840360cfd13697e246c14948c1d1dc",
        "c0ed497e3209c5795a224eb6e2c5404149e24e064195aa7a70cf5550f0b8e04b",
        "3a0b0ce7fb51ac7928e500fdb027b67fed0b5dda6bb62b5dc5bc89eb7b7d72de",
    ];

    [Fact]
    public void GeometryAndStableOrderingMatchFrozenPython()
    {
        var root=FindFixtureRoot();
        var manifestBytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(manifestBytes)),
            "cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",StringComparison.OrdinalIgnoreCase),"Frozen manifest mismatch.");
        using var manifest=JsonDocument.Parse(manifestBytes);
        var fixtures=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,fixtures.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int accepted=0, total=0;
        for(int i=0;i<fixtures.GetArrayLength();i++)
        {
            var entry=fixtures[i]; var relative=entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            var bytes=File.ReadAllBytes(Path.Combine(root,relative));
            Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),entry.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase),$"Fixture hash mismatch #{i+1}.");
            using var doc=JsonDocument.Parse(bytes);
            var blocks=doc.RootElement.GetProperty("input").GetProperty("blocks");
            Assert.Equal(entry.GetProperty("blocks").GetInt32(),blocks.GetArrayLength());
            total+=blocks.GetArrayLength();
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var valid=new List<OcrBlock>(); var indices=new Dictionary<OcrBlock,int>();
            for(int j=0;j<blocks.GetArrayLength();j++)
            {
                if(!OcrBlockDecoder.TryDecode(blocks[j],out var decoded)) continue;
                var b=decoded!; valid.Add(b); indices.Add(b,j); accepted++;
                var g=OcrGeometry.GetBounds(b);
                AddInt(hash,j);
                foreach(var v in new[]{g.XMin,g.YMin,g.XMax,g.YMax,g.XCenter,g.YCenter,g.Width,g.Height}) AddDouble(hash,v);
            }
            foreach(var b in OcrGeometry.SortByY(valid)) AddInt(hash,indices[b]);
            foreach(var b in OcrGeometry.SortByX(valid)) AddInt(hash,indices[b]);
            Assert.True(string.Equals(Expected[i],Convert.ToHexString(hash.GetHashAndReset()),StringComparison.OrdinalIgnoreCase),$"Geometry or order mismatch in fixture #{i+1}.");
        }
        Assert.Equal(5620,total); Assert.Equal(5550,accepted);
    }

    private static void AddInt(IncrementalHash hash,int value)
    {
        Span<byte> bytes=stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(bytes,value); hash.AppendData(bytes);
    }
    private static void AddDouble(IncrementalHash hash,double value)
    {
        Span<byte> bytes=stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(bytes,BitConverter.DoubleToInt64Bits(value)); hash.AppendData(bytes);
    }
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
