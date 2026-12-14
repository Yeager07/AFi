using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class TableHeaderParityTests
{
    // Python group_into_rows после восстановления маркеров, до последующей обработки строк.
    private static readonly string[] Expected =
    [
        "12cd55736a8b04953551b87e3c2f9466ecdc82936a947173ed587d043cf6fa66",
        "ae8fdd13808a57b452815cfbe48c6ac19cf5856370377ea55f2ccc18d7238014",
        "b8439b37e7c4d40d62cfb83248082e62751561fe4570f2e96b2748cc22d98f0e",
        "f28bd6c2546c3103d180d200b63e81bae1da37c0425493fc90bd965742646fbc",
        "056f1f221b045291321f0a152dfbdd21d15c1021e21c5aa8740099a36c9d992c",
        "f110d39b573226d17d90faa4d8401f0c854f2ba9be2812f8673947c9f9deae74",
        "87d8af36b3a803c1f1387b9eeb4f7a77c8c4556e23ca6c62e7b1e2107436387a",
        "2235c83f87b982e9e6862f05d231ab75a68a690d48f835ffc6ee07a75c1acca3",
        "88512a15a8cdcaa6ba046b05de98f09642e79e2fcb2879446dbd5c6aa041405d",
        "7cb20891b541baeed4b1b75cbdf70f415c6cf8084136d33e77dd276b750c279a",
        "5dd9297d5e8dc390277532cdf05174fb1d1b884e108228677dece2b3a844bb8b",
        "a117b7874e97142b682931ae4790ef26a52cd79ec5d1ff8809b588941c34697e",
        "dc6946949c9f3561c6f52d2cc7f5783e1363c14ef56d9bbef5887474081881f0",
        "66c0f2350c154253d1acf1a8afb1e3441df1f6da3f3230d0929aaa5c45245dfe",
        "e35014a271ea770781ea7c90a29d2e028c81efd4af967fbd088d35cf5604d574",
        "5bd29906ebe5c00b8adfcfea962a77ff4cbb19e958f6b5cce06474857e9aceb6",
        "2312415c36ab267a8e6b329b78bc686816954a940b3a10f79502d933b487d025",
        "198eb476b69b7a5f4613f0025d8eea80a0bf6c4ed78c602429562d466cc16473",
        "e0131dfc343ca9b5ae0c98d66bc172a2852ab83b0389eb1b6c375c3c9e68c693",
        "b9fb9c2e3be40b9386af817bdc4e39dd4d5cec04de045cd5a326b17023704f0d",
        "7dd92657b5eea87d075e171b0dda5d8d8e8873ecc4a02b6ca3f0d9957c6b53db",
        "a048c5474df6df703db3ecb7d90beaa491c2fc542d989900d0f74681a55d75ed",
        "56b258311abed33f10ff44ad52478141be3f3c4aeec9aa1b1238b31521944ff1",
        "3dda9e10b5b384471bf8464a2348a222bbf671505e080ab9d65082a883090807",
        "680954c8649f14d7a6e64e6a3f8823c3a196be272f555bcc09c6ba4e9bc14c63",
        "5764acdcac6b7c13ddb74d52dec3ba58e4b099dcf899543ef417daec80acd3e9",
        "11507cf9040ce31267e28cd6a2f99bf659a9f9842983373afc2c8d67d2de726c",
        "1941ec41cdf10257599fea4dba9be979651582903a11d6861b3a63676f202728",
        "9e144b015dff6548cc13f09b2ccf73443f75ac810b1e8ac2ce4e392e61479f95",
        "5dbf7d208a41e42919074016ce9515abfe17705922c94ec392832b5c8a74dcb5",
        "fa3b8f6d5c743634225ee52ddd791e86fac29a1696c11d0adf621f8e33c68525",
        "8c5b933221f169b07e12c18ffc9e8afcb4413c21ca30ae7abde75ef9c5da2362",
        "5d37a057781bb1a262553fa1500dc15cbc3cd111c3507970d13ba75910cce48f",
        "b384cfad2f3ac6a26af458eb27ded3b8c0ecb64a8787c03364b004add09c0160",
        "d0a24499358b87f0cf95ee30c517beb6314f9630e062bce9fc2d1eb73b7d5770",
        "a096d2f4f632d691441e51c091ecb63a203e3f6222ecb371e0495874e6dda00e",
        "d4452e67ab54c5a6c649b254e767963e4329d55fd4994d463745e380c7f3f02c",
        "7791ff770648db8914c95d6566402ddc047adc763eff2b40c3672a50894eb3e7",
        "5c696e974410a05cb26f72f4e7447ec140cd30438ddaabbe676e624d66ff365f",
        "150b0ed68f9cce12a8b406c6edb64ef0a25fe13d0a8740047fb01b22c4714c60",
        "e20f4d4f02190d3b9adb9b55bd5d43895dafd091d18ba462416815e9f138781b",
        "4918767523623684d6028a75ad90cc83ec73c610e265f6028ae72a6614b844cb",
        "5d6687fc3e508cc4e1077eef42515ee39085251d3461ef5d2672558ccfb40ac9",
        "6e60c1d3a1f4609e909d03aefce7c16ce3d63e69ac7c835db9bde1a9e8ea7fad",
        "9be93a2d925502f6c79fd2a4d524c7f188ccc83875ec39460f378612b23ff0f3",
        "7eee0ce07116af5824731fbb2744bb102ef97521fa8f6c8df85982bfeb7e89cf",
        "fef03b281f5114f7ce34d1d53af98cc59b9c77c88b03f5255ae81686464d0444",
        "af6bb1065b88d385567155fb629cc58b1c5a1c5d45b5f0388db0c091b4fc2918",
        "6cda8cc2d0021b0c0958d0578acb17096c91022a4f56454a1a56cdde1e2e02c1",
        "ac34e6a6b53daaef47a9501951faa8aee5ca2a83a89aed89f61d057e54e429fb",
        "d1964034adbb0f94cc62651bd4768234fbe011bd11f8eb7e9ae9f4e968ae8ee0",
        "f8d9f29acdf8f42425e3388184fe8b2b51b583645e1bd8c8261327e90b600c38",
        "46411762818c30a8208ae0236a1572185b13e107dfb733ffa4b3e924e0f5e6fb",
        "ed13adc4bfbb92bcdadeb339c55e055385592be9037f5679216f3670bc5ad4df",
        "e3adc8c612750899ac9dc8aee6af7e5b52a0269e2ca13c011361deb93f758608",
        "3087877328328a35e4320578d72f7244c1b1028aa3e7e2bf0315b75e55f47238",
        "f7e76fefe29579cc08d42a2924167eca3cb9bc78147659eca0fdf953f7673c60",
        "4c774645dcc3db2043a88bfef4c46bfa27206d97f4f17fa97b11a84cfdc39175",
        "35bd33688793d407d58f61a3583ef8cc4661e36ef3e41ee6d531b3b3fdb4a317",
        "564e8ae3eb6d865cdfaa76e7caa1231e29ddf361c876f2b6bf3d785fdc834904",
        "900c8935e2a808bcf900b0be308a61e0081e4c7f1dc89059d34388f26fb4e773",
        "16a30f419e79e4cb6a4cefb956857477a370a7f4c4693f4d6e0794065eb50f03",
        "ed13adc4bfbb92bcdadeb339c55e055385592be9037f5679216f3670bc5ad4df",
        "a39c96584c72a5ebaf602d9c986006db8984290dc54bb3a0b87c4261d983c9c0",
        "b46e0959770ba3c3b76ad68237f604fff8f1021c53f23aba28afe2f579b1085a",
        "a8dc1f4d02fef7f2d057d7b86c7626c11320eda16e3db2e533282a0f71db1529",
        "706352341284d944927b637d0737152e8cc816da70694c05e563d2d35b3e9f18",
        "706352341284d944927b637d0737152e8cc816da70694c05e563d2d35b3e9f18",
        "a29c8d0d9e4a57b428720a0664287f0fcb1f8f05a2ab0037b9fa3aa35fa503d9",
        "3323845fe14aa1098ba72ea6ab9c0fee838be8eaf4266c7dae77d10d4d965851",
        "05e26de011835bb511e76ca62d0d3ba725943f6daa4dc84c94cc9028a43c92ac",
        "99e8dbc9332d24a51d23772ff426a2fab9c3fc92dd1e1840faab0e413290b7eb",
        "cd734effcbfb2da0ab1e04979777784104e9c9b5c61e1a9dec099a027073013c",
    ];
    [Fact]
    public void HeaderRecoveryMatchesFrozenPython()
    {
        var root=FindFixtureRoot();
        var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        using var manifest=JsonDocument.Parse(bytes);
        var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0, rowCount=0, kept=0, recovered=0, candidates=0;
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
            var weak=blocks.Where(b=>b.Confidence>=.5 && b.Confidence<.6).ToArray();
            var rows=TableHeaderRecovery.RepairDiscountHeaderBlocks(RowGrouper.GroupWithTotalRecovery(blocks),weak); rowCount+=rows.Count;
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
                    AddInt(hash,b.HeaderRecovered?1:0);
                    if(b.HeaderRecovered)
                    {
                        recovered++;
                        var rawText=Encoding.UTF8.GetBytes(b.TextRaw!); AddInt(hash,rawText.Length); hash.AppendData(rawText);
                    }
                }
            }
            var candidate=TableHeaderRecovery.FindStandardTableHeader(rows,weak);
            AddInt(hash,candidate?.RowIndex ?? -1);
            if(candidate is { } c) { candidates++; AddInt(hash,Array.IndexOf(weak,c.Block)); }
            Assert.True(Expected[i]==Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),$"Header recovery mismatch #{i+1}.");
        }
        Assert.Equal(5620,total); Assert.Equal(2411,rowCount); Assert.Equal(4959,kept); Assert.Equal(2,recovered); Assert.Equal(4,candidates);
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
