using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptPipelineParityTests
{
    private static readonly string[] Expected =
    [
        "e566b125d3c267c8c7f3d95576dbca316bf27116733b2646563689dfb2487337",
        "d64301ec60f3722bca9c4f99861787f052548885153b75bff7a34f32ff98415f",
        "322b529ed760e36ac5a9bd09200cfa8262b7a1aa4f75023eb51d30078c34c257",
        "ebc1834d7c0235d9550df38849e003c016ed064182f009299ebde6bb20f9a2e2",
        "03b5cf6255dddc57755614b77d4f5885e837f0d97ea95794ed4132c2e7227a8d",
        "773d875e29e02af0e39e5a7db5120ecdae79769ff3e7c948b0f1e983ec7d5c26",
        "21d42bcbf7ade30e48a66a1edf65d2d261838c4bffe5e91b2fa2dc7f27ed642f",
        "18f4083c6a06c04250e7c126fde1d0741a2d814b58b6bd6a69bf658af06d809e",
        "c07e166b4254a9744fcf879cb600268679af649b6e45bee43d8f3c064f7d4b47",
        "8b44ea79b59debb5ab303197eca65d9ff7d804b62c691578255577e02ebeceb0",
        "b352166920b0f44b71e20c0a5ddad0d79afcf0e01a84c10a36c0f85c19ed7282",
        "04f206450976e2d19f01600ec0d710e98b81d41bb2a91eb4f1e6f9dc1066bab9",
        "3de59b5df8f0054ecb99c043385b60a80c8690a0ede92370d2bed9cdcb2154b1",
        "a98fd969834555089de49481c5fe34144323c623d9e0fe8518e9a5e5dd8c6222",
        "4c86d6a426a6d85bc6985e2d83b42fdad3fba4492e74eb04ceaa3195b7d1c61d",
        "ad96101bc3be8b8afe4ede7318f8f222aef98ec659d79c78686d2384e2a08cea",
        "97d5553c5f5b7657ac0326eace504305a6cf130c67f121b11f0231fd5f7cafc1",
        "767853648f3f132ba1efde977b7fd22ae302aeb0b9afa7daf162e7127856839b",
        "d32175a91b94327f2950261e8c7f44249104366fdc5a5f6a805d144779853e26",
        "7ea5b5e2ec87bd76cddf40f95ce85e052c361cc9ee4281072fd6ab6ce5bb0b39",
        "ae03c395c0f3c82f97709b2fa618f9a94e03da14a3d75fe8df0a3783c0a2bd20",
        "ba0a82c71efff98fa3405b1093ddfab13dbc18a8306a208a5f870855ea4fe4b1",
        "e1ba5493fbaa9df8d0cda0964cdeb27451fc588846eaf7e8ca71441e643cb006",
        "c2e2361c98834c46b69a4520a081753ab0a564ebe452b94a6f31be0ab586354a",
        "b5bb0bf1bf1aea930e17279bc057ea78f1db15eea11054c62ea9a982b27ceefc",
        "45fa03f85a177fb316abc4589ecc61ceee2ad599ee370c7681fcb58588b49927",
        "7a0c3ec91589bf3b12654b16eb0dbc6a64656970c863573171dea9d0e7c9bd71",
        "ec3808c96b2e048b859c2bfb212dc57e50ea8efc6a8c956df47d7848efad3a8c",
        "f6fe46d8aec4cc311feddf8d55e178ac6ba92562450e4eeca338899eed98d36f",
        "69b0276603125dfb5b23870ae05b85bc46ffc389d4b80ea5e9c98f5bf1860eae",
        "4d277cfe07471686385568c08c7c5b61622ec700f364460eb293021ff496b90a",
        "6fbf26d16793c85058bef1c2640655ef32288210a9c5109c0cb16cb0def09653",
        "083412fd7f1a8f452040088f713648768899624ee0b527c6ced58a8ec5734958",
        "fa56581bea835608da36501fbc09ac199b019e6612360414c3f8fda1bb1f8187",
        "51cf76e7ff3e6e5fb55a8038c6e5fdf268a6df84b7a099e7e35d18c06e323dfb",
        "9bf3d5097950b0fa8ceef11fc1248f657b028d17c0a9298e6aa8bfbc1fde16f3",
        "98755fe8cc84483a526a6a78887ce0c4b34093cb3d653ad19f461d06772377d9",
        "e9940f1e6bc3eeca5c52c5d759c8add64599fee92c0110ece45a4a066af2890c",
        "d5fe06c97e80453d9f918f887cca53df988a7456f843bc4143fccdd45b0da970",
        "a82f7b5fa0c16d9569bd4da84129e29ef6dff23722a5629fd7aab95acd4ef56c",
        "a90a6c563105093b9b88bac6314d97d04b4ff48c259b9aff9a9eb12c250a7a94",
        "024ed627c60e79b3957e39f5d01ca9e2545199d6f935ee937c19ff41c36b99c7",
        "f930eb91f352dae5f7af471cd3dcbd77d8f8959a773d3001cccfa4b7d4d76d99",
        "a748cb699d9e2d6c80d28bdc17bb963f97bed55388c75d55f01656b83b993a57",
        "2d0095f03ccd77eece4502e19ef634c2f0beed337dbb4509ff33fd7c20d370d2",
        "80e6948074ae2d89a8e140b3da175eb89dda0bd51410f4851922d86941f2af27",
        "a9cf9aa418d21956e5f7618614db33a5993cafc68ea08735997e56a811fc636d",
        "cf9eb630e95b3f8f53c21ed2a7029f7f1919647eec447a48f785a42451aaae2f",
        "820adf26336934b5e32c4b7f7b9bbc4fa0c1a33dddbe7c2cdcd3af73f069c583",
        "045dd0f2b7b3b7e9049b155a31cdf73c8e22bd80a5096150e37e9d0550cce6a5",
        "ebd3371f3c868933734e612f7e48f10b639e601f8448b9271ecd9194e9a647e2",
        "35e13845054a3bb574d308d32b695b86b1b015195b43f9a4df4ede250916a3f8",
        "80f45d0455515477156ac432ac62f31deb21293ad4caad2d62b008bf41be8b44",
        "0443d940e3b542819361c76049fe76fef373f0ba91eb8c85d8f1ec98f6038f21",
        "c873ee20e46f64e076665d8e9e0db9d6c97769987e3084f350b7693a5b96e5c8",
        "b3a59327d736af509da3731f7f54ad6cc4316ccadc440cc83e47371a0bba3049",
        "d9fffcafd6cd19a6aa0038dfb6e010d08d2087185afd33f928ea87e1f43e87af",
        "56912d52b2acfec21a760d74d7293dc5097ceabb0e197551b9b2627c1de5b5ba",
        "be2427e47a1cd30da0b322dc40db07ee816cfc36ef280bd176ec6ccf10d4534a",
        "37fdedca460a65828af9d6c8e2585531e559835a4ea1920bcddd1070ce3a57bc",
        "89df778d13fdf39d47d83c411e19f51d14170c726839b654d1d84d8733d899e2",
        "d8ff189a6b1eb0ac5d15d7e1f6ec13c81a958f7f5c5bf7167e9c4c1214ceacb0",
        "0443d940e3b542819361c76049fe76fef373f0ba91eb8c85d8f1ec98f6038f21",
        "afad1a00252b18bc94b45c4bf4531e0ea1bd1529959f09b5cbfebaf5ad480dba",
        "a9cf9aa418d21956e5f7618614db33a5993cafc68ea08735997e56a811fc636d",
        "045dd0f2b7b3b7e9049b155a31cdf73c8e22bd80a5096150e37e9d0550cce6a5",
        "2318de7c6f7d5e9c06635d02e1e5ed19c2f81c28a3e93f8effe4f69d194b79d8",
        "2318de7c6f7d5e9c06635d02e1e5ed19c2f81c28a3e93f8effe4f69d194b79d8",
        "8b44ea79b59debb5ab303197eca65d9ff7d804b62c691578255577e02ebeceb0",
        "18f4083c6a06c04250e7c126fde1d0741a2d814b58b6bd6a69bf658af06d809e",
        "c0a7e728aa3dacaa6908aff992454370d50fcaeea7ab777a93df63222981f4b5",
        "90fd25e5510f9e678968fa224e49943ef936f0702e1c05deb678922988696ef6",
        "51a48fc6ef6158882d5dd3231691e0e5f65bb54a3cd4f7941757998fae310df2",
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonReceiptCandidates()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0,itemCount=0,docs=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var rawBlock in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(rawBlock,out var decoded))blocks.Add(decoded!);
            var rows=ReceiptParsingPipeline.Prepare(blocks);rowCount+=rows.Count;
            var type=ReceiptClassifier.Classify(rows);
            var items=ReceiptParsingPipeline.ParseCandidates(rows);itemCount+=items.Count;if(items.Count>0)docs++;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            AddText(hash,type.ToString().ToLowerInvariant());AddItems(hash,items);
            Assert.True(Expected[i]==Hex(hash.GetHashAndReset()),$"Receipt candidate mismatch #{i+1} ({type}).");
        }
        Assert.Equal(5620,blocksCount);Assert.Equal(2426,rowCount);Assert.Equal(411,itemCount);Assert.Equal(73,docs);
    }
    private static void AddItems(IncrementalHash hash,IReadOnlyList<ReceiptItem> items)
    {
        AddInt(hash,items.Count);
        foreach(var item in items)
        {
            AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);
            var extra=item.AdditionalFields??new Dictionary<string,JsonElement>();
            foreach(var key in new[]{"price_raw","total_raw","payment_raw","price_before_discount","discount","receipt_total_raw"})
            {if(extra.TryGetValue(key,out var v)){AddInt(hash,1);AddDouble(hash,v.GetDouble());}else AddInt(hash,0);}
            AddText(hash,extra.TryGetValue("total_raw_text",out var text)?text.GetString()??"":"");
            AddInt(hash,extra.TryGetValue("price_inferred",out var inferred)&&inferred.GetBoolean()?1:0);
            if(extra.TryGetValue("ocr_price_tokens",out var tokens)){AddInt(hash,tokens.GetArrayLength());foreach(var token in tokens.EnumerateArray())AddText(hash,token.GetString()!);}else AddInt(hash,0);
        }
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
