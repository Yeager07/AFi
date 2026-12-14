using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class RowPreparationParityTests
{
    // Ответы настоящего Python parse_product_row сведены к результату проверки.
    // Текст вызовов и строк проверяется агрегированным SHA-256; приватных строк нет.
    private static readonly (string Rows,string Answers,string Calls)[] Expected =
    [
        ("a467c20d1ce99ee9c1235e33b2def5264628f86c05a0dd4f08686fec8af500fa","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("5a395a121c6b684c639881460e604fd1a7de53470e373a13d94f0dcab450b822","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0bc37570c87601920e9965ce827be3054405a842b7fbe09f1ad5c48b627be232","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c69c2ce0d0208866daa028b226a890c16ae50c7a9294b0307cab82d22e59d90b","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("629697881b107f45943b590553644c30ee553ace21fc00691e33bebf7f522d30","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("997c2124fa4b6ff1f071750c93de9005c6aad03fc062f224231e419ef4005639","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("81313675354d5f21b235e5b8710088759f0575d61e9738885daee6e4c6bb7673","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("e075415e4801cd5cec3b6a39954d0cb4650120dadc43db0cc702fe1e502019f8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("451f9970160f50a57fa13a80753b00e5f74c50beccda8d452b7ec99900f3fa86","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("fe049d594bc2c454ef9f466af465f0f69896d0a63fb5aa02ae1613b85cd16b6a","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1a025ea6e807266f0a77dde5c6efafb30a2cdc0660b2892964977fb4e8e472f5","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("5089d1cf3bb3e15d52d380331e96efe555357f0b72398d89303459b80427e2de","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("3df1893ff212635ac26274819aeb9189bdfc34e992dcf192c149b54cd2495ed4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("104f4f1578366d4f9f6c1d86e55f571bbfb2851948da3479c477afcd5a2f4bce","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f415418a5da0c9fe137aab117d66514ad73016649ba75d93b3c7e78aafd6c29b","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("97e5a70efe7df05d09915a78eec8cb47b92b2558cda84973db7ebaca1656e3c6","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("375980d8937add634f93206e4f93002577b7ce1a73a8abf40ded6cdb8633ff41","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("9d715be9118e1455b9cbac90a4b6b6a4f10b27e320120239c5179f03aa315fae","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("492c33f14f3a6018c882b3ca7b9ac2896ab527ea7dda833969d83b32415510d2","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f33df4ceae9c79f4e85fe58698c8235b0e9cb7ee4fba7f8ce5e692c0e58e7cd5","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1cbf689bb64ae9e6141145c2fd1f794e68ffc6adf0f909d8be7dfacc0a3072e3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("33ff34ba1f4db2428da66a9fbfc5faabdc02fde94cb417ea03ed2a175297ab89","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f41845b2777fddc38fd0a7bf5ba62c78e46c1bb69059b9a14e7e8a32af51fedc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("be56d9b78cb720f9f85df25ea011590783290b145eecbf82d5a0cf22c726fb7c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a13feac4ef8930d0696d0bcd1ef58d49e40e9263446344adfdd5290f5f5cc227","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0884f775a0fc8da9471de93090bc852b0290712241bdcf89c33c5931bf7e0783","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("45ee3fee4d40029cec6dfb1db9b6801851b364197336b3bde657a871207964c3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("174ca5cedbe8df6cc875c8bc39743a1c6ac9c252b8560da0aeb856188833dac8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("6d3387fd6e39902f1437768eccf059bc89c02074a5e48da8b04a4c3e93c6c282","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f4191717daf1c4d00b446f57a56c5cd9c3e923d654f75e0e525608271866c24c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ba8e065c4a0be06cb2a4f25fcd07f50ea52dbb41a390b08f5c19517567902f2e","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c3d8f104460c7a20187cd2c819cd5fbeec3f7a5e7fbc3175dcdca59262d9c6c3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("616f5864d84b2f6f75c5745b8b2c45a8cb976bb80dcf9879b91eae8311a45d01","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("03e89c08bc2bb882b1fb96f10ed41f00a72cafe1e771b4501001ac21533b2014","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b98a0d7cc083b11dd0bbc862330c8217902f9c425634fe90b2b68dc56c016e57","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("195e7283f8e9cf9b85b3b7f0cecff265e0841d68456b998cf5d57667afe92459","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("60e68c85147df213c39b6306064d4bee16a649be0c24de9ad19969f3dfe11df1","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0cee1b49d4303ec8956f05388b1933a476651fb568db2ed4e0dd5c26cecddd64","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c6e01e2ac45acac5b3ff200b49025e0170c655cbbfffaca92778c1d69c00d84f","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f8fae3029708f313623296b552580fa8524553574838c29c2ef9adc24cff90a4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("e93a90b3927f7094334f6f55240212ff1ab0d674190c1f68692f1e59200661af","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c3d1db30caf5f260d571471cd9a2859164f1bdea2d3044dee2eb7f9cc8cbcc7d","1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153"),
        ("16ce932a58b2ed4ae035dc66f460dd37ef962b943ab656e7baa70574ad97cc0c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("84ca0da75b573abc2f47db9bf3859448d34667aba5e3173c71c137e343bcee1d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1115d529c659f317f5bbe344829fd4f4cbc2348fc89972b790cd0fa0bd430726","11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9"),
        ("e22c281a4177ba95079bca3f79b6ca6f0b3b18ec80ac384b4373234e3e6ebe52","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("7716222fd46b8e50527bcf4bcd6dbfb8db5c2793b1f5a5f2a58c79de5ce13b80","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("974106be617aa29cb9f8e80c3a5e587fc3ded64f18e14a17b937a5904f3bea3e","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("dc07879cdc973f0f70916ed551f5f40076326bc3cb95191fdb64af0a3f715152","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("4f06bb4231e925fc7b28ae05a7707e8283d9dc9f406ab38dcf543766faa9a425","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a17153048dda1e8ee124005f9bd624272b5b06d20b1f004ba6c88b2082769b86","1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a"),
        ("cde5d199fca40898b04ef57552d5c763a7728f441eb18b876956e2e7c0445758","111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403"),
        ("ae02d6d285afecaaacaaa0f25586a7a395c2f933ce8006824fca586cee53e264","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("34fdb02f07a81a9d08dbc482d4f7d1fc13ae4f6e9ee3a2ee17ead215ee64b27d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("869d3fc19644f66a527dd9543dde97512d0e13d49d9437f1f287b308a87f9293","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ef5018eb969fda79c5f39f340a69b1889efc72ca88d06b2063ad320b303865a6","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("3ba550d9d26cd533567ef9ff3520a2214e83fa27ddf1413afad9e2b94ca807fc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("efe6010d43d850e77accba975b0cd89f310b0d853d6a25fb6a6268d7cf89de88","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("9f7aa71c8c3137e790996ce48551060a797da02f7ccf2886cc902b35b7bc0822","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("020173a1bd1f1a9c946c0cdac5b213259219564cd6dfda78ac4e18f56c8fd6d4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a331d3a1d6f7ed9d9e68b4d941455805d69df74a03d510f5bd915c2f4b74a8d8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("63a3484fd67a003f9723fda42dbff190732b006f3e0a92408a0f9aee4467f142","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("34fdb02f07a81a9d08dbc482d4f7d1fc13ae4f6e9ee3a2ee17ead215ee64b27d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ddfaf5718048e8e30e925559983060fb62ae0e8acf5eb5bc8a027121f5dc700a","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("7c218f71e9082d29ab6df019b353bfb716534b8363637446ff5e88b49834e29d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("4615e064df445f660501e93ef6acde3b99b2612da313435e2207ed80795cd9d4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b14f21a125b61b42e20976d74235c11524986d5a6250f77fa292530adc31d721","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b14f21a125b61b42e20976d74235c11524986d5a6250f77fa292530adc31d721","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a3759f10e4f5ede7424767625dcc110867584e6a0b1f348935e1fce32a8dbeb3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("78dfc1d6cf83bf2670c85978ed354efaa4726f8fa3206c36f9ecec40ffaa5f08","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("617d28bcfbe7859defa686077dbd519c728b315f3c815f73caa871adbd8ba6ff","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b7940a2cc5a660dff477bccf8e82c3f34dde25de7fe56dbbf779ed951c7b89bf","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("be7372f320e854d116eae8e86fcd52e683f4b17d2d1bb5baf9e9e6948bb944dc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
    ];
    [Fact]
    public void PrefixMatchesFrozenPythonWithRecordedParserDecisions()
    {
        var root=FindFixtureRoot(); var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes); var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0,rowCount=0,kept=0,calls=0,accepted=0;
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
                accepted++; return new ReceiptItem{Name="Подтверждён",NameRaw="Подтверждён",Quantity=1,Price=1,Total=1};
            }
            var rows=RowPreparationPipeline.PreparePrefix(blocks,Oracle);
            Assert.Equal(expected.Answers.Length,cursor); Assert.Equal(expected.Calls,Hex(callHash.GetHashAndReset()));
            rowCount+=rows.Count; using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256); AddInt(hash,rows.Count);
            foreach(var r in rows)
            {
                AddInt(hash,r.Blocks.Count); kept+=r.Blocks.Count;
                foreach(var b in r.Blocks)
                {
                    AddText(hash,b.Text);AddDouble(hash,b.Confidence);
                    foreach(var q in b.BoundingBox){AddDouble(hash,q.X);AddDouble(hash,q.Y);}
                    AddDouble(hash,MergedRowSplitter.X(b));AddInt(hash,b.HeaderRecovered?1:0);AddInt(hash,b.MarkerRecovered?1:0);
                    AddText(hash,b.TextRaw??"");AddInt(hash,b.ConfirmedTotal.HasValue?1:0);if(b.ConfirmedTotal.HasValue)AddDouble(hash,b.ConfirmedTotal.Value);
                }
            }
            Assert.True(expected.Rows==Hex(hash.GetHashAndReset()),$"Prefix mismatch #{i+1}.");
        }
        Assert.Equal(5620,total);Assert.Equal(2426,rowCount);Assert.Equal(4960,kept);Assert.Equal(25,calls);Assert.Equal(25,accepted);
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
