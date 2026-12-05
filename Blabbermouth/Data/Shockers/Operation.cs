using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Blabbermouth.Core;
using Blabbermouth.Util;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Blabbermouth.Data.Shockers;

public sealed partial class Operation : ObservableObject
{
    [ObservableProperty] public partial OperationKind Kind { get; set; }
    [ObservableProperty] public partial double Length { get; set; }
    [ObservableProperty] public partial int Strength { get; set; }
    [ObservableProperty] public partial string FilePath { get; set; } = "";
    [ObservableProperty] public partial string Arguments { get; set; } = "";
    [ObservableProperty] public partial bool WaitForCompletion { get; set; }

    [JsonConstructor]
    public Operation() { }

    public Operation(OperationKind kind, double length, int strength)
    {
        if (kind is not OperationKind.Shock and not OperationKind.Vibration)
            throw new ArgumentException($"Must be {OperationKind.Shock} or {OperationKind.Vibration}, was {kind}.", nameof(kind));
        Kind = kind;
        Length = length;
        Strength = strength;
    }

    public Operation(OperationKind kind, string filePath)
    {
        if (kind is not OperationKind.Sound and not OperationKind.Application)
            throw new ArgumentException($"Must be {OperationKind.Sound}, was {kind}.", nameof(kind));
        Kind = kind;
        FilePath = filePath;
    }

    public Operation(OperationKind kind, string filePath, string arguments)
    {
        if (kind is not OperationKind.Sound and not OperationKind.Application)
            throw new ArgumentException($"Must be {OperationKind.Application}, was {kind}.", nameof(kind));
        Kind = kind;
        FilePath = filePath;
        Arguments = arguments;
    }

    public Operation(OperationKind kind, double length)
    {
        if (kind is not OperationKind.Wait and not OperationKind.Beep)
            throw new ArgumentException($"Must be {OperationKind.Wait} or {OperationKind.Beep}, was {kind}.", nameof(kind));
        Kind = kind;
        Length = length;
        WaitForCompletion = true;
    }

    public Operation(OperationKind kind)
    {
        if (kind is not OperationKind.Stop)
            throw new ArgumentException($"Must be {OperationKind.Stop}, was {kind}.", nameof(kind));
        Kind = kind;
        WaitForCompletion = true;
    }

    public async Task<List<Result>> Perform(bool forceWait)
    {
        List<Result> results = [];
        bool wait = forceWait || WaitForCompletion;
        switch (Kind)
        {
            case OperationKind.Shock:
                results.AddRange(await ShockerManager.Operate(Strength, Length, ShockerAction.Shock));
                if (wait && !results.Any(r => r is Failure))
                {
                    await Task.Delay((int)(Length * 1000));
                }
                break;
            case OperationKind.Vibration:
                results.AddRange(await ShockerManager.Operate(Strength, Length, ShockerAction.Vibrate));
                if (wait && !results.Any(r => r is Failure))
                {
                    await Task.Delay((int)(Length * 1000));
                }
                break;
            case OperationKind.Beep:
                results.AddRange(await ShockerManager.Operate(Strength, Length, ShockerAction.Beep));
                if (wait && !results.Any(r => r is Failure))
                {
                    await Task.Delay((int)(Length * 1000));
                }
                break;
            case OperationKind.Stop:
                results.AddRange(await ShockerManager.Operate(50, 1000, ShockerAction.End));
                break;
            case OperationKind.Sound:
                try
                {
                    if (wait)
                        await PlaybackManager.PlayAudio(FilePath);
                    else
                        _ = PlaybackManager.PlayAudio(FilePath);
                }
                catch (Exception ex)
                {
                    results.AddRange(new Failure($"Error playing sound '{FilePath}': {ex}"));
                }
                break;
            case OperationKind.Application:
                try
                {
                    ProcessStartInfo psi = new(FilePath) { UseShellExecute = true, Arguments = Arguments };
                    using Process? process = Process.Start(psi);
                    if (wait && process is not null)
                    {
                        await process.WaitForExitAsync();
                    }
                }
                catch (Exception ex)
                {
                    results.AddRange(new Failure($"Error launching application '{FilePath}': {ex}"));
                }
                break;
            case OperationKind.Wait:
                await Task.Delay((int)(Length * 1000));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown operation kind");
        }

        return results;
    }

    public Operation Clone()
    {
        return Kind switch
        {
            OperationKind.Shock or OperationKind.Vibration => new(Kind, Length, Strength)
                { WaitForCompletion = WaitForCompletion },
            OperationKind.Sound => new(Kind, FilePath),
            OperationKind.Application => new(Kind, FilePath, Arguments)
                { WaitForCompletion = WaitForCompletion },
            OperationKind.Wait or OperationKind.Beep => new(Kind, Length),
            OperationKind.Stop => new(Kind),
            _ => throw new ArgumentOutOfRangeException(nameof(Kind)),
        };
    }

    public override string ToString()
    {
        return Kind switch
        {
            OperationKind.Shock => "shock for {0} second".Plural(Length) + $" at {Strength} strength",
            OperationKind.Vibration => "vibrate for {0} second".Plural(Length) + $" at {Strength} strength",
            OperationKind.Beep => "beep for {0} second".Plural(Length),
            OperationKind.Stop => "stop all shocker operations",
            OperationKind.Sound => $"play sound '{FilePath}'",
            OperationKind.Application => $"launch application '{FilePath}'" + (string.IsNullOrWhiteSpace(Arguments) ? "" : $" with arguments '{Arguments}'"),
            OperationKind.Wait => "wait for {0} second".Plural(Length),
            _ => "???",
        };
    }

    public bool EquivalentTo(Operation? other)
    {
        if (other is null || Kind != other.Kind) return false;
        return Kind switch
        {
            OperationKind.Shock or OperationKind.Vibration => Length == other.Length && Strength == other.Strength,
            OperationKind.Sound => FilePath == other.FilePath,
            OperationKind.Application => FilePath == other.FilePath && Arguments == other.Arguments,
            OperationKind.Wait or OperationKind.Beep => Length == other.Length,
            OperationKind.Stop => true,
            _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown operation kind"),
        } && WaitForCompletion == other.WaitForCompletion;
    }

    public int GetHashCodeForEquivalence()
    {
        return Kind switch
        {
            OperationKind.Shock or OperationKind.Vibration => HashCode.Combine(Kind, Length, Strength, WaitForCompletion),
            OperationKind.Sound => HashCode.Combine(Kind, FilePath, WaitForCompletion),
            OperationKind.Application => HashCode.Combine(Kind, FilePath, Arguments, WaitForCompletion),
            OperationKind.Wait or OperationKind.Beep => HashCode.Combine(Kind, Length, WaitForCompletion),
            OperationKind.Stop => HashCode.Combine(Kind, WaitForCompletion),
            _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown operation kind"),
        };
    }
}

