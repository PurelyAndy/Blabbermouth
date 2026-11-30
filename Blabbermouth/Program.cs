using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace Blabbermouth;

internal sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .ConfigureFonts(fontManager =>
            {
                fontManager.AddFontCollection(new InterFontCollection());
            });
}

public sealed class InterFontCollection : EmbeddedFontCollection
{
    public InterFontCollection() : base(
        new("fonts:Inter", UriKind.Absolute),
        new("avares://Blabbermouth/Assets/Inter", UriKind.Absolute))
    {
    }
}