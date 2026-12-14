using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class FuzzyRankingParityTests
{
    // Только агрегированные SHA-256 результатов поиска, без текстов чеков.
    // Хешируются длина UTF-8 (Int32 little endian) и байты, в исходном порядке.
    private static readonly string[] Expected =
    [
        "225cc81beaeef8f169763adb668d6020e8c5af953fb1556743ef59f721d948f9",
        "cca4de2f968c0394e09c6ff03d2eed0056466e49e38a45c36331f84e75b43b48",
        "52055f8ca14287dbccdc4497d25c554de690865598456e1669351c89f79d2e13",
        "775807ec726ef0444f4c06299fa61cb1f1b3ad438549865682cb43aaaed27e93",
        "b1f73be1cac257f1e47d3beaf94bf3f98d9051b206c5904b16eb7dc4fc6d2b74",
        "9e7177586ca029c9d26ec84d81702fd7abbc3844efae7abf416f1f636bc84c47",
        "767e79e59c8e7c6226be05b09aba68966d40e5cfd84f7181c305829379594685",
        "014091189c74a4e3dade6ef9954a0e1b4f10cb7d1d6226ea818b5d673fd72f9b",
        "9b9cd24ac67d0bfbe4d01288759709445bcc21632fa24b8609f2813e363d0e8c",
        "767e79e59c8e7c6226be05b09aba68966d40e5cfd84f7181c305829379594685",
        "6d58c28abd573da209987878c0a1b22884b6ea833f3489c46f97634e697bc5da",
        "88cc0d234b2fdb56d3b3c6665e8760ccadbe190625d495b528e49c19c2f56e43",
        "e11e07280dd3d7ae1dd8a20ce4ec19f6fc5bde94598b2b4b8fe4e8cbbdf9026b",
        "05e0691960ea7a7d4e9967214b11fbf999135e5619cedfd005905a1ed71773ab",
        "e32ba248987ff42e536fdf48bcaed63cd67e0998de081b8c14a436019bb325c4",
        "aaa120e6e8b4ec24539e746fd2defeb3ebe489b0816f094022bfb9f00a6f7bb3",
        "f4819c7376ad0bbb73266c696d813a5eb26fb82853ad067c0a510e794820fc08",
        "25926101df4d0010414a1bca370a8d43216c2a7eac06ad4a63020cbe2dffe9af",
        "9d668c3127639960c37ef1d5fd58a7b69b319f5e726ae3cf9cacbfdacf85c55e",
        "b926f7ecbba9702df7912456c7ee737428202eb88df6a23d4556c45cbedad88f",
        "d52a5a93e221fceeaa8b1cff29f04c96d1f21a3a972f1a201a09b6e4d35e8e24",
        "f9cba078e2c794834d865a1abb7fab55b80854a44b9cf05926612e728b535d18",
        "1a4425198e49c36396900d33fb37e6753d7d08b5f0ddcc1a51f084c1b6a8f8b0",
        "903e4528eb9b44105c4fc9cc6fbeb1bc77afac90f9b2ff6a0906d7caeca492c2",
        "ee1060f03bf4fb3eca820ce749f721634bb799bd432a200a2dc426462f34bcf4",
        "f43e3a614aaa02e185ce72f22968c707c018013ec2320e51cf0c54306f677169",
        "11ebc8de436c025da6026765866cfb28e946edbaed801260bf55d37b40953b35",
        "8da6214dc2b1e35070f6da30b49a4317aa04c70d164a1be631c949314ca0651a",
        "ea76a2c4bf4b271f3d1b9a75628faed4efa2901bb662587a44f0b029e0563158",
        "c31a54d58ecfc8193cc680f9bfefeae2aab58223893c05eec738f45a1a7fb865",
        "3ed908ac6109e5bf56593a2995502785416eb03edde8c94311c58605a8b128df",
        "94c74ac79589dce3317408bc35ba324de82e73de2f9c046a1b05a9625439367a",
        "481ae7c88eb02c6f645ce0b73fc7cb1fd21beb66f213b4a429ee68ff78adabd1",
        "6e1d74701dee33d71937cfad40f3413eb0bcfd2af90f3dccd37c559735f8c7b3",
        "9541dc58e31c74ae4e950fbf416fbc7cdbceb2f8b3792e8023e3169cdfe3f75d",
        "c81c53f425a610a2e5dfd65268289278e81fe0225cea7409961be02a7fe76ed5",
        "1b4edd71091884c89d7e0c719b277cbadedcf9bf754774afe4c5a16b53f89a8e",
        "f9a99845cf1c9f21606d069e0d4c3654f24e3092a173708f5607009798925272",
        "9b52fd0a58e9b95ea43b3226d8155019fea5b0fbb793bb8f6213e50ffcc4a401",
        "e0d308a2645e1fd615101162caa824033d45674a24fc39ae6329f6ddfb0567ec",
        "a61265b81a26b9133b6c10d50419407adba89aa976e57ae50dedd4f203af7e31",
        "b4d70f9646f5204dc73dfc713a221d9402f922a2ae6330f05fe2feb097e652e9",
        "0a079f1dfad82d5ebc517c27399029c0a7f278cc3e772b077ec606de41835dc7",
        "5ef39fc4f9e64b834a52c96975796ecb0bcc165177a4f36ca72db4297cef8bb5",
        "2d89b80437bb18e2cd9594104887416fa4e3c0e1b3afa7703c46f560ecf24ea9",
        "014091189c74a4e3dade6ef9954a0e1b4f10cb7d1d6226ea818b5d673fd72f9b",
        "ee1060f03bf4fb3eca820ce749f721634bb799bd432a200a2dc426462f34bcf4",
        "957178d9885c1c24f1edb855a92503866dabe4848b60df18e811dc538ca7ee44",
        "27bcc5eb2e82d575be4532ffbc903bc6f102e533765665a0f10822527801861b",
        "aaa120e6e8b4ec24539e746fd2defeb3ebe489b0816f094022bfb9f00a6f7bb3",
        "8cd44681c8751838b1142707f4147a7650909dace0755bb765636e81794b55ef",
        "424c1b662222b5cd88de58f0ba600dd04527b530a37eb764857778a8fdecba62",
        "aea59d9f735ada6231f94bce2fdb7243267c300be9d1ae905a6fc61a0e415695",
        "5f4cc10a86fddc2ead0a6ddb1a9db146814a2e32a9f8787c0ec2928644f4e5b7",
        "903e4528eb9b44105c4fc9cc6fbeb1bc77afac90f9b2ff6a0906d7caeca492c2",
        "6aeec5a2c3dafd61294149c03addbef23b5727c6f959ebda1b263255ca9fd98f",
        "0b743908409158777499f8cab84e198f536ea273a4a2baee201847646b912ba2",
        "29b7271afff1e07892b1c0b3758d579387172f9f338dd682b83431b96045edde",
        "1b872167e99061932ef31ed2e4abc503b32b436827699f5d4b08cf9d13770ebb",
        "eef5fee9fa40bca8e03ae48754700081a4cc8f31f3f255d79ae77535e0d96ca8",
        "9b9cd24ac67d0bfbe4d01288759709445bcc21632fa24b8609f2813e363d0e8c",
        "bf19d6d7a3c51e3ba141305aa01127a037c48370054f7c8381d2a73cf3e28ad0",
        "5f4cc10a86fddc2ead0a6ddb1a9db146814a2e32a9f8787c0ec2928644f4e5b7",
        "863e622ecf7d8980fe9b517220a3b1990c52e7c3d790857ab9aad5d3c25c311f",
        "ee1060f03bf4fb3eca820ce749f721634bb799bd432a200a2dc426462f34bcf4",
        "aaa120e6e8b4ec24539e746fd2defeb3ebe489b0816f094022bfb9f00a6f7bb3",
        "ee1060f03bf4fb3eca820ce749f721634bb799bd432a200a2dc426462f34bcf4",
        "ee1060f03bf4fb3eca820ce749f721634bb799bd432a200a2dc426462f34bcf4",
        "767e79e59c8e7c6226be05b09aba68966d40e5cfd84f7181c305829379594685",
        "014091189c74a4e3dade6ef9954a0e1b4f10cb7d1d6226ea818b5d673fd72f9b",
        "9b9cd24ac67d0bfbe4d01288759709445bcc21632fa24b8609f2813e363d0e8c",
        "e32ba248987ff42e536fdf48bcaed63cd67e0998de081b8c14a436019bb325c4",
        "a61265b81a26b9133b6c10d50419407adba89aa976e57ae50dedd4f203af7e31",
    ];

    [Fact]
    public void AllEligibleRawTokensMatchFrozenPython()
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
        int tokens = 0;
        var cache = new Dictionary<string, string[]>(StringComparer.Ordinal);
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
                foreach (var word in text.Split(SpaceCharacters, StringSplitOptions.RemoveEmptyEntries))
                {
                    int length = PythonUnicode.CodePoints(word).Length;
                    if (length <= 4 || ReceiptLexicon.FuzzyDictionary.Contains(word)) continue;
                    tokens++;
                    if (!cache.TryGetValue(word, out var matches))
                    {
                        matches = PythonSequenceMatcher.GetCloseMatches(word, ReceiptLexicon.FuzzyDictionary, 2, length <= 7 ? 0.80 : 0.85);
                        cache[word] = matches;
                    }
                    AddText(hash, matches.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    foreach (var match in matches) AddText(hash, match);
                }
            }
            Assert.True(string.Equals(Expected[i], Convert.ToHexString(hash.GetHashAndReset()),
                StringComparison.OrdinalIgnoreCase), $"Fuzzy ranking mismatch in fixture #{i + 1}.");
        }
        Assert.Equal(5620, total);
        Assert.Equal(6079, tokens);
    }

    private static readonly char[] SpaceCharacters = Enumerable.Range(0, 65536)
        .Where(PythonUnicode.IsSpace).Select(i => (char)i).ToArray();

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
