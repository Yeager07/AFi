using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptNameParityTests
{
    // Только SHA-256 результатов Python; исходные тексты остаются локальными.
    private static readonly string[] Expected =
    [
        "60d6add8ce4f662a83d6b073d7b75867d7c094420e9075e7fdf25e1a24b37c13",
        "5fe40073c86d0c3110638c50bbf7cc08f9cc269ed937da31b15b9b10874c098b",
        "31b9a93cf40451d0dafeec697e8646ea93d8eacfbac406e08332d11d8f2d7d8b",
        "eba3c582168fb399264ee01286bb4bbdca9610ac4b705aeb0eb3ccc1ba040128",
        "1e03c2ffa492788e8a7503c072a113f86861a9317d8ad844e335f1521f8de6d7",
        "25864991525d272043e23e6954d4f6d55e62aeb544a3c2a36d81bb198cd2a0de",
        "9ddd500cd6ab26174980dcfdb492aa3a7ab36007d9c0401a66da658f67e74cbf",
        "a7053e1b544157c0360d0855ce970702d5a6e84f5cdf1e1056f9a7c2d2b242d7",
        "da660272add12a2c007aa13aa71d95f6ab6b22abf3e0cac176e2037bd00c5f1a",
        "9da61e889a17b3e6f91a0f28c809ade78250fdd36b47b98010b2b8b74291af0e",
        "b83c502ec001801316765495170778451653bc96804dc800acd14772bf36b35f",
        "82f4757cc5347780a6efa38a7eee47da94ed4a400918c1d82e91ed548d6e7447",
        "20fb667cb84f1703c315c5417eae895b13477221fa7db3a2ca7e41f4f69880e3",
        "b42b59a4ec05d6bad5c1e8aa7440a08bf46e4e8d3375d080983dee545971508f",
        "ed2e842caab1f321479ce8e248e66a98ca6625d78590a2c6843204ed1695c208",
        "049a3f1a4911c4b615488f79922cc4c086c4304ab33ba18042929c28c201c8d5",
        "f38d4da4b165ff42310e5091841816366c646922e521ce998e74312c836b889b",
        "59ea18c29d74013678054118696abd9cb2e1708376438504382f6f74c885a946",
        "c83e31aaed2ff53f9de71bd38203c2acbfa82e3c6a25747707b9aacfb8052f74",
        "ee2b23f85587a8cc52770b4e8d1aaf2b441bd1c1390aa36757dac212546e1cd3",
        "f8f8b353d69e5096219b1e75daba2f16443da7050fedaaf7ffadf1e7e07171af",
        "1a2a8b8859345c915884fe0abc63445baa91f6fcc044fb4b8986a597308c5e55",
        "730f375bd7d049ee130a25f030ffcbccf465de5b52669a0decfdd096b26160f2",
        "92fdab0403d22e80605163b8145a5ecac2d022860fe0517b276b370ffb077e68",
        "b83b36d0ca7c5b816b6d6ba95b7105013ddd509920b37e0dfbf90efd2d7836d3",
        "d4c2bbb5493fcea2b5d36e557e3bbf4b023832f91260ec058c75b91d0e3ce861",
        "86657b8ec58978e16863b02e694438e4a549b928b3dda965afafcb125cb5d61b",
        "9ef4cf23ce7419264a2f51f4508c8797c1889803a25c30baf54f0731b30eba57",
        "ef2eaedb2333614e3af0f076991bea9a4424d27e2882a4467591895a968c8f4d",
        "eeb93a94e070305d60ede4e85eb03ba38773f430ccfdecd171ab86bc6764a968",
        "71c75e73dd2fe00f4d9ac39eac8d3cdee1065103fbbcb23379e9f7b18799f7ac",
        "a1ca7e004cb23286fbd8aab23584310c158e9f2145047831243ac463844cea04",
        "cf65ca307e6bd197c482f7fc5c528771d64d2b7db85bfae3aad84b7548916988",
        "f73333fa9571b14001aae5f2d46321def0ebd0bc98511cfb071bc67abc238957",
        "9506838be6e4ff0106eb5e573c719ff277f2d732531478865d76f99c2a048e32",
        "3dc74ae086f726e5e312015427f5ad1c44f79fa8e67746817c6a4b2e7b5a5738",
        "30d62e915fd91347ca5ef6f29e3a7275c2a4c337678295368ef378eb9316d046",
        "fda066636fa31264fa456a540f67554d7a1f8d00e278cb1d6e63bf6ad7afa2ba",
        "13e5925732e2c078c3b6c86e7c821359ce6b156b2038c60c43872f51c99a7723",
        "de0f85d03fe1d27f6cc089b9bfb91c7788679addcb5f4d035b9ca0f0341e98d5",
        "d66cfee97c6e8cda3aa64ec8e260b3a350f660ba91d868b537fcf7e009146a00",
        "b42ac3ac7bd22ef6311338c82a57f88543ba14c2633d910d98afcd15596e782d",
        "597ed021131923312089d20bcad54ea55fc0f43b098245c154e09d0ef6643b69",
        "d151977faf503a1408b02a9bd5826a7bb3db19dd08a64e904ed50a92348f2231",
        "30821443f6ad3cfbc50eb39e25f6823d2df27a0e231fddbf5f5dcac31cffef6e",
        "7f23de02f9e5b1f0e4f2ae2ff8158a6e1652313ee020deef40d2b3b4c62ef36d",
        "214825e80f9cf5a4a264c2a3692b8978ae1972954e15239a8d4a2fc3e0cdbc00",
        "fcaf9211b7d67be06d3dcbc84fb26e115f99d4f3d7bf80a5e8bcbdb34bc083af",
        "94c9c9271455fc90f129d97607e4e41fac0fbf4cf26584686db227b705cf263f",
        "95c8550d1ac71b85092688f51a2f1fc9b1008348280125f522305b625de4ee71",
        "3f11d939db808243e02984352438fae17d7cea0303910c0bf0d9823fe5e76d4c",
        "f525de1a87ac4ceb5a901a83019a628b19056088003b93bd0069cf65aaa8e67a",
        "2d882e1041afea96a7965e82e2f20f6b3936f7ee52ff94527cf21fd0c2256691",
        "7e01bbd53b29c4f71a684519b258caa822808d6056fb98027f975537cd3af08e",
        "6d8481cdda7e232d2eb7492ab6be083c953dfea7dcbda9847cf6b59ad7f22318",
        "a140293e6f2df156ccdedfd661bb7eb279fa82913926482250cbb525255a918a",
        "6fb17833cb373346a64324b82cec101b26aee875efa5d6c15e0f8a8baae2a4af",
        "33fc353ce3b895032dd0abd55562a4c02702d13e0a644d172aee786521fa9b85",
        "0920b3d0e3f6ea5bd66b13afe252e773dbfe8579b42ea1356aa553acc0a650cf",
        "82b9b177e2e049b4e9d25ef3804b31fe2d8151346808e657c1cebf29605ef413",
        "7d9b773bd4bd796ccf0b6a597c6431699ce5092aa776aa04c3ea9a1259f1ca71",
        "5da2ae0904bf5dfa9dabcb3d8d673fb8f882bb8591358d7128320379906c6e1a",
        "7e01bbd53b29c4f71a684519b258caa822808d6056fb98027f975537cd3af08e",
        "25da422769c9663ab0df0be2afeaba7fb1831acfc013d07ef20c0adb1502cd25",
        "21fb02cf19d70803bb2b60589220fb574bd5e4c7ce6a57d008ac7da9767b2b8b",
        "d22ed40b01b04d2e16d7b6f358a7abad960dc1365b1f416f42b749b9cc6b913e",
        "e1d80e14cbf1ec9c5c435851590f8bde4de931c14f1ef48356c17c81d3327375",
        "e1d80e14cbf1ec9c5c435851590f8bde4de931c14f1ef48356c17c81d3327375",
        "7dedf50e78ccab06741ab6254cebb09b53e228ef45d105c9bbc1673304f72d73",
        "c1a70495e335bd549120e6830b4ab77cb9d7e16d0cfdf96364340f256ef6ef53",
        "964ec052b536f16ee0daefb4cc642f8749c867d95b855d23c9ea6bf5d7f11463",
        "fa962a9abf40ab57c7fd4158035c99ee35bff9c4d0452e8976c94cf28913c91c",
        "4a04aee7a93f1f7937e57fb386d0743c5c0e8225f46a6eefc3e802c848c97469",
    ];
    [Fact]
    public void AllRawTextsAndItemNamesMatchFrozenPython()
    {
        string root = FindFixtureRoot();
        var manifestBytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Convert.ToHexString(SHA256.HashData(manifestBytes)).ToLowerInvariant());
        using var manifest = JsonDocument.Parse(manifestBytes);
        var fixtures = manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73, fixtures.GetArrayLength());
        int blocksCount = 0, wordsCount = 0, itemsCount = 0, changed = 0;
        var spaces = Enumerable.Range(0, 65536).Where(PythonUnicode.IsSpace).Select(i => (char)i).ToArray();
        var fixedCache = new Dictionary<string, string>(StringComparer.Ordinal);
        var fuzzyCache = new Dictionary<string, string>(StringComparer.Ordinal);
        string Cached(Dictionary<string, string> cache, string text, Func<string, string> fn)
        {
            if (!cache.TryGetValue(text, out var result)) cache[text] = result = fn(text);
            return result;
        }
        for (int i = 0; i < fixtures.GetArrayLength(); i++)
        {
            var entry = fixtures[i];
            string relative = entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            var bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.Equal(entry.GetProperty("sha256").GetString(), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
            using var doc = JsonDocument.Parse(bytes);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var block in doc.RootElement.GetProperty("input").GetProperty("blocks").EnumerateArray())
            {
                string text = block.GetProperty("text").GetString()!;
                string fixedName = Cached(fixedCache, text, ReceiptNameCorrector.FixName);
                AddText(hash, fixedName); blocksCount++;
                if (fixedName != text) changed++;
                foreach (string word in text.Split(spaces, StringSplitOptions.RemoveEmptyEntries))
                {
                    AddText(hash, Cached(fuzzyCache, word, ReceiptNameCorrector.FuzzyFixWord)); wordsCount++;
                }
            }
            foreach (var item in doc.RootElement.GetProperty("expected").GetProperty("items").EnumerateArray())
            {
                string text = (item.TryGetProperty("name_raw", out var raw) ? raw : item.GetProperty("name")).GetString()!;
                AddText(hash, Cached(fixedCache, text, ReceiptNameCorrector.FixName)); itemsCount++;
            }
            Assert.True(Expected[i] == Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), $"Name correction mismatch in fixture #{i + 1}.");
        }
        Assert.Equal(5620, blocksCount); Assert.Equal(10219, wordsCount);
        Assert.Equal(392, itemsCount); Assert.Equal(164, changed);
    }
    private static void AddText(IncrementalHash hash, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length); hash.AppendData(bytes);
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
