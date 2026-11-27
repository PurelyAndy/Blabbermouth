using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Util;
using DialogHostAvalonia;

namespace Blabbermouth.Windows;

public sealed partial class SequenceEditorWindow : Window
{
    private readonly OperationSequence _originalOperations;
    private bool _closing;

    public SequenceEditorWindow()
    {
        InitializeComponent();
        OperationSequence ops = [];
        DataContext = ops;
        OperationList.ItemsSource = ops;
        _originalOperations = ops.Clone();
    }

    public SequenceEditorWindow(OperationSequence operations) : this()
    {
        DataContext = operations;
        OperationList.ItemsSource = operations;
        _originalOperations = operations.Clone();
    }

    private void AddClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not OperationSequence ops) return;
        ops.Add(new((OperationKind)OperationKind.Vibration, (double)1, (int)20));
        UpdateWarningText();
    }

    private void OperationRemove(object? sender, Operation e)
    {
        if (DataContext is not OperationSequence ops) return;
        ops.Remove(e);
        UpdateWarningText();
    }

    private void OperationMoved(object? sender, ItemMovedEventArgs e)
    {
        if (DataContext is not OperationSequence ops) return;
        UpdateWarningText();
    }

    private void DoneClicked(object? sender, RoutedEventArgs e)
    {
        _closing = true;
        Close(true);
    }

    private void CancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is not OperationSequence ops) return;
        if (_closing) return;
        if (ops.EquivalentTo(_originalOperations)) return;

        e.Cancel = true;

        object? result = await DialogHost.Show(new DialogBox(Dialog, "Are you sure you want to discard your changes?", "Sequence modified", "Yes", "No"), Dialog);
        if (result is "No") return;

        _closing = true;
        Close(false);
    }

    private async void TestClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not OperationSequence ops) return;
        List<Failure> failures = [.. (await ops.Perform(false)).OfType<Result, Failure>()];

        if (failures.Count == 0) return;

        string message = string.Join("\n", failures.Select(f => f.Message));
        await DialogHost.Show(new DialogBox(Dialog, message, "{0} error".Plural(failures.Count), "OK"), Dialog);
    }

    private void OperationItem_OnChanged(object? sender, EventArgs e)
    {
        UpdateWarningText();
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            switch (e.Key)
            {
                case Key.C:
                    e.Handled = true;
                    await CopySelectedOperationsToClipboardAsync();
                    break;
                case Key.V:
                    e.Handled = true;
                    await PasteOperationsFromClipboardAsync();
                    break;
                case Key.X:
                    e.Handled = true;
                    await CopySelectedOperationsToClipboardAsync();
                    RemoveSelectedOperations();
                    break;
            }
        }
        if (e.Key is Key.Delete or Key.Back)
        {
            e.Handled = true;
            RemoveSelectedOperations();
        }
    }

    private void RemoveSelectedOperations()
    {
        if (DataContext is not OperationSequence ops) return;
        List<Operation> selected = OperationList.SelectedItems?.Cast<Operation>().ToList() ?? [];
        foreach (Operation op in selected)
        {
            ops.Remove(op);
        }
        UpdateWarningText();
    }

    private async Task CopySelectedOperationsToClipboardAsync()
    {
        if (DataContext is not OperationSequence) return;
        List<Operation> selected = OperationList.SelectedItems?.OfType<Operation>().ToList() ?? [];
        if (selected.Count == 0) return;

        string json = JsonSerializer.Serialize(selected, JsonContext.Default.ListOperation);
        if (Clipboard is not null)
        {
            await Clipboard.SetTextAsync(json);
        }
    }

    private async Task PasteOperationsFromClipboardAsync()
    {
        if (DataContext is not OperationSequence ops) return;
        if (Clipboard is null) return;

        string? json = await Clipboard.TryGetTextAsync();
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            List<Operation>? pasted = JsonSerializer.Deserialize<List<Operation>>(json, JsonContext.Default.ListOperation);
            if (pasted is null || pasted.Count == 0) return;

            int insertionIndex = ops.Count;
            if (OperationList.SelectedItems is not null && OperationList.SelectedItems.Count > 0)
            {
                Operation? lastSelected = OperationList.SelectedItems.OfType<Operation>().LastOrDefault();
                if (lastSelected is not null)
                {
                    insertionIndex = ops.IndexOf(lastSelected) + 1;
                }
            }

            foreach (Operation op in pasted)
            {
                ops.Insert(insertionIndex++, op.Clone());
            }

            UpdateWarningText();
        }
        catch
        {
            // Ignore malformed clipboard payloads.
        }
    }

    private void UpdateWarningText()
    {
        if (DataContext is not OperationSequence ops) return;
        bool shockerActionInGroup = false;
        bool hasMultipleShockerActions = false;
        foreach (Operation op in ops)
        {
            if ((int)op.Kind < 3)
            {
                if (shockerActionInGroup)
                {
                    hasMultipleShockerActions = true;
                    break;
                }
                shockerActionInGroup = true;
            }
            if (op.WaitForCompletion)
            {
                shockerActionInGroup = false;
            }
        }

        if (hasMultipleShockerActions)
        {
            WarningBlock.Text = "⚠️ The shocker can only perform one action at a time. ⚠️\n" +
                                "⚠️You should add waits between shocker actions. ⚠️";
            WarningBlock.Foreground = Brushes.Gold;
        }
        else
        {
            WarningBlock.Text = "No warnings";
            WarningBlock.Foreground = Brushes.White;
        }
    }
}