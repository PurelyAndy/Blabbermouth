using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Blabbermouth.UI;

public static class InfoText
{
    public static readonly AttachedProperty<string?> InfoTextProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>(
            "InfoText",
            typeof(InfoText));

    static InfoText()
    {
        InfoTextProperty.Changed.AddClassHandler<TextBox>((textBox, e) =>
            ((IPseudoClasses)textBox.Classes).Set(":has-info", !string.IsNullOrEmpty(e.NewValue as string))
        );
    }

    public static string? GetInfoText(TextBox element) =>
        element.GetValue(InfoTextProperty);

    public static void SetInfoText(TextBox element, string? value) =>
        element.SetValue(InfoTextProperty, value);
}