using NovinAccounting.Domain.Services;
using Xunit;

namespace NovinAccounting.Tests;

public class InputValidationTests
{
    [Theory]
    [InlineData("۱۲۳۴۵۶۷۸۹۰", "1234567890")]
    [InlineData("١٢٣٤٥٦٧٨٩٠", "1234567890")]
    [InlineData("1,250,000", "1,250,000")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizeDigits_ConvertsPersianAndArabicDigits(string? input, string expected)
    {
        Assert.Equal(expected, InputValidation.NormalizeDigits(input));
    }

    [Theory]
    [InlineData("۱،۲۵۰،۰۰۰", 1_250_000)]
    [InlineData("1,500.5", 1500.5)]
    [InlineData("0", 0)]
    public void TryParseNonNegativeDecimal_ValidValues_ReturnsTrue(string input, double expected)
    {
        Assert.True(InputValidation.TryParseNonNegativeDecimal(input, allowEmptyAsZero: false, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-10")]
    [InlineData("10abc")]
    public void TryParseNonNegativeDecimal_InvalidWhenEmptyDisallowed_ReturnsFalse(string input)
    {
        Assert.False(InputValidation.TryParseNonNegativeDecimal(input, allowEmptyAsZero: false, out _));
    }

    [Fact]
    public void TryParseNonNegativeDecimal_EmptyAllowed_ReturnsZero()
    {
        Assert.True(InputValidation.TryParseNonNegativeDecimal("  ", allowEmptyAsZero: true, out var value));
        Assert.Equal(0m, value);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("۰.۵", 0.5)]
    public void TryParsePositiveDecimal_Valid_ReturnsTrue(string input, double expected)
    {
        Assert.True(InputValidation.TryParsePositiveDecimal(input, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("")]
    [InlineData("invalid")]
    public void TryParsePositiveDecimal_Invalid_ReturnsFalse(string input)
    {
        Assert.False(InputValidation.TryParsePositiveDecimal(input, out _));
    }

    [Fact]
    public void TryParseJalaliDate_ValidPersianDigits_ConvertsCorrectly()
    {
        Assert.True(InputValidation.TryParseJalaliDate("۱۴۰۳", "۰۱", "۰۱", out var gregorian));
        Assert.Equal(new DateTime(2024, 3, 20), gregorian.Date);
    }

    [Theory]
    [InlineData("1402", "12", "30")]
    [InlineData("1403", "13", "1")]
    [InlineData("1403", "7", "31")]
    [InlineData("abc", "1", "1")]
    [InlineData("", "1", "1")]
    public void TryParseJalaliDate_Invalid_ReturnsFalse(string y, string m, string d)
    {
        Assert.False(InputValidation.TryParseJalaliDate(y, m, d, out _));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(100, true)]
    [InlineData(-1, false)]
    [InlineData(101, false)]
    public void IsValidTaxRate_ChecksRange(double rate, bool expected)
    {
        Assert.Equal(expected, InputValidation.IsValidTaxRate((decimal)rate));
    }

    [Theory]
    [InlineData(1300, true)]
    [InlineData(1405, true)]
    [InlineData(1500, true)]
    [InlineData(1299, false)]
    [InlineData(1501, false)]
    public void IsValidJalaliYear_ChecksRange(int year, bool expected)
    {
        Assert.Equal(expected, InputValidation.IsValidJalaliYear(year));
    }
}
