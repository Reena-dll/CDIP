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
    [InlineData("Customer@EXAMPLE.COM", "Customer@example.com")]
    [InlineData(" Customer@Example.COM ", "Customer@example.com")]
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

    [Theory]
    [InlineData(253, true)]
    [InlineData(254, true)]
    [InlineData(255, false)]
    public void TryCreate_WithDifferentLengths_ShouldValidate(
    int length,
    bool expectedResult)
    {
        // Arrange
        string domain =
            $"{new string('a', 63)}." +
            $"{new string('b', 63)}." +
            $"{new string('c', 63)}";

        int localPartLength = length - domain.Length - 1;

        string input =
            $"{new string('a', localPartLength)}@{domain}";

        // Act
        var result = Email.TryCreate(input, out var email);

        // Assert
        Assert.Equal(length, input.Length);
        Assert.Equal(expectedResult, result);

        if (expectedResult)
        {
            Assert.NotNull(email);
            Assert.Equal(input, email.Value);
        }
        else
        {
            Assert.Null(email);
        }
    }
}