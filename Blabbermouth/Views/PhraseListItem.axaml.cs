using System;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Util;
using Blabbermouth.Windows;

namespace Blabbermouth.Views;

public sealed partial class PhraseListItem : UserControl
{
    private PhraseEntry? CurrentPhrase => DataContext as PhraseEntry;
    public event EventHandler<PhraseEntry>? Remove;
    public event EventHandler<RoutedEventArgs>? EnterPressed;

    public PhraseListItem()
    {
        InitializeComponent();

        RemoveButton.Click += (_, _) => Remove?.Invoke(this, CurrentPhrase!);
    }

    private void PhraseKeyPressed(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            EnterPressed?.Invoke(this, new());
            e.Handled = true;
        }
    }

    private void ActivationButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentPhrase is not { } entry) return;
        entry.Activation = entry.Activation.Cycle();
        MainWindow.SaveLastPhrases();
    }

    private async void SequenceButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentPhrase is not { } entry) return;

        OperationSequence workingCopy = entry.Operations.Clone();
        SequenceEditorWindow window = new(workingCopy);

        if (TopLevel.GetTopLevel(this) is not Window parentWindow) return;

        if (await window.ShowDialog<bool>(parentWindow))
        {
            entry.Operations = workingCopy;
        }

        MainWindow.SaveLastPhrases();
    }

    private void CollapseButtonClicked(object? sender, RoutedEventArgs e)
    {
        SettingsPanel.IsVisible ^= true;

        CollapseButton.Content = new Path
        {
            Data = SettingsPanel.IsVisible
                ? Geometry.Parse("M 0 0 L 6 6 L 0 12")
                : Geometry.Parse("M 6 0 L 0 6 L 6 12"),
            Stroke = Brushes.White,
            StrokeThickness = 1.5,
            Stretch = Stretch.Fill,
        };
    }
}
