using CDIP.Application.Features.Imports.Process;
using Xunit;

namespace CDIP.Application.Tests.Features.Imports.Process;

public sealed class CustomerRowValidatorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly CustomerRowValidator _validator = new();

    [Fact]
    public void Validate_WithValidRow_ShouldCreateCustomer()
    {
        var row = CreateValidRow();

        var result = _validator.Validate(row, Now);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Customer);

        var customer = result.Customer!;

        Assert.Equal("CUS-001", customer.CustomerId);
        Assert.Equal("Test", customer.FirstName);
        Assert.Equal("Customer", customer.LastName);
        Assert.Equal("10000000146", customer.NationalId.Value);
        Assert.Equal("Test@example.com", customer.Email.Value);
        Assert.Equal("+905551234567", customer.Phone!.Value);
        Assert.Equal(new DateOnly(1995, 5, 15), customer.BirthDate);
        Assert.Equal(7, customer.Id.Version);
    }

    [Fact]
    public void Validate_WithEmptyOptionalFields_ShouldSucceed()
    {
        var row = CreateValidRow() with
        {
            Phone = "",
            BirthDate = ""
        };

        var result = _validator.Validate(row, Now);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Customer);
        Assert.Null(result.Customer!.Phone);
        Assert.Null(result.Customer.BirthDate);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_WithMultipleErrors_ShouldReturnAllErrors()
    {
        var row = CreateValidRow() with
        {
            LastName = "",
            NationalId = "12345678901",
            Email = "invalid-email",
            Phone = "123"
        };

        var result = _validator.Validate(row, Now);

        Assert.False(result.IsValid);
        Assert.Null(result.Customer);
        Assert.Equal(4, result.Errors.Count);

        Assert.Contains(result.Errors,
            x => x.ErrorCode == "REQUIRED_FIELD");

        Assert.Contains(result.Errors,
            x => x.ErrorCode == "INVALID_NATIONAL_ID");

        Assert.Contains(result.Errors,
            x => x.ErrorCode == "INVALID_EMAIL");

        Assert.Contains(result.Errors,
            x => x.ErrorCode == "INVALID_PHONE");
    }

    [Fact]
    public void Validate_WithInvalidColumnCount_ShouldFail()
    {
        var row = CreateValidRow() with
        {
            HasInvalidColumnCount = true
        };

        var result = _validator.Validate(row, Now);

        Assert.False(result.IsValid);
        Assert.Null(result.Customer);

        var error = Assert.Single(result.Errors);

        Assert.Equal(
            "INVALID_COLUMN_COUNT",
            error.ErrorCode);
    }

    [Theory]
    [InlineData("2030-01-01", "FUTURE_CREATED_DATE")]
    [InlineData("1990-01-01", "CREATED_DATE_BEFORE_BIRTH")]
    public void Validate_WithInvalidCreatedDate_ShouldFail(
        string createdDate,
        string expectedErrorCode)
    {
        var row = CreateValidRow() with
        {
            CreatedDate = createdDate
        };

        var result = _validator.Validate(row, Now);

        Assert.False(result.IsValid);
        Assert.Null(result.Customer);

        Assert.Contains(
            result.Errors,
            x => x.ErrorCode == expectedErrorCode);
    }

    private static CsvCustomerRow CreateValidRow()
    {
        return new CsvCustomerRow(
            RowNumber: 1,
            OriginalRowData: "sample-row",
            CustomerId: "CUS-001",
            FirstName: "Test",
            LastName: "Customer",
            NationalId: "10000000146",
            Email: "Test@EXAMPLE.COM",
            Phone: "05551234567",
            BirthDate: "1995-05-15",
            CreatedDate: "2020-01-01T12:00:00Z");
    }
}