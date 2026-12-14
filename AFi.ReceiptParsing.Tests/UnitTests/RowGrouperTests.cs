using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class RowGrouperTests
{
    private static OcrBlock Block(string text, double x, double y, double confidence = 1) => new()
    {
        Text = text, Confidence = confidence,
        BoundingBox = [new(x,y),new(x+10,y),new(x+10,y+2),new(x,y+2)]
    };
    [Theory]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1000000001d)]
    public void InvalidThreshold(double threshold) => Assert.Empty(RowGrouper.GroupBase([Block("A",0,0)],threshold));
    [Fact]
    public void EmptyAndNull() { Assert.Empty(RowGrouper.GroupBase(null)); Assert.Empty(RowGrouper.GroupBase([])); }
    [Fact]
    public void FiltersOnlyExpectedBlocks()
    {
        var rows = RowGrouper.GroupBase([null, Block("",0,0),Block("\u001c",0,0),Block("#*. ",0,0),
            Block("weak",0,0,0.5999),Block("ok",0,0,0.6),Block("##\t",20,0),Block("bad",0,-1)]);
        Assert.Equal(new[]{"ok","##\t"}, Assert.Single(rows).Blocks.Select(x=>x.Text));
    }
    [Fact]
    public void SortsRowsAndColumns()
    {
        var rows=RowGrouper.GroupBase([Block("C",0,50),Block("B",20,0),Block("A",0,1)]);
        Assert.Equal(2,rows.Count); Assert.Equal(new[]{"A","B"},rows[0].Blocks.Select(x=>x.Text));
        Assert.Equal("C",Assert.Single(rows[1].Blocks).Text);
    }
    [Fact]
    public void UsesRunningMeanAndInclusiveThreshold()
    {
        var rows=RowGrouper.GroupBase([Block("a",0,0),Block("b",0,10),Block("c",0,15),Block("d",0,25)],10);
        Assert.Equal(2,rows.Count); Assert.Equal(3,rows[0].Blocks.Count);
        Assert.Equal("d",Assert.Single(rows[1].Blocks).Text);
    }
    [Fact]
    public void StableEqualKeysAndZeroThreshold()
    {
        var rows=RowGrouper.GroupBase([Block("b",0,0),Block("a",0,0),Block("c",0,0.01)],0);
        Assert.Equal(2,rows.Count); Assert.Equal(new[]{"b","a"},rows[0].Blocks.Select(x=>x.Text));
    }
    [Fact]
    public void CopiesInputAndPreservesText()
    {
        var b=Block("  A  ",0,0); var output=Assert.Single(Assert.Single(RowGrouper.GroupBase([b])).Blocks);
        Assert.NotSame(b,output); Assert.NotSame(b.BoundingBox,output.BoundingBox);
        Assert.Equal(b.Text,output.Text); Assert.Equal(b.BoundingBox,output.BoundingBox);
    }
}
