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

    private static readonly DateTimeOffset ValidationTime =
        new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_WithValidArguments_ShouldCreateCustomer()
    {
        var customer = CreateCustomer();

        Assert.NotEqual(Guid.Empty, customer.Id);
        Assert.Equal(7, customer.Id.Version);

        Assert.Equal("CUS-000001", customer.CustomerId);
        Assert.Equal("Test", customer.FirstName);
        Assert.Equal("Customer", customer.LastName);

        Assert.Equal("10000000146", customer.NationalId.Value);
        Assert.Equal("customer@example.com", customer.Email.Value);

        Assert.Equal("+905551234567", customer.Phone!.Value);
        Assert.Equal(BirthDate, customer.BirthDate);
        Assert.Equal(CreatedDate, customer.CreatedDate);
    }

    [Fact]
    public void Constructor_WithWhitespace_ShouldTrimValues()
    {
        var customer = CreateCustomer(
            customerId: " CUS-000001 ",
            firstName: " Test ",
            lastName: " Customer ");

        Assert.Equal("CUS-000001", customer.CustomerId);
        Assert.Equal("Test", customer.FirstName);
        Assert.Equal("Customer", customer.LastName);
    }

    [Fact]
    public void Constructor_WithMissingOptionalFields_ShouldSucceed()
    {
        var customer = new Customer(
            customerId: "CUS-000001",
            firstName: "Test",
            lastName: "Customer",
            nationalId: NationalId.Create("10000000146"),
            email: Email.Create("customer@example.com"),
            phone: null,
            birthDate: null,
            createdDate: CreatedDate,
            validationTime: ValidationTime);

        Assert.Null(customer.Phone);
        Assert.Null(customer.BirthDate);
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

        Assert.Equal(fieldName, exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullNationalId_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new Customer(
                "CUS-000001",
                "Test",
                "Customer",
                null!,
                Email.Create("customer@example.com"),
                null,
                BirthDate,
                CreatedDate,
                ValidationTime));

        Assert.Equal("nationalId", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullEmail_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new Customer(
                "CUS-000001",
                "Test",
                "Customer",
                NationalId.Create("10000000146"),
                null!,
                null,
                BirthDate,
                CreatedDate,
                ValidationTime));

        Assert.Equal("email", exception.ParamName);
    }

    [Theory]
    [InlineData("customerId", 50, true)]
    [InlineData("customerId", 51, false)]
    [InlineData("firstName", 100, true)]
    [InlineData("firstName", 101, false)]
    [InlineData("lastName", 100, true)]
    [InlineData("lastName", 101, false)]
    public void Constructor_WithDifferentFieldLengths_ShouldValidate(
        string fieldName,
        int length,
        bool isValid)
    {
        string value = new('A', length);

        Func<Customer> action = () => CreateCustomer(
            customerId: fieldName == "customerId"
                ? value
                : "CUS-000001",

            firstName: fieldName == "firstName"
                ? value
                : "Test",

            lastName: fieldName == "lastName"
                ? value
                : "Customer");

        if (isValid)
        {
            var customer = action();

            string actualValue = fieldName switch
            {
                "customerId" => customer.CustomerId,
                "firstName" => customer.FirstName,
                "lastName" => customer.LastName,
                _ => throw new InvalidOperationException()
            };

            Assert.Equal(value, actualValue);
        }
        else
        {
            var exception =
                Assert.Throws<ArgumentOutOfRangeException>(
                    () => { action(); });

            Assert.Equal(fieldName, exception.ParamName);
        }
    }

    [Fact]
    public void Constructor_WithFutureBirthDate_ShouldThrow()
    {
        var futureBirthDate = DateOnly.FromDateTime(
            ValidationTime.UtcDateTime.AddDays(1));

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreateCustomer(birthDate: futureBirthDate));

        Assert.Equal("birthDate", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithFutureCreatedDate_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreateCustomer(
                createdDate: ValidationTime.AddDays(1)));

        Assert.Equal("createdDate", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithCreatedDateBeforeBirthDate_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreateCustomer(
                createdDate: new DateTimeOffset(
                    1990, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        Assert.Equal("createdDate", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithCreatedDateOnBirthDate_ShouldSucceed()
    {
        var createdDate = new DateTimeOffset(
            1995, 5, 15, 12, 0, 0, TimeSpan.Zero);

        var customer = CreateCustomer(createdDate: createdDate);

        Assert.Equal(BirthDate, customer.BirthDate);
        Assert.Equal(createdDate, customer.CreatedDate);
    }

    [Fact]
    public void Constructor_WithNonUtcCreatedDate_ShouldConvertToUtc()
    {
        var localDate = CreatedDate.ToOffset(
            TimeSpan.FromHours(3));

        var customer = CreateCustomer(createdDate: localDate);

        Assert.Equal(CreatedDate, customer.CreatedDate);
        Assert.Equal(TimeSpan.Zero, customer.CreatedDate.Offset);
    }

    private static Customer CreateCustomer(
        string customerId = "CUS-000001",
        string firstName = "Test",
        string lastName = "Customer",
        DateOnly? birthDate = null,
        DateTimeOffset? createdDate = null)
    {
        return new Customer(
            customerId: customerId,
            firstName: firstName,
            lastName: lastName,
            nationalId: NationalId.Create("10000000146"),
            email: Email.Create("customer@example.com"),
            phone: PhoneNumber.Create("05551234567"),
            birthDate: birthDate ?? BirthDate,
            createdDate: createdDate ?? CreatedDate,
            validationTime: ValidationTime);
    }
}