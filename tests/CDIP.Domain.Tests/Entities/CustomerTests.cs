using CDIP.Domain.Entities;
using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.Entities;

public sealed class CustomerTests
{
    private static readonly DateOnly BirthDate =
        new(1995, 5, 15);

    private static readonly DateTimeOffset CreatedDate =
        new(2020, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_WithValidArguments_ShouldCreateCustomer()
    {
        // Arrange & Act
        var customer = CreateCustomer();

        // Assert
        Assert.NotEqual(Guid.Empty, customer.Id);
        Assert.Equal(7, customer.Id.Version);

        Assert.Equal("CUS-000001", customer.CustomerId);
        Assert.Equal("Test", customer.FirstName);
        Assert.Equal("Customer", customer.LastName);

        Assert.Equal("10000000146", customer.NationalId.Value);
        Assert.Equal("customer@example.com", customer.Email.Value);

        Assert.Equal("+905551234567", customer.Phone);
        Assert.Equal(BirthDate, customer.BirthDate);
        Assert.Equal(CreatedDate, customer.CreatedDate);
        Assert.Equal(TimeSpan.Zero, customer.CreatedDate.Offset);
    }

    [Fact]
    public void Constructor_WithWhitespace_ShouldTrimValues()
    {
        // Arrange & Act
        var customer = CreateCustomer(
            customerId: "  CUS-000001  ",
            firstName: "  Test  ",
            lastName: "  Customer  ",
            phone: "  +905551234567  ");

        // Assert
        Assert.Equal("CUS-000001", customer.CustomerId);
        Assert.Equal("Test", customer.FirstName);
        Assert.Equal("Customer", customer.LastName);
        Assert.Equal("+905551234567", customer.Phone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithEmptyPhone_ShouldSetPhoneToNull(
        string? phone)
    {
        // Act
        var customer = CreateCustomer(phone: phone);

        // Assert
        Assert.Null(customer.Phone);
    }

    [Theory]
    [InlineData("customerId", null)]
    [InlineData("customerId", "")]
    [InlineData("customerId", " ")]
    [InlineData("firstName", null)]
    [InlineData("firstName", "")]
    [InlineData("firstName", " ")]
    [InlineData("lastName", null)]
    [InlineData("lastName", "")]
    [InlineData("lastName", " ")]
    public void Constructor_WithInvalidRequiredField_ShouldThrow(
        string fieldName,
        string? invalidValue)
    {
        // Act
        var exception = Assert.ThrowsAny<ArgumentException>(() =>
            CreateCustomer(
                customerId: fieldName == "customerId"
                    ? invalidValue!
                    : "CUS-000001",

                firstName: fieldName == "firstName"
                    ? invalidValue!
                    : "Test",

                lastName: fieldName == "lastName"
                    ? invalidValue!
                    : "Customer"));

        // Assert
        Assert.Equal(fieldName, exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullNationalId_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new Customer(
                customerId: "CUS-000001",
                firstName: "Test",
                lastName: "Customer",
                nationalId: null!,
                email: Email.Create("customer@example.com"),
                phone: null,
                birthDate: BirthDate,
                createdDate: CreatedDate));

        Assert.Equal("nationalId", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullEmail_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new Customer(
                customerId: "CUS-000001",
                firstName: "Test",
                lastName: "Customer",
                nationalId: NationalId.Create("10000000146"),
                email: null!,
                phone: null,
                birthDate: BirthDate,
                createdDate: CreatedDate));

        Assert.Equal("email", exception.ParamName);
    }

    private static Customer CreateCustomer(
        string customerId = "CUS-000001",
        string firstName = "Test",
        string lastName = "Customer",
        string? phone = "+905551234567")
    {
        return new Customer(
            customerId: customerId,
            firstName: firstName,
            lastName: lastName,
            nationalId: NationalId.Create("10000000146"),
            email: Email.Create("customer@example.com"),
            phone: phone,
            birthDate: BirthDate,
            createdDate: CreatedDate);
    }
}