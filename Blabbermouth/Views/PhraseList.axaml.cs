using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blabbermouth.Data;
using Blabbermouth.Windows;

namespace Blabbermouth.Views;

public sealed partial class PhraseList : UserControl
{
    private readonly ObservableCollection<PhraseEntry> _phrases = [];

    public List<PhraseEntry> Phrases => _phrases
        .Where(x => !string.IsNullOrWhiteSpace(x.Phrase))
        .ToList();
    public List<string> PhraseTexts => _phrases
        .Select(x => x.Phrase)
        .Where(p => !string.IsNullOrWhiteSpace(p))
        .ToList();

    public PhraseList()
    {
        InitializeComponent();
        PhrasesBox.ItemsSource = _phrases;
    }

    private void AddClicked(object? sender, RoutedEventArgs e)
    {
        _phrases.Add(new());
        int newIndex = _phrases.Count - 1;

        Dispatcher.UIThread.Post(() =>
        {
            if (newIndex < 0) return;
            if (PhrasesBox.ContainerFromIndex(newIndex) is not ListBoxItem container) return;
            TextBox? textBox = container.GetVisualDescendants()
                .OfType<TextBox>()
                .FirstOrDefault(tb => tb.Name == "PhraseTextBox");
            textBox?.Focus();
            textBox?.SelectAll();
        }, DispatcherPriority.Background);

        MainWindow.SaveLastPhrases();
    }

    private void PhraseRemove(object? sender, PhraseEntry e)
    {
        _phrases.Remove(e);
        MainWindow.SaveLastPhrases();
    }

    private void PhraseMoved(object? sender, ItemMovedEventArgs e)
    {
        MainWindow.SaveLastPhrases();
    }

    private void PhraseEnterPressed(object? sender, RoutedEventArgs e)
    {
        AddClicked(sender, null!);
        MainWindow.SaveLastPhrases();
    }

    private void PhraseLostFocus(object? sender, RoutedEventArgs e)
    {
        var entry = ((sender as PhraseListItem)!.DataContext as PhraseEntry)!;
        if (string.IsNullOrWhiteSpace(entry.Phrase))
        {
            _phrases.Remove(entry);
            MainWindow.SaveLastPhrases();
        }
    }

    public void ImportPhrases(string json)
    {
        var importedPhrases = JsonSerializer.Deserialize<List<PhraseEntry>>(json, JsonContext.Default.ListPhraseEntry);
        if (importedPhrases == null) return;

        _phrases.Clear();
        foreach (PhraseEntry entry in importedPhrases)
        {
            _phrases.Add(entry);
        }
        MainWindow.SaveLastPhrases();
    }
}

