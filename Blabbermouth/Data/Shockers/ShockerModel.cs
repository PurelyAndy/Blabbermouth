using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Blabbermouth.Data.Shockers;

public enum ShockerModel
{
    CaiXianlin,
    Petrainer,
}

public sealed class ShockerModelConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is ShockerModel effect)
        {
            return effect switch
            {
                ShockerModel.CaiXianlin => "CaiXianlin/SmallOne",
                ShockerModel.Petrainer => "Petrainer",
                _ => null,
            };
        }
        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}