using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace FFXProjectEditor.Modules.BattleFormationEditor;

// NumericUpDown uses decimal. The default float-to-decimal conversion keeps only
// seven significant digits, which can write a different float back during binding.
public sealed class CameraCoordinateConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is float number && float.IsFinite(number) &&
        decimal.TryParse(number.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal result) &&
        (float)result == number
            ? result
            : AvaloniaProperty.UnsetValue;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal number ? (float)number : BindingOperations.DoNothing;
}
