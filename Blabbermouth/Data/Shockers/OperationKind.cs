using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Blabbermouth.Data.Shockers;

public enum OperationKind
{
    Shock,
    Vibration,
    Beep,
    Stop,
    Sound,
    Application,
    Wait,
}

public sealed class OperationKindEmojiConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is OperationKind effect)
        {
            return effect switch
            {
                OperationKind.Shock => "⚡",
                OperationKind.Vibration => "📳",
                OperationKind.Beep => "🚨",
                OperationKind.Stop => "🛑",
                OperationKind.Sound => "🔊",
                OperationKind.Application => "🖥️",
                OperationKind.Wait => "⏳",
                _ => null,
            };
        }
        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}