using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace RetroDeepInventory.UI;

/// <summary>Accepte « 12.50 » comme « 12,50 », quel que soit le réglage du système.</summary>
public sealed class PriceText : IValueConverter
{
    public static PriceText Instance { get; } = new();

    // NumericUpDown lit la saisie avec Convert et affiche la valeur avec ConvertBack.
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = (value as string)?.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price)
            ? price
            : new BindingNotification(new FormatException(), BindingErrorType.DataValidationError);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal price ? price.ToString("0.##", culture) : string.Empty;
}
