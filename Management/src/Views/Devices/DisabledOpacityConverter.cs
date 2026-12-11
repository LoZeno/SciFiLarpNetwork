using System.Globalization;
using Avalonia.Data.Converters;

namespace SciFiLarpNetwork.Management.Views.Devices;

/// <summary>Dims a disabled network's tag, which also carries the disabled mark in its text.</summary>
public sealed class DisabledOpacityConverter : IValueConverter
{
    public static readonly DisabledOpacityConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is false ? 0.55 : 1.0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
