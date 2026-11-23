using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Data.Converters;
using Blabbermouth.Core;
using Blabbermouth.Util;

namespace Blabbermouth.Data.Shockers;

public sealed class OperationSequence : ObservableCollection<Operation>
{
    public string AsString => ToString();

    public async Task<List<Result>> Perform(bool enforceWaitingPeriod)
    {
        List<Result> results = [];

        bool forceWait = SttManager.NextSequenceMode == NextSequenceMode.Wait && enforceWaitingPeriod;

        if (enforceWaitingPeriod && SttManager.NextSequenceMode == NextSequenceMode.Interrupt)
        {
            await ShockerManager.Operate(0, 0, ShockerAction.End);
        }
        for (int i = 0; i < Count; i++)
        {
            results.AddRange(await this[i].Perform(forceWait && i == this.Count - 1));

            if (results.Any(r => r is Failure))
                break;
        }
        return results;
    }

    public OperationSequence Clone()
    {
        OperationSequence copy = [];
        foreach (Operation op in this)
        {
            copy.Add(op.Clone());
        }
        return copy;
    }

    /// <summary>
    /// Constructs a human-readable string describing the sequence of operations with proper punctuation and
    /// capitalization. The first operation is capitalized, and operations are separated by commas. Each group of
    /// operations that do not wait for completion get their own sentence, and sentences are separated by periods.
    /// </summary>
    /// <returns>
    /// A human-readable string describing the sequence of operations. E.g.
    /// <code language="csharp">
    /// OperationSequence seq =
    /// [
    ///     new(Shock, 500, 15),
    ///     new(Vibration, 1000, 20) { WaitForCompletion = true },
    ///     new(Sound, "alert.wav"),
    ///     new(Shock, 1000, 30),
    ///     new(Wait, 2000) { WaitForCompletion = true },
    /// ];
    /// string description = seq.ToString();
    /// </code>
    /// Results in:<br/>
    /// "Shock for 500ms at strength 15 and vibrate for 1000ms at strength 20. Play sound "alert.wav", shock for 1000ms at strength 30, and wait for 2000ms."
    /// </returns>
    public override string ToString()
    {
        if (Count == 0) return "Do nothing.";
        StringBuilder sb = new();
        int inSentence = 0;
        for (int i = 0; i < Count; i++)
        {
            Operation operation = this[i];
            Operation? next = i < Count - 1 ? this[i + 1] : null;
            Operation? nextNext = i < Count - 2 ? this[i + 2] : null;

            string opString = operation.ToString();
            if (i == 0)
                sb.Append(char.ToUpper(opString[0])).Append(opString[1..]);
            else
                sb.Append(opString);

            if (next is null)
            {
                sb.Append('.');
                break;
            }

            if (operation.WaitForCompletion || operation.Kind == OperationKind.Wait)
            {
                sb.Append(". Then, ");
                inSentence = 0;
            }
            else if (nextNext is null)
            {
                sb.Append(inSentence == 0 ? " and " : ", and ");
                inSentence++;
            }
            else
            {
                if (next.WaitForCompletion || next.Kind == OperationKind.Wait)
                {
                    sb.Append(inSentence == 0 ? " and " : ", and ");
                }
                else
                {
                    sb.Append(", ");
                }
                inSentence++;
            }
        }
        return sb.ToString();
    }

    protected override void InsertItem(int index, Operation item)
    {
        item.PropertyChanged += OnItemPropertyChanged;
        base.InsertItem(index, item);
        OnPropertyChanged(new(nameof(AsString)));
    }

    protected override void RemoveItem(int index)
    {
        Operation item = this[index];
        item.PropertyChanged -= OnItemPropertyChanged;
        base.RemoveItem(index);
        OnPropertyChanged(new(nameof(AsString)));
    }

    protected override void MoveItem(int oldIndex, int newIndex)
    {
        base.MoveItem(oldIndex, newIndex);
        OnPropertyChanged(new(nameof(AsString)));
    }

    protected override void SetItem(int index, Operation item)
    {
        this[index].PropertyChanged -= OnItemPropertyChanged;
        item.PropertyChanged += OnItemPropertyChanged;

        base.SetItem(index, item);
        OnPropertyChanged(new(nameof(AsString)));
    }

    protected override void ClearItems()
    {
        foreach (Operation item in this)
            item.PropertyChanged -= OnItemPropertyChanged;

        base.ClearItems();
        OnPropertyChanged(new(nameof(AsString)));
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(new(nameof(AsString)));
    }

    public bool EquivalentTo(OperationSequence? other)
    {
        if (other is null || Count != other.Count) return false;
        for (int i = 0; i < Count; i++)
        {
            if (!this[i].EquivalentTo(other[i])) return false;
        }
        return true;
    }

    public int GetHashCodeForEquivalence()
    {
        int hash = 17;
        foreach (Operation op in this)
        {
            hash = hash * 31 + op.GetHashCodeForEquivalence();
        }
        return hash;
    }
}

public sealed class PlayPauseOperationToEmojiConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        bool waitForCompletion = values.Any(v => v is true);
        bool isWaitOp = values.Any(v => v is OperationKind.Wait);
        bool isStopOp = values.Any(v => v is OperationKind.Stop);
        return (waitForCompletion || isWaitOp) && !isStopOp ? "⏸️" : "▶️";
    }
}

public sealed class WaitForCompletionTooltipConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        bool waitForCompletion = values.Any(v => v is true);
        bool isWaitOp = values.Any(v => v is OperationKind.Wait);
        return waitForCompletion || isWaitOp
            ? "This operation will wait for completion before starting the next one."
            : "This operation will not wait for completion before starting the next one.";
    }
}

public sealed class DoesWaitConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        bool waitForCompletion = values.Any(v => v is true);
        bool isWaitOp = values.Any(v => v is OperationKind.Wait);
        bool isStopOp = values.Any(v => v is OperationKind.Stop);
        return (waitForCompletion || isWaitOp) && !isStopOp;
    }
}

public sealed class WaitingIsOptionalConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is OperationKind kind)
        {
            bool isWaitOp = kind is OperationKind.Wait;
            bool isStopOp = kind is OperationKind.Stop;
            return !isWaitOp && !isStopOp;
        }
        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}