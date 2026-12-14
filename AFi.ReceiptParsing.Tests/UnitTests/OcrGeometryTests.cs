using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrGeometryTests
{
    private static OcrBlock Block(params OcrPoint[] points) => new()
    { Text = "test", Confidence = 1, BoundingBox = points };
    private static OcrBlock Rect(double x, double y) => Block(new(x,y), new(x+10,y), new(x+10,y+5), new(x,y+5));

    [Fact]
    public void Rectangle()
    {
        var b = OcrGeometry.GetBounds(Rect(2, 3));
        Assert.Equal(new OcrBounds(2,3,12,8,7,5.5), b);
        Assert.Equal(10d,b.Width); Assert.Equal(5d,b.Height);
    }

    [Fact]
    public void AsymmetricQuadrilateralUsesVertexMean()
    {
        var b = Block(new(2,1),new(10,3),new(8,9),new(1,6));
        Assert.Equal(new OcrBounds(1,1,10,9,5.25,4.75),OcrGeometry.GetBounds(b));
        Assert.Equal(new OcrPoint(5.25,4.75),OcrGeometry.GetCenter(b));
    }

    [Fact]
    public void ReversedVerticesPreserveGeometry()
    {
        var b = Rect(1,2);
        Assert.Equal(OcrGeometry.GetBounds(b),OcrGeometry.GetBounds(Block(b.BoundingBox.Reverse().ToArray())));
    }

    [Fact]
    public void FractionalCoordinates()
    {
        var b=OcrGeometry.GetBounds(Rect(.125,.375));
        Assert.Equal(new OcrBounds(.125,.375,10.125,5.375,5.125,2.875),b);
    }

    [Fact]
    public void LargeCoordinates()
    {
        var b=OcrGeometry.GetBounds(Rect(999999990,999999995));
        Assert.Equal(1e9,b.XMax); Assert.Equal(1e9,b.YMax);
        Assert.Equal(999999995d,b.XCenter); Assert.Equal(999999997.5,b.YCenter);
    }

    [Theory]
    [InlineData(12,2)] [InlineData(10,0)] [InlineData(8,-2)]
    public void SignedHorizontalGap(double x,double expected) => Assert.Equal(expected,
        OcrGeometry.HorizontalGap(OcrGeometry.GetBounds(Rect(0,0)),OcrGeometry.GetBounds(Rect(x,0))));

    [Fact]
    public void VerticalDistanceIsAbsolute()
    {
        var a=OcrGeometry.GetBounds(Rect(0,15)); var b=OcrGeometry.GetBounds(Rect(0,2));
        Assert.Equal(13d,OcrGeometry.VerticalCenterDistance(a,b));
        Assert.Equal(13d,OcrGeometry.VerticalCenterDistance(b,a));
    }

    [Theory]
    [InlineData(3,4,5)] [InlineData(0,0,0)] [InlineData(6,8,10)]
    public void SideDistance(double x,double y,double expected) => Assert.Equal(expected,
        OcrGeometry.GetDistance(new(0,0),new(x,y)),12);

    [Fact]
    public void StableSortDoesNotMutateInput()
    {
        var a=Rect(5,20); var b=Rect(5,0); var c=Rect(0,20);
        OcrBlock[] input=[a,b,c]; var points=a.BoundingBox.ToArray();
        Assert.Equal(new[]{b,a,c},OcrGeometry.SortByY(input).ToArray());
        Assert.Equal(new[]{c,a,b},OcrGeometry.SortByX(input).ToArray());
        Assert.Equal(new[]{a,b,c},input); Assert.Equal(points,a.BoundingBox);
    }

    [Fact]
    public void EmptySort() => Assert.Empty(OcrGeometry.SortByY(Array.Empty<OcrBlock>()));

    [Fact]
    public void InvalidPointCountThrows() => Assert.Throws<ArgumentException>(()=>OcrGeometry.GetBounds(Block(new OcrPoint(0,0))));
}
