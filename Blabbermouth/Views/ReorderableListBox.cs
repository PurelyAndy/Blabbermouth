using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Reflection;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blabbermouth.Util;

namespace Blabbermouth.Views;

public enum DragStyle
{
    Between,
    DirectlyOn,
    Ghost,
}

public class ReorderableListBox : ListBox
{
    private ReorderableListBoxItem? _lastTargetContainer;
    private ScrollViewer? _scrollViewer;
    private readonly DispatcherTimer _autoScrollTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _autoScrollVelocity;
    private Point _lastDragPoint;
    private int _dragOldIndex = -1;
    private RenderTargetBitmap? _ghostBitmap;
    private Thickness _ghostMargin;

    public static readonly StyledProperty<DragStyle> DragStyleProperty =
        AvaloniaProperty.Register<ReorderableListBox, DragStyle>(
            nameof(DragStyle),
            defaultValue: DragStyle.Between);

    public static readonly RoutedEvent<ItemMovedEventArgs> ItemMovedEvent =
        RoutedEvent.Register<ReorderableListBox, ItemMovedEventArgs>(
            nameof(ItemMoved),
            RoutingStrategies.Bubble);

    public DragStyle DragStyle
    {
        get => GetValue(DragStyleProperty);
        set => SetValue(DragStyleProperty, value);
    }

    public event EventHandler<ItemMovedEventArgs>? ItemMoved
    {
        add => AddHandler(ItemMovedEvent, value);
        remove => RemoveHandler(ItemMovedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(ListBox);

    public ReorderableListBox()
    {
        DragDrop.SetAllowDrop(this, true);

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);

        Styles.Add(new Style
        {
            Selector = Selectors.OfType<ListBox>(null),
            Setters =
            {
                new Setter(PaddingProperty, new Thickness(0, 4, 4, 4)),
            },
        });

        _autoScrollTimer.Tick += (_, _) => AutoScrollTick();
    }

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        return new ReorderableListBoxItem();
    }

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        return NeedsContainer<ReorderableListBoxItem>(item, out recycleKey);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer")
                        ?? this.FindDescendantOfType<ScrollViewer>();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DragStyleProperty)
        {
            PseudoClasses.Set(":ghost-drag-style", DragStyle == DragStyle.Ghost);
        }
    }

    private void UpdateAutoScroll(Point p)
    {
        const double edge = 40, maxStep = 18;
        double v = 0;
        if (p.Y < edge)
            v = -maxStep * Math.Min(1, (edge - p.Y) / edge);
        else if (p.Y > Bounds.Height - edge)
            v = maxStep * Math.Min(1, (p.Y - (Bounds.Height - edge)) / edge);

        _autoScrollVelocity = v;
        if (v != 0) _autoScrollTimer.Start(); else _autoScrollTimer.Stop();
    }

    private void AutoScrollTick()
    {
        if (_scrollViewer is not { } sv || _autoScrollVelocity == 0) { _autoScrollTimer.Stop(); return; }

        double max = Math.Max(0, sv.Extent.Height - sv.Viewport.Height);
        double y = Math.Clamp(sv.Offset.Y + _autoScrollVelocity, 0, max);
        if (y == sv.Offset.Y) return;

        sv.Offset = sv.Offset.WithY(y);
        UpdateLayout();

        if (_dragOldIndex >= 0 && GetEditableList() is { } list)
            UpdateDropTarget(this.InputHitTest(_lastDragPoint) as Visual, _lastDragPoint, _dragOldIndex, list);
    }

    public void BeginDrag(ReorderableListBoxItem source)
    {
        _ghostBitmap?.Dispose();
        _ghostBitmap = null;
        if (DragStyle != DragStyle.Ghost) return;

        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = new PixelSize(
            Math.Max(1, (int)Math.Ceiling(source.Bounds.Width * scale)),
            Math.Max(1, (int)Math.Ceiling(source.Bounds.Height * scale)));

        TextRenderingMode originMode = RenderOptions.GetTextRenderingMode(source);
        RenderOptions.SetTextRenderingMode(source, TextRenderingMode.Antialias);

        var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(source);

        RenderOptions.SetTextRenderingMode(source, originMode);

        _ghostBitmap = bitmap;
        _ghostMargin = source.Margin;
    }

    public void EndDrag()
    {
        _autoScrollTimer.Stop();
        _dragOldIndex = -1;
        ClearCurrentDropTarget();
        _ghostBitmap?.Dispose();
        _ghostBitmap = null;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (GetEditableList() is not { } list || e.DataTransfer is not ReorderDataTransfer transfer)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;

        object draggedData = transfer.Item;
        int oldIndex = list.IndexOf(draggedData);
        if (oldIndex < 0)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        _dragOldIndex = oldIndex;
        _lastDragPoint = e.GetPosition(this);
        UpdateAutoScroll(_lastDragPoint);
        UpdateDropTarget(e.Source as Visual, _lastDragPoint, oldIndex, list);
    }

    private void UpdateDropTarget(Visual? source, Point position, int oldIndex, IList list)
    {
        int newIndex = DetermineDropIndex(source, position, list, oldIndex, out bool isTopHalf, out int hoveredIndex);
        bool ghost = DragStyle == DragStyle.Ghost;

        // The source is collapsed in ghost mode, so hovering its slot means "no change":
        // show the ghost where the item came from, beside a neighbour.
        if (ghost && hoveredIndex == oldIndex)
        {
            hoveredIndex = oldIndex == list.Count - 1 ? oldIndex - 1 : oldIndex + 1;
            isTopHalf = oldIndex < list.Count - 1;
        }

        if ((newIndex != oldIndex || ghost) && ContainerFromIndex(hoveredIndex) is ReorderableListBoxItem target)
        {
            if (_lastTargetContainer != null && _lastTargetContainer != target)
                _lastTargetContainer.ClearDropTarget();

            switch (DragStyle)
            {
                case DragStyle.Between:
                    target.SetDropTarget(isTopHalf);
                    break;
                case DragStyle.DirectlyOn:
                    target.SetDropTarget();
                    break;
                case DragStyle.Ghost:
                    if (_ghostBitmap is not null)
                        target.SetDropTarget(_ghostBitmap, _ghostMargin.Top, _ghostMargin.Bottom, isTopHalf);
                    break;
            }
            _lastTargetContainer = target;
        }
        else
        {
            ClearCurrentDropTarget();
        }
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        ClearCurrentDropTarget();
        _autoScrollTimer.Stop();
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        ClearCurrentDropTarget();

        if (GetEditableList() is not { } list || e.DataTransfer is not ReorderDataTransfer transfer)
            return;

        object draggedData = transfer.Item;
        int oldIndex = list.IndexOf(draggedData);
        if (oldIndex < 0)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        int newIndex = DetermineDropIndex(e.Source as Visual, e.GetPosition(this), list, oldIndex, out _, out _);

        if (oldIndex == newIndex || newIndex == -1)
            return;

        if (list.TryMove(oldIndex, newIndex))
        {
            SelectedIndex = newIndex;
            e.Handled = true;
            return;
        }

        list.RemoveAt(oldIndex);
        list.Insert(newIndex, draggedData);
        SelectedIndex = newIndex;
        e.Handled = true;
    }

    private int DetermineDropIndex(Visual? source, Point listPosition, IList list, int oldIndex, out bool isTopHalf, out int hoveredIndex)
    {
        isTopHalf = false;
        hoveredIndex = -1;
        ReorderableListBoxItem? targetContainer = source?.FindAncestorOfType<ReorderableListBoxItem>();

        int newIndex = -1;
        if (targetContainer != null)
        {
            newIndex = IndexFromContainer(targetContainer);

            if (newIndex < 0 || newIndex == oldIndex)
                return -1;

            hoveredIndex = newIndex;

            Point position = this.TranslatePoint(listPosition, targetContainer) ?? default;

            isTopHalf = position.Y < targetContainer.Bounds.Height / 2;

            if (newIndex > oldIndex && isTopHalf)
            {
                newIndex--;
            }
            else if (newIndex < oldIndex && !isTopHalf)
            {
                newIndex++;
            }
        }
        else
        {
            Point position = this.TranslatePoint(listPosition, ItemsPanelRoot!) ?? default;

            int min = 0;
            int max = list.Count - 1;

            if (ItemsPanelRoot is VirtualizingStackPanel vsp)
            {
                min = vsp.FirstRealizedIndex;
                max = vsp.LastRealizedIndex;
            }
            else if (ItemsPanelRoot is VirtualizingPanel)
            {
                while (min < list.Count && ContainerFromIndex(min) is null)
                    min++;
                while (max >= 0 && ContainerFromIndex(max) is null)
                    max--;
            }

            if (min == -1 || max == -1 || min > max)
            {
                return newIndex;
            }

            int lo = min;
            int hi = max;

            while (lo <= hi)
            {
                int i = lo + ((hi - lo) >> 1);
                Control itemContainer = ContainerFromIndex(i)!;

                int order1;
                if (i <= min)
                {
                    order1 = position.Y.CompareTo(itemContainer.Bounds.Y - itemContainer.Margin.Top);
                }
                else
                {
                    Control prevContainer = ContainerFromIndex(i - 1)!;
                    double halfGap = (itemContainer.Margin.Top + prevContainer.Margin.Bottom) / 2;
                    order1 = position.Y.CompareTo(itemContainer.Bounds.Y - halfGap);
                }
                int order2 = position.Y.CompareTo(itemContainer.Bounds.Y + itemContainer.Bounds.Height / 2);

                if (order1 < 0)
                {
                    hi = i - 1;
                }
                else if (order2 > 0)
                {
                    if (i >= max)
                    {
                        newIndex = max;
                        hoveredIndex = newIndex;
                        isTopHalf = false;
                        if (newIndex < oldIndex)
                        {
                            newIndex++;
                        }
                        break;
                    }

                    Control nextContainer = ContainerFromIndex(i + 1)!;
                    double halfGap = (itemContainer.Margin.Bottom + nextContainer.Margin.Top) / 2;
                    order2 = position.Y.CompareTo(itemContainer.Bounds.Bottom + halfGap);

                    if (order2 < 0)
                    {
                        newIndex = i;
                        hoveredIndex = newIndex;
                        isTopHalf = false;
                        if (newIndex < oldIndex)
                        {
                            newIndex++;
                        }
                        break;
                    }

                    lo = i + 1;
                }
                else
                {
                    newIndex = i;
                    hoveredIndex = newIndex;
                    isTopHalf = true;
                    if (newIndex > oldIndex)
                    {
                        newIndex--;
                    }
                    break;
                }
            }

            if (newIndex == -1)
            {
                newIndex = min;
                hoveredIndex = newIndex;
                isTopHalf = true;
                if (newIndex > oldIndex)
                {
                    newIndex--;
                }
            }
        }

        return DragStyle != DragStyle.DirectlyOn ? newIndex : hoveredIndex;
    }

    private void ClearCurrentDropTarget()
    {
        _lastTargetContainer?.ClearDropTarget();
        _lastTargetContainer = null;
    }

    private IList? GetEditableList()
    {
        IList? list = ItemsSource is null ? Items : ItemsSource as IList;
        return list is { IsReadOnly: false, IsFixedSize: false } ? list : null;
    }
}