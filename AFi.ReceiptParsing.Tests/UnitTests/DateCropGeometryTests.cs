using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class DateCropGeometryTests
{
    private static OcrPoint[] Box(double x, double y, double w, double h) =>
        [new(x, y), new(x+w, y), new(x+w, y+h), new(x, y+h)];

    [Fact]
    public void ScalesCoordinatesAndReordersQuad()
    {
        var box = Box(20, 20, 200, 20);
        var plan = DateCropGeometry.Calculate(600, 400, 300, 200, box);
        Assert.Equal(new OcrPoint[] { new(40,40), new(40,80), new(440,80), new(440,40) }, plan.Quad.ToArray());
        Assert.Equal(960, plan.Width);
        Assert.Equal(96, plan.Height);
        Assert.Equal(12, plan.Border);
        Assert.Equal(984, plan.OutputWidth);
        Assert.Equal(120, plan.OutputHeight);
        Assert.Equal(Box(20,20,200,20), box);
    }

    [Fact]
    public void UsesIndependentAxisScales()
    {
        var plan = DateCropGeometry.Calculate(600, 600, 300, 200, Box(20,20,200,20));
        Assert.Equal(new OcrPoint(40,60), plan.Quad[0]);
        Assert.Equal(new OcrPoint(440,120), plan.Quad[2]);
        Assert.Equal(640, plan.Width);
        Assert.Equal(96, plan.Height);
    }

    [Theory]
    [InlineData(10,5,30,15)]
    [InlineData(150,5,450,15)]
    [InlineData(100,20,300,60)]
    [InlineData(400,40,960,96)]
    [InlineData(400,100,400,100)]
    [InlineData(1200,40,1800,60)]
    [InlineData(2400,100,1800,75)]
    [InlineData(100.5,100/2.0,193,96)]
    [InlineData(200.5,100,200,100)]
    [InlineData(201.5,100,202,100)]
    public void ComputesOutputSize(double width, double height, int expectedWidth, int expectedHeight)
    {
        var plan = DateCropGeometry.Calculate(4000, 1000, 4000, 1000, Box(0,0,width,height));
        Assert.Equal(expectedWidth, plan.Width);
        Assert.Equal(expectedHeight, plan.Height);
    }

    [Theory]
    [InlineData(9, 5)]
    [InlineData(20, 4)]
    [InlineData(19, 10)]
    [InlineData(151, 5)]
    [InlineData(0, 0)]
    [InlineData(20, 0)]
    public void RejectsUnexpectedSize(double width, double height) =>
        Assert.Throws<ArgumentException>(() => DateCropGeometry.Calculate(500,500,500,500,Box(0,0,width,height)));

    [Theory]
    [InlineData(-1,0)]
    [InlineData(0,-1)]
    [InlineData(301,0)]
    [InlineData(0,381)]
    [InlineData(double.NaN,0)]
    [InlineData(double.PositiveInfinity,0)]
    [InlineData(0,double.NegativeInfinity)]
    public void RejectsInvalidCoordinates(double x, double y) =>
        Assert.Throws<ArgumentException>(() => DateCropGeometry.Calculate(400,400,400,400,Box(x,y,100,20)));

    [Theory]
    [InlineData(0,400,400,400)]
    [InlineData(400,0,400,400)]
    [InlineData(400,400,0,400)]
    [InlineData(400,400,400,0)]
    [InlineData(400,400,-1,400)]
    public void RejectsInvalidDimensions(int w,int h,int ow,int oh) =>
        Assert.Throws<ArgumentException>(() => DateCropGeometry.Calculate(w,h,ow,oh,Box(0,0,100,20)));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void RequiresFourVertices(int count) =>
        Assert.Throws<ArgumentException>(() => DateCropGeometry.Calculate(400,400,400,400,new OcrPoint[count]));

    [Fact]
    public void AllowsImageBoundary()
    {
        var plan = DateCropGeometry.Calculate(400,400,400,400,Box(300,380,100,20));
        Assert.Equal(new OcrPoint(400,400),plan.Quad[2]);
    }

    [Fact]
    public void UsesSideLengthsRatherThanAxisAlignedBounds()
    {
        OcrPoint[] box = [new(20,20),new(100,80),new(88,96),new(8,36)];
        var plan = DateCropGeometry.Calculate(400,400,400,400,box);
        Assert.Equal(300,plan.Width);
        Assert.Equal(60,plan.Height);
        Assert.Equal(new OcrPoint[] { box[0],box[3],box[2],box[1] },plan.Quad.ToArray());
    }

    [Fact]
    public void UsesLongerOppositeSides()
    {
        OcrPoint[] box = [new(10,10),new(110,10),new(130,30),new(10,30)];
        var plan = DateCropGeometry.Calculate(400,400,400,400,box);
        Assert.Equal(360,plan.Width);
        Assert.Equal(85,plan.Height);
    }
}
