using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class JsonParityTests
{
    [Theory]
    [InlineData("{\"a\":1,\"b\":2}", "{\"b\":2.0,\"a\":1e0}", true)]
    [InlineData("[1,2]", "[2,1]", false)]
    [InlineData("{}", "{\"x\":null}", false)]
    [InlineData("1", "\"1\"", false)]
    [InlineData("0.3", "0.30000000000000004", false)]
    [InlineData("9007199254740992", "9007199254740993", false)]
    [InlineData("false", "0", false)]
    public void ExactComparison(string left, string right, bool expected) =>
        Assert.Equal(expected, JsonParity.EqualsJson(left, right));
}
