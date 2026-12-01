using System.Text;
using CDIP.Application.Features.Imports.Process;
using CDIP.Infrastructure.Csv;
using Xunit;

namespace CDIP.Infrastructure.Tests.Csv;

public sealed class CsvCustomerReaderTests
{
    private const string Header =
        "Customer ID,First Name,Last Name,National ID," +
        "Email,Phone,Birth Date,Created Date";

    private const string ValidRow =
        "CUS-001,Test,Customer,10000000146," +
        "test@example.com,05551234567,1995-05-15,2020-01-01";

    private readonly CsvCustomerReader _reader = new();

    [Fact]
    public async Task ReadAsync_ShouldReadReorderedHeadersAndQuotedFields()
    {
        string content =
            "Email,Customer ID,Last Name,First Name," +
            "National ID,Phone,Birth Date,Created Date\n" +
            "test@example.com,CUS-001,Customer,\"Test, Name\"," +
            "10000000146,,1995-05-15,2020-01-01";

        // Verify UTF-8 BOM support as well.
        byte[] bytes = new UTF8Encoding(true)
            .GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(content))
            .ToArray();

        using var stream = new MemoryStream(bytes);

        var rows = await ReadAllAsync(stream);

        var row = Assert.Single(rows);

        Assert.Equal(1, row.RowNumber);
        Assert.Equal("CUS-001", row.CustomerId);
        Assert.Equal("Test, Name", row.FirstName);
        Assert.Equal("test@example.com", row.Email);
        Assert.Equal(string.Empty, row.Phone);
        Assert.False(row.HasInvalidColumnCount);
    }

    [Theory]
    [InlineData("Customer ID,First Name")]
    [InlineData(Header + ",Unknown")]
    [InlineData(Header + ",Email")]
    public async Task ReadAsync_WithInvalidHeaders_ShouldFail(
        string header)
    {
        using var stream = CreateStream(
            $"{header}\n{ValidRow}");

        await Assert.ThrowsAsync<InvalidDataException>(
            () => ReadAllAsync(stream));
    }

    [Fact]
    public async Task ReadAsync_WithInvalidColumnCount_ShouldContinue()
    {
        using var stream = CreateStream(
            $"{Header}\nCUS-001,Test\n{ValidRow}");

        var rows = await ReadAllAsync(stream);

        Assert.Equal(2, rows.Count);

        Assert.Equal(1, rows[0].RowNumber);
        Assert.True(rows[0].HasInvalidColumnCount);

        Assert.Equal(2, rows[1].RowNumber);
        Assert.False(rows[1].HasInvalidColumnCount);
    }

    [Fact]
    public async Task ReadAsync_WithInvalidUtf8_ShouldFail()
    {
        byte[] bytes = Encoding.UTF8
            .GetBytes($"{Header}\n")
            .Concat(new byte[] { 0xFF, 0xFE })
            .ToArray();

        using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => ReadAllAsync(stream));
    }

    [Fact]
    public async Task ReadAsync_WithoutCustomerRows_ShouldFail()
    {
        using var stream = CreateStream(Header);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => ReadAllAsync(stream));
    }

    private async Task<List<CsvCustomerRow>> ReadAllAsync(
        Stream stream)
    {
        var rows = new List<CsvCustomerRow>();

        await foreach (var row in _reader.ReadAsync(stream))
        {
            rows.Add(row);
        }

        return rows;
    }

    private static MemoryStream CreateStream(string content)
    {
        return new MemoryStream(
            Encoding.UTF8.GetBytes(content));
    }
}