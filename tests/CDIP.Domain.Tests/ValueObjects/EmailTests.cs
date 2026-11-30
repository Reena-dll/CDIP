using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.ValueObjects;

public sealed class EmailTests
{
    [Theory]
    [InlineData("customer@example.com", "customer@example.com")]
    [InlineData("customer.name@example.com", "customer.name@example.com")]
    [InlineData("customer+test@example.com", "customer+test@example.com")]
    [InlineData(" Customer@example.com ", "Customer@example.com")]
    public void TryCreate_WithValidValue_ShouldReturnEmail(
        string input,
        string expected)
    {
        // Act
        var result = Email.TryCreate(input, out var email);

        // Assert
        Assert.True(result);
        Assert.NotNull(email);
        Assert.Equal(expected, email.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("customerexample.com")]
    [InlineData("@example.com")]
    [InlineData("customer@")]
    [InlineData("Customer <customer@example.com>")]
    [InlineData("first@example.com, second@example.com")]
    public void TryCreate_WithInvalidValue_ShouldReturnFalse(
        string? input)
    {
        // Act
        var result = Email.TryCreate(input, out var email);

        // Assert
        Assert.False(result);
        Assert.Null(email);
    }

    [Fact]
    public void Create_WithInvalidValue_ShouldThrowArgumentException()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            Email.Create("invalid-email"));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void Email_WithSameValue_ShouldBeEqual()
    {
        var first = Email.Create("customer@example.com");
        var second = Email.Create("customer@example.com");
        var different = Email.Create("other@example.com");

        Assert.NotSame(first, second);
        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void ToString_ShouldNotExposeSensitiveValue()
    {
        var email = Email.Create("customer@example.com");

        var result = email.ToString();

        Assert.Equal("[REDACTED]", result);
        Assert.DoesNotContain(email.Value, result);
    }
}