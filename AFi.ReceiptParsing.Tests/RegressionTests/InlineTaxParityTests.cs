using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class InlineTaxParityTests
{
    private static readonly string[] Expected =
    [
        "222b086b3e551221eeeb29e406138d6aabd30b8f13e425f52685a3dbe64a7c39",
        "a5c669ae3caf494924bf774584511133c1171a554bff4d36d56202a51de59f1f",
        "f086611902cdfb2935acf796ef7ee15dd761dc3b32ff06ee7fe64f58a7d78914",
        "01f2952c48eb32510ab7d77c7fc9351aa3685ba3b2d5c08fd50eba5dfeb2aa01",
        "341745c6ac6a920de223c2ce8b81dc5e2a095fbf5bf6c5ef8fd91ea0479f83e6",
        "3c1e09c6c6be286397974afdc4075d97825b857dde046bfd106430b62b2c59b8",
        "c90f7cf46efdca30cf133f52a93cc0ec76dea144fa6ee16a21ac46d5ed253cf5",
        "3af1eea4642ff66cbd07625be740a5deaf7cf8ef53298136bc13d4e591c6826e",
        "ac3e59c0cabf4e261b1fa441284a33d3f73ed75d9e55ab540d86381e508f1ee0",
        "c90f7cf46efdca30cf133f52a93cc0ec76dea144fa6ee16a21ac46d5ed253cf5",
        "866004c74db67dbed426da8f74cfb93b118cd2143985c5cd5909ae414cdf9faa",
        "2b54b066c8c3196cc62371fa1c1d138ff1aadb781fa78bdd556aa5d5329da992",
        "d4953ccad2f22a1a80250824d68f6db6d780c43bcaf9c43fba8cb78c0666167c",
        "cfcbae0796ec8338c4e54b07e1fc3fe6fa97d50cebd5289b6f5bf546592c19e8",
        "146313d0b734937f162aca5246e40ca536dfd312ea28f0aa22ab3ae12ff0ba49",
        "aa7ae5b0a2b70292655c3feaf733cbec86ac917657cffcc5f9e58875015f7b70",
        "fb20549164fa02c26369b17732f0df6fd680bf239d8c365f771cd54955556d14",
        "3cf067b512d9efcb89f5d397d34082b99b15ae258ee748e8ec9a54e10c0d6d38",
        "3f7a6d5f56f9ec572121b6f3c676a8261c0a15b9e8c27b7e572cce40252a461f",
        "d917057ebd597c3da46383897f7e7af5868f0589770a1485dcb74935161a61f6",
        "85f16bca6843446d3ab303e5bcc8a02b677a4060d78cd33a5e586814f2072571",
        "3b4f528afdce9ff5a1e74f0784f81da642755193eef1a784cd94935121a55fc7",
        "c570d096578187e7b7a4fc98abfd4b487a53908dd087d4ca882f91bcd4fe2f45",
        "58a028fb362924bef894fdc08740e551d1c294405b06cb052cec2b85908a7614",
        "9e4bfd06bf39f876644c587c110bd55873cdf8e1e5c817005750035da97eb918",
        "8914c57ee80371c1069c7ff16aaf460947e5ddc102274dd57b629a775a9f5ac8",
        "6c56787df505a5865743d290d62d09bc6ee0841ae3a1f6656cf4ff8c7a511dc6",
        "59c1d2ecabdfd3b4f2c15b75294ba69597801a81f51ee0c4d90e8c80a56d74da",
        "a11e4da3dbac1188b3d2f5ed7b9303ae78f011965fbc599b140ea7fe25992fc9",
        "fe1eb0c2e7a51e14f0ba73b01cbf1c33fdc55088f66b3601bc45aa980acbeb4a",
        "06e6fe191f154676ae0d2c54ec7a8a34ae1f0447937febdbf29afe2be3d4d19c",
        "2cbec53bbd325a227f5b916ac06e3e6198008023752540f9414789ac8911c629",
        "2d6464424bc7ef73d9e80777f2592ff4d9b4a87dcd274011619a42874667a704",
        "31ee0f7c6c5da08ef57dacffa84d228b247f015e754632cc9d0379611dc64ee2",
        "13721004efa4450522f558c0d0545a777c74b19fdb008951e2d1371d03ab1d5f",
        "ec89e80f6209cbc0a0e935dcfa06c253ece4c556a446f4761ffeb1229d9328ef",
        "85f432b06bbfeb0d6029b7d72a5f5db47eff7c40cca30250c211f1e7b7e3d219",
        "4c9ead13a0ad95dc8313c4b828536f35eceda394bd21f5b1251e048c69d65aed",
        "1f47df73a15f4fa87b9db8615429c63d04f0331a2d59076157acdcf941ba2150",
        "efeb76050db9f4ef14541727c32c5d8e9e5be87f88a0b85649253814466d84a2",
        "ac545b9095cf6087d8597cb30c9747829a6216eb466f0c61882030c4c3789d3f",
        "63a2592b879c7f78efd2a365f00c292232ccfd125a9bec6cc2d5ec3ada9ea34b",
        "4e4e1ad56e1a18f8a647b2fd5259c7ffad3ef19f59fbc84aee3db2c90836ef72",
        "3f98aa3794cf1c569759ab64040cd42b36a80681d4b8419fc9248c83879acdcd",
        "429a6ec06ac385d2f920e2f52d10b4d60cef8aabe27a5db16b0fa93714491c5a",
        "0d539b8c0bb6b711d997eed1629b444cd8345e4740d65a7376a91d062fc9ee11",
        "63f47d8a9c7679fcc4b059d5d9d5700db4eec08c635cbe36fca53035074ad513",
        "83821cfbe10dee42bebfa680b29d8ed4b1863b3fbb8f43e7e94b14fef70f96bf",
        "455f74c7c06ba27afb8e727a8f734ab56910b0003489e5b085ddd3d8a407129b",
        "975e7a3b8570c81f84093bd6bd3ecfa07b8616c5a21569433b233e3ecb86355a",
        "7b19eaefd3c852a729639eabfaa540e7a5b509410581231e006057e811ca0d5e",
        "63a2592b879c7f78efd2a365f00c292232ccfd125a9bec6cc2d5ec3ada9ea34b",
        "114431e4eb0b72a7afa50d1ca20dc4dd15b125169e80368cf723cff2815e2fc0",
        "13721004efa4450522f558c0d0545a777c74b19fdb008951e2d1371d03ab1d5f",
        "58a028fb362924bef894fdc08740e551d1c294405b06cb052cec2b85908a7614",
        "866004c74db67dbed426da8f74cfb93b118cd2143985c5cd5909ae414cdf9faa",
        "d4953ccad2f22a1a80250824d68f6db6d780c43bcaf9c43fba8cb78c0666167c",
        "2b54b066c8c3196cc62371fa1c1d138ff1aadb781fa78bdd556aa5d5329da992",
        "602cf4676e0b037e6488fe6d1ec570bce88b60a754a215f581ab3dbe04cfbf15",
        "6e5b4846b5f1d89dcb8db6dc269afb15791826619cef4ff231c0aa30bc932319",
        "f71c505c534c829e951c823a833e8e1a2b46d20bd1151da26481b1a29ef4f73d",
        "80692da093489eeadf4add42fd4190ec63249799114b27a9e9fdcca84dba06e9",
        "13721004efa4450522f558c0d0545a777c74b19fdb008951e2d1371d03ab1d5f",
        "6d4e07ab4bc0347fa70e8a09e2a4bde9aa73fc876eed91f667831d248ab935b0",
        "63f47d8a9c7679fcc4b059d5d9d5700db4eec08c635cbe36fca53035074ad513",
        "975e7a3b8570c81f84093bd6bd3ecfa07b8616c5a21569433b233e3ecb86355a",
        "9e4bfd06bf39f876644c587c110bd55873cdf8e1e5c817005750035da97eb918",
        "9e4bfd06bf39f876644c587c110bd55873cdf8e1e5c817005750035da97eb918",
        "c90f7cf46efdca30cf133f52a93cc0ec76dea144fa6ee16a21ac46d5ed253cf5",
        "1a472f970577c7c41d364ff95e61baa1f8b8ed0ff67c9eb1746a93c130650936",
        "ac3e59c0cabf4e261b1fa441284a33d3f73ed75d9e55ab540d86381e508f1ee0",
        "146313d0b734937f162aca5246e40ca536dfd312ea28f0aa22ab3ae12ff0ba49",
        "aa7ae5b0a2b70292655c3feaf733cbec86ac917657cffcc5f9e58875015f7b70",
    ];
    [Fact]
    public void AllFrozenDocumentsMatchPythonTaxFormatsAndTotals()
    {
        var root=FindFixtureRoot();var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes);var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength());Assert.Equal(73,Expected.Length);
        int blocksCount=0,rowCount=0,inlineCount=0,priceCount=0,inlineDocs=0,priceDocs=0,corrections=0,totals=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i];var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path));Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes);var raw=doc.RootElement.GetProperty("input").GetProperty("blocks");blocksCount+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>();foreach(var rawBlock in raw.EnumerateArray())if(OcrBlockDecoder.TryDecode(rawBlock,out var decoded))blocks.Add(decoded!);
            var rows=RowPreparationPipeline.PreparePrefix(blocks,s=>ProductRowParser.ParseProductRow(s)).ToArray();rowCount+=rows.Length;
            var discount=DiscountTotalRecovery.RecoverDiscountTotal(blocks);
            if(discount is not null&&rows.Length>0)rows[0]=new OcrRow{Blocks=new[]{rows[0].Blocks[0].CopyForProcessing(discountConfirmation:discount)}.Concat(rows[0].Blocks.Skip(1)).ToArray()};
            var inline=InlineTaxProductParser.ParseInlineTaxProducts(rows);
            var price=InlineTaxProductParser.ParseTaxPriceFirstProducts(rows);
            inlineCount+=inline.Count;priceCount+=price.Count;if(inline.Count>0)inlineDocs++;if(price.Count>0)priceDocs++;
            var result=ReceiptTotalResolver.FindTotal(rows,(r,e)=>PriceFirstProductParser.ConfirmPriceFirst(r,e,InlineTaxProductParser.ConfirmInlineTax),InlineTaxProductParser.ConfirmInlineTax);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach(var items in new[]{inline,price})
            {
                AddInt(hash,items.Count);
                foreach(var item in items)
                {
                    AddText(hash,item.Name);AddText(hash,item.NameRaw);AddDouble(hash,item.Quantity);AddDouble(hash,item.Price);AddDouble(hash,item.Total);
                    foreach(string key in new[]{"price_raw","total_raw","payment_raw"})
                    {
                        if(item.AdditionalFields is not null&&item.AdditionalFields.TryGetValue(key,out var v)){AddInt(hash,1);AddDouble(hash,v.GetDouble());corrections++;}
                        else AddInt(hash,0);
                    }
                }
            }
            AddInt(hash,result.Amount.HasValue?1:0);if(result.Amount.HasValue){AddDouble(hash,result.Amount.Value);totals++;}AddText(hash,result.Line??"");
            Assert.True(Expected[i]==Hex(hash.GetHashAndReset()),$"Tax formats mismatch #{i+1}.");
        }
        Assert.Equal(5620,blocksCount);
        Assert.Equal(2426,rowCount);
        Assert.Equal(16,inlineCount);
        Assert.Equal(6,priceCount);
        Assert.Equal(4,inlineDocs);
        Assert.Equal(2,priceDocs);
        Assert.Equal(4,corrections);
        Assert.Equal(73,totals);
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
