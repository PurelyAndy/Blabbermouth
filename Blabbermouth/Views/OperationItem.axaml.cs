using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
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
    }

    private void WaitForCompletionButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not Operation op) return;
        op.WaitForCompletion = !op.WaitForCompletion;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}