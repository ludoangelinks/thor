using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using MremoteLP.Core.Model;
using MremoteLP.Protocols;

namespace MremoteLP.App.Converters;

/// <summary>« #RRGGBB » vers pinceau ; transparent si absent ou invalide.</summary>
public sealed class HexColorToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                brush.Freeze();
                return brush;
            }
            catch (FormatException)
            {
                // couleur invalide : ignorée
            }
        }

        return Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>État de connexion vers pastille colorée.</summary>
public sealed class StateToBrushConverter : IValueConverter
{
    private static readonly Brush Green = Freeze(new SolidColorBrush(Color.FromRgb(0x2E, 0xA0, 0x43)));
    private static readonly Brush Orange = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0x9F, 0x1F)));
    private static readonly Brush Red = Freeze(new SolidColorBrush(Color.FromRgb(0xD1, 0x34, 0x38)));
    private static readonly Brush Gray = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)));

    private static Brush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ConnectionState.Connected => Green,
        ConnectionState.Connecting or ConnectionState.Disconnecting => Orange,
        ConnectionState.Failed => Red,
        _ => Gray,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Vrai si le protocole correspond au paramètre (« Ssh ») ou, avec « Any », s'il existe.</summary>
public sealed class ProtocolMatchConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        parameter as string == "Any"
            ? value is ProtocolKind
            : value is ProtocolKind kind && string.Equals(kind.ToString(), parameter as string, StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
