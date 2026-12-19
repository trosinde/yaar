using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Yade.Manager.Core;

namespace Yade.Manager;

/// <summary>true / non-null / non-empty / non-zero → Visible; ConverterParameter "invert" flips it.</summary>
public sealed class VisibleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value switch
        {
            null => false,
            bool b => b,
            string s => s.Length > 0,
            int i => i > 0,
            System.Collections.ICollection c => c.Count > 0,
            _ => true,
        };
        if (parameter as string == "invert")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Manager state → colour of the dot in the tray menu.</summary>
public sealed class TrayDotConverter : IValueConverter
{
    private static readonly Brush Green = Frozen(0x10, 0x7C, 0x10);
    private static readonly Brush Yellow = Frozen(0xE3, 0xB1, 0x00);
    private static readonly Brush Red = Frozen(0xC4, 0x2B, 0x1C);
    private static readonly Brush Grey = Frozen(0x8A, 0x8A, 0x8A);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ManagerState.Attention => Yellow,
        ManagerState.Error => Red,
        ManagerState.Stopped => Grey,
        _ => Green,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

/// <summary>value.ToString() == parameter → true, or Visible when the target is a Visibility; used for the steps of
/// the setup assistant, the model source and the settings sections.</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var equal = string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);
        return targetType == typeof(Visibility) ? (equal ? Visibility.Visible : Visibility.Collapsed) : equal;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is not null ? parameter : Binding.DoNothing;
}

/// <summary>Part (0 to 1) × ConverterParameter (full width in pixels) → width of a bar.</summary>
public sealed class ScaleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double part && double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var full)
            ? Math.Max(0, Math.Min(1, part)) * full
            : 0d;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Height of the page area − ConverterParameter (what stands above and below in pixels) → greatest height of a
/// table, so a long one fills the window instead of a fixed height (ui-guideline section 5); at least 240.</summary>
public sealed class RemainingConverter : IValueConverter
{
    private const double Least = 240;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double height && double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var taken)
            ? Math.Max(Least, height - taken)
            : double.PositiveInfinity;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
