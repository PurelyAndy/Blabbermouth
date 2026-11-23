using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media.Imaging;

namespace Blabbermouth.Views;

[TemplatePart("PART_Handle", typeof(Control))]
public partial class ReorderableListBoxItem : ListBoxItem
{
    private Control? _handle;
    private Image? _topGhost;
    private Image? _bottomGhost;

    protected override Type StyleKeyOverride => typeof(ListBoxItem);

    public ReorderableListBoxItem()
    {
        InitializeComponent();
    }

    public void SetDragging(bool isDragging)
    {
        PseudoClasses.Set(":dragging", isDragging);
        if (!isDragging)
        {
            ClearValue(IsVisibleProperty); // this shouldn't be necessary, but it is. must be a bug.
        }
    }

    public void SetDropTarget(bool isTopHalf)
    {
        PseudoClasses.Set(":drag-top", isTopHalf);
        PseudoClasses.Set(":drag-bottom", !isTopHalf);
        PseudoClasses.Set(":drag-full", false);
        _topGhost?.IsVisible = false;
        _topGhost?.Source = null;
        _bottomGhost?.IsVisible = false;
        _bottomGhost?.Source = null;
    }

    public void SetDropTarget()
    {
        PseudoClasses.Set(":drag-full", true);
        PseudoClasses.Set(":drag-top", false);
        PseudoClasses.Set(":drag-bottom", false);
        _topGhost?.IsVisible = false;
        _topGhost?.Source = null;
        _bottomGhost?.IsVisible = false;
        _bottomGhost?.Source = null;
    }

    public void SetDropTarget(Bitmap bitmap, double marginTop, double marginBottom, bool isTopHalf)
    {
        Image? enable = isTopHalf ? _topGhost : _bottomGhost;
        Image? disable = isTopHalf ? _bottomGhost : _topGhost;
        Thickness margin = isTopHalf
            ? new(0, marginTop - Margin.Top, 0, Margin.Top + marginBottom)
            : new(0, Margin.Bottom + marginTop, 0, marginBottom - Margin.Bottom);

        enable?.Source = bitmap;
        enable?.Margin = margin;
        enable?.IsVisible = true;
        disable?.IsVisible = false;
        disable?.Source = null;

        PseudoClasses.Set(":drag-full", false);
        PseudoClasses.Set(":drag-top", false);
        PseudoClasses.Set(":drag-bottom", false);
    }

    public void ClearDropTarget()
    {
        PseudoClasses.Set(":drag-top", false);
        PseudoClasses.Set(":drag-bottom", false);
        PseudoClasses.Set(":drag-full", false);
        _topGhost?.IsVisible = false;
        _topGhost?.Source = null;
        _bottomGhost?.IsVisible = false;
        _bottomGhost?.Source = null;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_handle != null)
            _handle.PointerPressed -= OnHandlePointerPressed;

        _handle = e.NameScope.Find<Control>("PART_Handle");
        _topGhost = e.NameScope.Find<Image>("PART_TopGhost");
        _bottomGhost = e.NameScope.Find<Image>("PART_BottomGhost");

        if (_handle != null)
            _handle.PointerPressed += OnHandlePointerPressed;
    }

    private async void OnHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            ItemsControl.ItemsControlFromItemContainer(this) is not { } owner ||
            owner.ItemFromContainer(this) is not { } itemData)
            return;

        e.Handled = true;

        (owner as ReorderableListBox)?.BeginDrag(this);
        SetDragging(true);

        var dragData = new ReorderDataTransfer(itemData);
        try
        {
            await DragDrop.DoDragDropAsync(e, dragData, DragDropEffects.Move);
        }
        finally
        {
            SetDragging(false);
            (ItemsControl.ItemsControlFromItemContainer(this) as ReorderableListBox)?.EndDrag();
        }
    }
}

public sealed class ReorderDataTransfer(object item) : IDataTransfer
{
    public object Item { get; } = item;

    public IReadOnlyList<DataFormat> Formats => [];

    public IReadOnlyList<IDataTransferItem> Items => [];

    public void Dispose() { }
}