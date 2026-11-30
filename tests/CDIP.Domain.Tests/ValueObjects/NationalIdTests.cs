using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.ValueObjects;

public sealed class NationalIdTests
{
    [Theory]
    [InlineData("10000000146", "10000000146")]
    [InlineData(" 10000000146 ", "10000000146")]
    [InlineData("19090909018", "19090909018")]
    [InlineData(" 19090909018 ", "19090909018")]
    public void TryCreate_WithValidValue_ShouldReturnNationalId(
        string input,
        string expected)
    {
        // Act
        var result = NationalId.TryCreate(input, out var nationalId);

        // Assert
        Assert.True(result);
        Assert.NotNull(nationalId);
        Assert.Equal(expected, nationalId.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1000000014")]
    [InlineData("100000001460")]
    [InlineData("00000000000")]
    [InlineData("10000000A46")]
    [InlineData("１０００００００１４６")]
    [InlineData("10000000156")]
    [InlineData("10000000147")]
    public void TryCreate_WithInvalidValue_ShouldReturnFalse(
        string? input)
    {
        // Act
        var result = NationalId.TryCreate(input, out var nationalId);

        // Assert
        Assert.False(result);
        Assert.Null(nationalId);
    }

    [Fact]
    public void Create_WithInvalidValue_ShouldThrowArgumentException()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            NationalId.Create("123"));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void NationalId_WithSameValue_ShouldBeEqual()
    {
        var first = NationalId.Create("10000000146");
        var second = NationalId.Create("10000000146");
        var different = NationalId.Create("19090909018");

        Assert.NotSame(first, second);
        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void ToString_ShouldNotExposeSensitiveValue()
    {
        var nationalId = NationalId.Create("10000000146");

        var result = nationalId.ToString();

        Assert.Equal("[REDACTED]", result);
        Assert.DoesNotContain(nationalId.Value, result);
    }
}