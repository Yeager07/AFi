using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class TotalRecoveryParityTests
{
    // Python group_into_rows после восстановления маркеров, до последующей обработки строк.
    private static readonly string[] Expected =
    [
        "328a88fc89e790651ac6db7c0929e78511a3470c02b4b2f0cba95be6c2676e82",
        "979def25826a7fb59332ead19eefaa179835c1d5f622248665bbe6c2be4c1d33",
        "c3e95d7023e4c496a3ec71fc59ae2206cf0e2b70305494562e31f0614f4a797c",
        "037b6018d26072cee58b97a79053697bb5d2667d8951feddc9cd8d22005bcd3b",
        "255179da849baa08b4f8ace027c7758fd87a7e653e5f0a40a0a638628b406eba",
        "f985094365465ccf889d199e113adeac300037c65e41f1dfc6e6d92c3c3724d5",
        "8012a26e83dfcaa15c56606bc81c21b6e6c66ae50b9f7550f8f3bf2eecd7775a",
        "a89e502d3df64ff0d6e07342c0e2e6e522d427641211e1f4e75857c904f2a691",
        "edcd60c0cb50863733bc9b2a4d2d536c50432e7ea52b2a145f1f190151d96442",
        "60e0a500262ec6c56e360c2045ae1ca6d1760dc0d53644ba4c7a0f1ec46b8a2c",
        "2565bbf2584b143dd05e492ec7cd67576df6f19d53a26a9ef20ea97dff017114",
        "ae4e99cc35d5b72db678b056df6b26c3df99dff6d034d3d40cf772a866135cbf",
        "5fd8df7545135db0fc03bed63b680a16c0c1dd847a3cc79103f23bf359ad95d7",
        "547eece59587a8daf1c9490f3e8a5606a6596763ead32c8929d7e85246feac11",
        "c6b45ef466d4d230769e7eefbd7a42225f43b8b3511e41ab604b9682343c974f",
        "92815990436903af2cbf484136e2092e039bd5303342a9b83cdf450e25e27dc9",
        "10f7744fba60ac839f1d883795a9c0533b7717d457d1351e872a76d241cbfc51",
        "05ea9d99b9fcfa062069d6c8bea5c1c5e42e4489e6d4885d2ad47f31d94590d6",
        "17a128e977b86f20072b8bcd5fcd56d9f9e96f94d0a39a23046f868e4181498a",
        "763bd4deaa9509ed5f5383598954ec5ad88a05d23e26c732a0d59531216c1ede",
        "3ae1973d339556b760e78826a4fc615f7dd210a218f7350acf617944c6f373d5",
        "ddedf029aa9b535dd548c6457e452963db28567e0451d0541ea8bb884d42a14f",
        "75798e57ff999ec9c1095df992baf9e7e7e202abbcee76156cbaeaf41532c1a7",
        "1e51f1847e1a8f6a4c05fe36588a8dd6158e824d66362e21c52b01f4caa42623",
        "6ebc3e8b4779ccfe1f8fa8cdc1fb836b58a29e6fe1512f1242d4a06d90f2d4d7",
        "f35ec2ff12e77d31d7a8849ff822273a4da3563e39f0b14a3d660b84025511f4",
        "2765712db317e38423fc38dd7703b54e84283f98b1dcccc777e5541b2977398a",
        "a2b6dcb1847ae529c6c7f49af7f752bdfa6e985f3396cbaa2e549c71ff84319c",
        "66abea3ba48ec225c530ba50641620cd375071187917e313037debdd246f6481",
        "e0982745673059895e65595e0f5c74f22a1fba201dc3d140530855d7c24d68fc",
        "ec3401b48a8ed4f0b7b16f2fc452ec0b15718bacbac0981681fc96aef84d8895",
        "98ba40b3a76a120b42e727e1bda868e382bd5c94a940dd12f1509ef461608f33",
        "6badf3ea6654ff5475c883d9ea418730a7e4c5a25e2c5fe8c26b0b234c6fd075",
        "31f4874ddd211b3daafc3b1094c8705069c5832eccba6a54016ee29fbbe40174",
        "c46b01c9cdbe54d436715b53f3e08581849a9ce567cecfb72f0b1706416b6dfa",
        "2c12b86fb66fcc43a69e8bfbc6e3f766bc885b2874e3ba249b6f6926debdbead",
        "e0522222580c125b169b5edbca1b479016ce5366e15aa16ce7dc5d6b25c7c8d1",
        "5f1f98db60548fabccd8619a90f532c7b20c55c6b5d850b4c49caf6448044b9e",
        "85ac76befc573bc43c08b180bec0494c8d55f876e95803bdb9aafe72c719b9e5",
        "b9fb39209d554caa62c0705aa8bd582c4539c9a4f741cd52abe72b32f729b368",
        "5c9e420f823e06d95d0b8dfde88edcb0e1bb6ddd35d8292f9186b296a3f6e267",
        "93df2c302cafdea47a17bb501ef78b858c43f3652ab242772a927e4103a294bb",
        "cc3f879c3553d8b25474d4c9d1ab5f195c285ffeed07f5931ad5a16aed0efe0c",
        "3cb9077800b29b7309892adcac1570e127b4868e64292286c423dac13aa912a3",
        "69ee6bed11f97d83830cbc33db1693da535a7d7b43595dd42d7222616b282d05",
        "b83e6d169d3ba434420de8aac1a2c8ee51408551fba58e8fd015aeb0fe4d7acc",
        "704194ce2c28b6077616901aa7614165a60fb0e273efa752e0824fe7e8504d3a",
        "4529d55e58293103703ac3eb853ed4fe24f19a24611aaa4f7473924b366c7f55",
        "f936453c8d3cc84fc5277e99d95de3a5cbab7f638d716990596b8108d5312809",
        "1e6a55554b8551a06b5e2c83073f5b7a99f8ed67dd0afa0c86adaa370c2c2145",
        "9baf7164ae3e8a3ee39a6d48fdc07089b3224b02c78eacc48a581b62af3e9208",
        "8e2511bc0be23de44188dca984153c0d92088de72c58415ecaee3e59418f19c6",
        "abf27b0945d717d97cf1c423860bd2e35ed20317d2c0a9bc6ab28461ef27a94e",
        "cd6fb8f57d5feb39dbeb9882b1df576c897b7653a195fc1c3737d74761af202a",
        "5c1ed35d39fee11a0d1c18811b3f97aaf9398e09735eb6efeb52d60a4d540f40",
        "55cd3c40c539bbacfada2922bee54ee6e4d1292274b6a2993f5ef2116cdc5683",
        "18594039a77070b13ccdbb51b63b74bed8cbba8de47b768e63332771b1db5753",
        "cee85d7b3367187a5b36b27cffdd821997dc36f5d6788aaf070ccfd5a84fcabd",
        "44f74d1f1ff3d7948ff8bdcd4ab37e6603f6644eff05a62074d23d2a41c21c0f",
        "3654f4b138c9a8a2f91e01b47beabab6bae9c29dad48b8835579b1e3b461e4c8",
        "439e8355f2c5239a231dfd2ae9232e2c036a0a722bc60020de20630cfce8a239",
        "b26b317aab9c704f6249953f4c39d6790a28f93d6aeafad796bccb8eb6f4458c",
        "cd6fb8f57d5feb39dbeb9882b1df576c897b7653a195fc1c3737d74761af202a",
        "8340c4aa7a54432c5e100f2ef5f055937bbd38a5d9d1b2659aa7fda25bf276ed",
        "28a01a2d0464c54a5814f3492567fd7330cb2fa9894781ead4332666014072aa",
        "f64e61871fe486de44799201ef16d87bf0b8511d40a4d8dd2580def1de72386c",
        "60adc86a0cb47e183e5838aeda3169fab44fe4a6c3a7c5e5fc33e0b461d3f513",
        "60adc86a0cb47e183e5838aeda3169fab44fe4a6c3a7c5e5fc33e0b461d3f513",
        "fe2338f5b69bd88cdc722ac7fdde4a0ec51b163df98b947c25a80aea849f3195",
        "514529beb7e6330a5e5825a895fa7be0ffaf3f86ca8b277dcd290e00f246fa35",
        "80a806835f213dd4f94fcaf1c786beab5a3982106f873a8e66c13462aa377a6a",
        "9534443bcffad8ca43638ef7f1f0f2c6c8cd8f323e7943a2b918a457c193cc5c",
        "3fec81134a0e7e7a92910fc2bcba51a12e0318f7617b98b5dc9af0f733b0a914",
    ];
    [Fact]
    public void RecoveredRowsMatchFrozenPython()
    {
        var root=FindFixtureRoot();
        var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        using var manifest=JsonDocument.Parse(bytes);
        var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0, rowCount=0, kept=0, recovered=0, confirmed=0;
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
            var rows=RowGrouper.GroupWithTotalRecovery(blocks); rowCount+=rows.Count;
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
                    AddInt(hash,b.MarkerRecovered?1:0);
                    if(b.MarkerRecovered)
                    {
                        recovered++;
                        Assert.NotNull(b.TextRaw);
                        var rawText=Encoding.UTF8.GetBytes(b.TextRaw!); AddInt(hash,rawText.Length); hash.AppendData(rawText);
                        AddInt(hash,b.ConfirmedTotal.HasValue?1:0);
                    }
                    if(b.ConfirmedTotal.HasValue) { confirmed++; AddDouble(hash,b.ConfirmedTotal.Value); }
                }
            }
            Assert.True(Expected[i]==Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),$"Total recovery grouping mismatch #{i+1}.");
        }
        Assert.Equal(5620,total); Assert.Equal(2411,rowCount); Assert.Equal(4957,kept); Assert.Equal(6,recovered); Assert.Equal(4,confirmed);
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
