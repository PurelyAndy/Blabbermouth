using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Blabbermouth.Core;
using Blabbermouth.Platform.Windows;
using Blabbermouth.Windows;

namespace Blabbermouth;

public sealed class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // UI thread exceptions
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        // async/Task exceptions
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            ShowException(e.Exception);
        };

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        Window.WindowOpenedEvent.AddClassHandler<Window>(WindowOpened);

        base.OnFrameworkInitializationCompleted();
    }

    private void WindowOpened(Window window, EventArgs e)
    {
        if (this.TryFindResource("ThemeControlLowerColor", ActualThemeVariant, out object? bgObj)
            && bgObj is Color bg
            && this.TryFindResource("ThemeForegroundColor", ActualThemeVariant, out object? fgObj)
            && fgObj is Color fg)
        {
            window.SetTitlebarColors(bg, fg, true);
        }
    }

    private static void CurrentDomain_UnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        ShowException(e.ExceptionObject as Exception);
    }

    private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        ShowException(e.Exception);
    }

    private static void ShowException(Exception? ex)
    {
        if (ex == null)
            return;
        if (ex.ToString().Contains(
                "A Task's exception(s) were not observed either by Waiting on the Task or accessing its Exception " +
                "property. As a result, the unobserved exception was rethrown by the finalizer thread."))
            return;

        Paths.EnsureDirectory(Paths.LogDirectory);
        string logPath = Path.Combine(Paths.LogDirectory,
            $"error_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.log");
        File.WriteAllText(logPath, ex.ToString());
        Dispatcher.UIThread.Invoke(() =>
        {
            Button copyButton = new()
            {
                Content = "Copy to Clipboard",
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new(10),
                Padding = new(10, 5),
            };
            copyButton.Click += (_, _) =>
            {
                MainWindow.I.Clipboard!.SetTextAsync(ex.ToString());
            };
            Grid.SetRow(copyButton, 1);
            Window errorWindow = new()
            {
                Title = "An error occurred",
                Content = new Grid
                {
                    RowDefinitions =
                    {
                        new(GridLength.Star),
                        new(GridLength.Auto),
                    },
                    Children =
                    {
                        new ScrollViewer
                        {
                            Content = new SelectableTextBlock
                            {
                                Text = ex.ToString(),
                                TextWrapping = TextWrapping.Wrap,
                                Margin = new(10),
                                VerticalAlignment = VerticalAlignment.Stretch,
                                Background = Brushes.Transparent,
                            },
                        },
                        copyButton,
                    },
                },
                Width = 600,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };
            errorWindow.ShowDialog(MainWindow.I);
        });
    }
}