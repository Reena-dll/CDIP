using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.ValueObjects;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("05551234567", "+905551234567")]
    [InlineData("5551234567", "+905551234567")]
    [InlineData("+905551234567", "+905551234567")]
    [InlineData("0555 123 45 67", "+905551234567")]
    [InlineData("00905551234567", "+905551234567")]
    [InlineData("02121234567", "+902121234567")]
    public void TryCreate_WithValidNumber_ShouldNormalize(
        string input,
        string expected)
    {
        var result = PhoneNumber.TryCreate(
            input, out var phoneNumber);

        Assert.True(result);
        Assert.NotNull(phoneNumber);
        Assert.Equal(expected, phoneNumber.Value);
        Assert.Equal(13, phoneNumber.Value.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("12345")]
    [InlineData("0555123456")]
    [InlineData("055512345678")]
    [InlineData("05551234A67")]
    [InlineData("+4915123456789")]
    [InlineData("0000000000")]
    [InlineData("6551234567")]
    public void TryCreate_WithInvalidNumber_ShouldReturnFalse(
        string? input)
    {
        var result = PhoneNumber.TryCreate(
            input, out var phoneNumber);

        Assert.False(result);
        Assert.Null(phoneNumber);
    }

    [Fact]
    public void Create_WithInvalidNumber_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            PhoneNumber.Create("123"));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void PhoneNumber_WithSameNormalizedValue_ShouldBeEqual()
    {
        var first = PhoneNumber.Create("05551234567");
        var second = PhoneNumber.Create("+905551234567");

        Assert.NotSame(first, second);
        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());

        Assert.Equal("[REDACTED]", first.ToString());
    }
}