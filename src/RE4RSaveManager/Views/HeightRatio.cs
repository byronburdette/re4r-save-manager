namespace RE4RSaveManager;

public sealed class HeightRatio : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type target, object parameter, System.Globalization.CultureInfo culture) => value is double w && w > 0 ? w * 9 / 16 : 140d;
    public object ConvertBack(object value, Type target, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
