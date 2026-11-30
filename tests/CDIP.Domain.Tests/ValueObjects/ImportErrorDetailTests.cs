using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.ValueObjects;

public sealed class ImportErrorDetailTests
{
    [Fact]
    public void Constructor_WithValidArguments_ShouldCreateDetail()
    {
        var detail = new ImportErrorDetail(
            " INVALID_EMAIL ",
            " Invalid email address. ",
            " Email ");

        Assert.Equal("INVALID_EMAIL", detail.ErrorCode);
        Assert.Equal("Invalid email address.", detail.ErrorMessage);
        Assert.Equal("Email", detail.InvalidField);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithInvalidErrorCode_ShouldThrow(
        string? errorCode)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() =>
            new ImportErrorDetail(errorCode!, "Invalid value."));

        Assert.Equal("errorCode", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithInvalidErrorMessage_ShouldThrow(
        string? errorMessage)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() =>
            new ImportErrorDetail("INVALID_VALUE", errorMessage!));

        Assert.Equal("errorMessage", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithMissingInvalidField_ShouldSucceed(
        string? invalidField)
    {
        var detail = new ImportErrorDetail(
            "INVALID_ROW",
            "Invalid row.",
            invalidField);

        Assert.Null(detail.InvalidField);
    }

    [Fact]
    public void Details_WithSameValues_ShouldBeEqual()
    {
        var first = new ImportErrorDetail(
            "INVALID_EMAIL", "Invalid email.", "Email");

        var second = new ImportErrorDetail(
            "INVALID_EMAIL", "Invalid email.", "Email");

        Assert.Equal(first, second);
    }
}