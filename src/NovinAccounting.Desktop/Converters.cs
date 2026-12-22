using System.Globalization;
using System.Windows.Data;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public class PersianDateConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is DateTime dt)
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
            return $"{y:0000}/{m:00}/{d:00}";
        }
        return "";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class MoneyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is decimal d)
            return d.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
        if (value is int i)
            return i.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
        return "";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
