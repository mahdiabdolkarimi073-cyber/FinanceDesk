using System.Globalization;

namespace NovinAccounting.Domain.Services;

public static class InputValidation
{
    public static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return input
            .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
            .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9')
            .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
            .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9');
    }

    public static string NormalizeNumberText(string? input) =>
        NormalizeDigits(input).Replace(",", "").Replace("،", "").Trim();

    public static bool TryParseDecimal(string? input, out decimal value)
    {
        value = 0m;
        var normalized = NormalizeNumberText(input);
        if (string.IsNullOrEmpty(normalized)) return false;
        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    public static bool TryParseNonNegativeDecimal(string? input, bool allowEmptyAsZero, out decimal value)
    {
        var normalized = NormalizeNumberText(input);
        if (string.IsNullOrEmpty(normalized))
        {
            value = 0m;
            return allowEmptyAsZero;
        }
        if (!TryParseDecimal(normalized, out value)) return false;
        return value >= 0m;
    }

    public static bool TryParsePositiveDecimal(string? input, out decimal value)
    {
        if (!TryParseDecimal(input, out value)) return false;
        return value > 0m;
    }

    public static bool TryParseInt(string? input, out int value)
    {
        value = 0;
        var normalized = NormalizeNumberText(input);
        if (string.IsNullOrEmpty(normalized)) return false;
        return int.TryParse(normalized, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseJalaliDate(string? yearText, string? monthText, string? dayText, out DateTime gregorian)
    {
        gregorian = default;
        if (!TryParseInt(yearText, out var y)
            || !TryParseInt(monthText, out var m)
            || !TryParseInt(dayText, out var d))
            return false;

        try
        {
            gregorian = PersianCalendarHelper.ToGregorian(y, m, d);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    public static bool IsValidTaxRate(decimal taxRate) => taxRate >= 0m && taxRate <= 100m;

    public static bool IsValidJalaliYear(int year) => year >= 1300 && year <= 1500;
}
