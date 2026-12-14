using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class TextNormalizationParityTests
{
    // Только агрегированные SHA-256 по четырём результатам на блок, без текстов чеков.
    // Хешируются длина UTF-8 (Int32 little endian) и байты, в исходном порядке.
    private static readonly string[] Expected =
    [
        "31d30fb1ce8b27e0493f5703cfdd3814b18b8c5b1123dd9c07c88faa071e9154",
        "36253a56ef3c3068533efe3946c8cdcb94a4ae9ed8ebdf491ddb08df9b261030",
        "90ea2c342cac0a8f3c152e6f954d8387feb27fe9f2a9ba7d722800b8b7c67090",
        "d303833852be7b52a62ff199b4467ed0812d09dce6754c641d84c7cb6803333b",
        "c2a9b65213d5b6b4d7d301b88cd35d23bf975c1e6ce1894ff29e82628c48ff23",
        "f92bfa35caa46221635321137aeb9b9cc27a9065a4b625c7defd5c6acb12e7cd",
        "a360d1f517faf3786e94daf89ce014c9632d76140e8f50eab5e5e96aef99f140",
        "ce311496caddd45b30b1d9ec1f84656aec520b3399cd9a36092b45e75ae1e9b4",
        "3f205edadc39d76d6e3a3389d78177169bfdfe0d717762622417b63cd2ad63de",
        "7be97c1d32465e2683e0b6ed16236111151a386e5edb77f32c82302b28d239bf",
        "3399938ffefc049bcccffb1900e1d54eff7c33f814fd9a8f80c26a7307d19060",
        "0867da8c00d151b421e5505b607cc4dc9597c2f3f02cab849ad55ab1b6eb593d",
        "5295933cfe54718fd0d190241f3b32278bd9b06feac40928069f979427254a29",
        "42ec8b559dc8973ddc7d715da902edaacd43cbbea6a7bcf258fbae77a16d420b",
        "5d2e664ea8291c8eb61be49b1562893ab2cfb322ac662fd13245760a981bcb9e",
        "5268ff4bf864a0ea3d83fe2c47331180cc6a7ec5b094b706898a7d096847b550",
        "a8a53c32aef206154157e5a0f2568f747bf9d0f5dd5a1fe11dacd82ecc88bc8e",
        "2432e75d23ce0d575a99f611f0bf8a70542780ebdfe4e5a379c6c6bdde642e0f",
        "85b61f9c904cc931191d39216747e12c4f9895074ea445eb2e394841b5ecaa8a",
        "a1bbfa256122c2f4afb21cb71ba51ed32eb75c119c00ff7d34078df643a6f5e7",
        "0481b11d095e20200a3a69010d95f0c7a604f3d50780c89e47198749515ca4d8",
        "06e9e1613ade35f427589d49915000ed91aa10cb26ad8f5829de199b6de4dc78",
        "0549b09ccf23419a801ff050720eb73e25302fa47f77741cf598aa7270654e06",
        "98ddc088d738b1886f904e9579ccd7bfeca1642a448439283905bea5b55226ad",
        "befc49cedfcdf6fd6cb278ef92a196552911a2a80e544a2044506e596e9c5400",
        "03af70625a4e8db77998f46c41df09c189143d5676320349e4d4ef4d799a0bb8",
        "a5542fbc59decec280968ccb10e7127a2d480653e15e5e764af7108e50510588",
        "6e8c27dc2a9d5277fa4a6a2bf4e87e4db6790ef1038538208ef48bccf5fd5e6d",
        "8dbc05392727fdfcb5e820ab4330422f13fa33267466aa59b0f3597c8f0652d2",
        "b8208d0f54a252ee2d2c4177519a8db4cffc228eb1f13636dde0b8fe3565e0ba",
        "67b5bd4735b41ee208eea1351265998ea238bf3939f8da190d9f69069fb92cb1",
        "fed288d7862e5f0cf5e8d00f030b16a97c89d5a15aba79291f53b1f95b426b6a",
        "b2fe47602df2f1bf294d23b3613113397b2e10a353f46e95dfacfed017929f5c",
        "1677c7d632e8637e0163fbfc16a770b34ecf4fab5c0abc1482926fbcee527c22",
        "589ea9f982b3048c918b9b1fbdf6ea5c2188ec64de709630d1f363f0fc0cfc2a",
        "ca33319c5a9b7b12afe073f0dc12316f3aa8c29454399d8d393c8af2b8c90b6c",
        "50894f3abd6d02cdc1f83c884e9c74fcbd0c1ef5df5d46a3b0f631be073352ca",
        "b04bd1b696cc67c461bb3091a311e33d59c20b89a677c01a6a3f95b9a6510c3c",
        "d685a9a4e5f5b2550fff0af7d43ff07ecf61ef56f4157cdaf9a819aa93591fdf",
        "0dee0af8238e280626b97a67189178aede21c6a7fe56defa23e750b615c11021",
        "8814b5c4cfac3837c4cccd6c5f0b5f9b7baf8d4f1634e23a95795d8cf8c8df0f",
        "033124b2d78c39df8092587e840872722a674d6e7fd68fc254075eeb6080aa4d",
        "ae2dac3bfdc3016ec3d2f0d72c4a66d9ae0be72a4adb846445cf0b81605a1e11",
        "a21bca79a2fd8ddb2623232099d9e46e29514adc148aca743984a27817c80b2c",
        "35b4def6641ed0a2c46a797ba97e1e513363054cdf61ee52e96a472b4ec7eaba",
        "d55ee79de3d116628d90e585749655a4c6d00b365e63cd53fa56b8c35ef2ba31",
        "319b4c000ec01ac1bfee9d33817990fc047b18d62272ba7762f3eb8db48205b3",
        "4c62f439211763e333d2192d3f644cf390c5bd82ca97eeeee0c9233ca45e8f88",
        "abcece3f6f2b8aad6ea2ca8d69cb51db314a458a6f5bc71b56ca06906f133d15",
        "05ea9585abf27e3e334a8daca3544e0cdecd59eb5b8952c28cbc82aae2a52134",
        "06429fd8994695f9c678635251e8b9b4d66205bc18c8a495b8e286174a0c922b",
        "edbb7df2a3cdc02ba4ba7700b29935a0ad44c5a613641844bc080afbb76df8cc",
        "7ba05227bec7eeb10d5fea3327c2d122f3eebb389dc981ea574b79e77a67ce6d",
        "9c4d519e852804a0345244f52fca0b7904025599f435efb1f680830f52a9e60c",
        "fe5eaef1f20d9f7bc513610b15a754d429a3c7ed481af978f04251e89c6b7e41",
        "321bb9198818a3be8646581aa02a5dc7f1069b21e9ae3b9bef436d2c4d0d9a11",
        "efafe5317d76b7bff73ab8117d233d8b2c47d272410273fc9cc54a5373597775",
        "313a6a4f675eacb70fa41e5e8e261343b8e4adf166f4933cb6b4d29c7abb5b2a",
        "2c284552346fd1d26d84d6efc9940730c3a636a2a0e4a48e37fa2b7b00192425",
        "4cf0dacca1bd5e67b0483bd16e95b11ac791fa917054acaff651ce3f23b1e9b8",
        "c66887b9d91b7833676d14edc8f7ef67a6ecf7e51cbff9159ecb00fd82865498",
        "340d1abdcfd094c3d6fed52a48ee906538d021d71872a5bd683e3ef10c43e523",
        "9c4d519e852804a0345244f52fca0b7904025599f435efb1f680830f52a9e60c",
        "a78d14800006cff60767e0efc4a6dc1b111a72e052eb46014d5c760a65c3d076",
        "280a39ed5dad8a8508c639f94f61aabf027ab7b358dc5480ba8afd207dcbf57d",
        "c228446169091aa2bbb4e8bb534f1fd3a1fb721bf65ab023dadb1b7b8d48e154",
        "57acc0a79cb10dbd1b5aacd3530f562ad1b2108cecefea81a6997464ce3e2666",
        "57acc0a79cb10dbd1b5aacd3530f562ad1b2108cecefea81a6997464ce3e2666",
        "909b227eb4a0875270ccbac578afeaf09a7c9e504d7473e2bcec4d705783e52e",
        "dc68ff3d15336ec6944ed2ab7612fca66fe81524a052f8aa9b8e5e5b842e61cb",
        "63edccc960232c49aebcaa7e705e429feeb0b17e6a929f9cd454eafd1cbc75cb",
        "f4e6c79799467dab162a395c5dcaa314753d476f52422de95812b2249398a943",
        "e8ae969215a16628f86fe1a18d00678b994135d108b617bbe67fdbe581234180",
    ];

    [Fact]
    public void AllRawTextsMatchFrozenPython()
    {
        var root = FindFixtureRoot();
        var manifestBytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(manifestBytes)),
            "cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", StringComparison.OrdinalIgnoreCase), "Frozen manifest mismatch.");
        using var manifest = JsonDocument.Parse(manifestBytes);
        var fixtures = manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73, fixtures.GetArrayLength());
        Assert.Equal(73, Expected.Length);
        int total = 0;
        for (int i = 0; i < fixtures.GetArrayLength(); i++)
        {
            var entry = fixtures[i];
            var relative = entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            var bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),
                entry.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase), $"Fixture hash mismatch #{i + 1}.");
            using var doc = JsonDocument.Parse(bytes);
            var blocks = doc.RootElement.GetProperty("input").GetProperty("blocks");
            Assert.Equal(entry.GetProperty("blocks").GetInt32(), blocks.GetArrayLength());
            total += blocks.GetArrayLength();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var block in blocks.EnumerateArray())
            {
                var text = block.GetProperty("text").GetString()!;
                AddText(hash, TextNormalizer.NormalizeHeader(text));
                AddText(hash, TextNormalizer.NormalizeVat(text));
                AddText(hash, TextNormalizer.NormalizeOcr(text));
                AddText(hash, TextNormalizer.CleanEdges(text));
            }
            Assert.True(string.Equals(Expected[i], Convert.ToHexString(hash.GetHashAndReset()),
                StringComparison.OrdinalIgnoreCase), $"Normalization mismatch in fixture #{i + 1}.");
        }
        Assert.Equal(5620, total);
    }

    private static void AddText(IncrementalHash hash, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }

    private static string FindFixtureRoot()
    {
        var explicitPath = Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");
        if (!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "ocr", "fixtures_private");
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        }
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found.");
    }
}
