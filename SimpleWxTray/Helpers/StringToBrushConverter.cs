// ══════════════════════════════════════════════════════════════
// Helpers/StringToBrushConverter.cs  — NEW FILE
//
// Converts a hex colour string (e.g. "#ff8800") to a WPF Brush.
// Used in XAML to bind dynamic colours computed by services
// (Kp state, SFI, solar wind, etc.) to Foreground properties.
// ══════════════════════════════════════════════════════════════
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace SimpleWxTray.Helpers;

[ValueConversion(typeof(string), typeof(Brush))]
public class StringToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(s);
                return new SolidColorBrush(color);
            }
            catch { /* fall through */ }
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}