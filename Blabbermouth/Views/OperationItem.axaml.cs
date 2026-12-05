using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Blabbermouth.Core;
using Blabbermouth.Data;
using Blabbermouth.Data.Shockers;
using Blabbermouth.Util;

namespace Blabbermouth.Views;

public sealed partial class OperationItem : UserControl
{
    public event EventHandler<Operation>? Remove;
    public event EventHandler? Changed;
    public OperationItem()
    {
        InitializeComponent();

        RemoveButton.Click += (_, _) => Remove?.Invoke(this, (Operation)DataContext!);

        DataContextChanged += (_, _) => UpdateVisibility();
    }

    private void KindButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not Operation op) return;
        op.Kind = op.Kind.Cycle();
        UpdateVisibility();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void KindButtonRightClicked(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not Operation op) return;
        op.Kind = op.Kind.Cycle(true);
        UpdateVisibility();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateVisibility()
    {
        if (DataContext is not Operation op) return;
        LengthGroup.IsVisible = op.Kind is OperationKind.Shock or OperationKind.Vibration or OperationKind.Wait or OperationKind.Beep;
        StrengthGroup.IsVisible = op.Kind is OperationKind.Shock or OperationKind.Vibration;
        PathTextBox.IsVisible = op.Kind is OperationKind.Sound or OperationKind.Application;
        BrowseButton.IsVisible = op.Kind is OperationKind.Sound or OperationKind.Application;
        ArgsTextBox.IsVisible = op.Kind is OperationKind.Application;
        Grid.SetColumnSpan(PathTextBox, op.Kind is OperationKind.Sound ? 2 : 1);
    }

    private void WaitForCompletionButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not Operation op) return;
        op.WaitForCompletion = !op.WaitForCompletion;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async void BrowseButtonClicked(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageFile>? result = await this.PickFileAsync();

        if (result is not { Count: > 0 }) return;

        PathTextBox.Text = result[0].Path.LocalPath;
    }
}