using System;
using Avalonia.Interactivity;

namespace Blabbermouth;

public class ItemMovedEventArgs : RoutedEventArgs
{
    public int OldIndex { get; }
    public int NewIndex { get; }

    public ItemMovedEventArgs(RoutedEvent routedEvent, int oldIndex, int newIndex) : base(routedEvent)
    {
        OldIndex = oldIndex;
        NewIndex = newIndex;
    }
}