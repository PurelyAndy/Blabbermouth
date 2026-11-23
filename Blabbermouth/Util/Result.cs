using System.Runtime.CompilerServices;

namespace Blabbermouth.Util;

public readonly struct Success;
public readonly record struct Failure(string Message);

public union Result(Success, Failure)
{
    public string? Message => this switch
    {
        Success => null,
        Failure res => res.Message,
    };
}