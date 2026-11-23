namespace Blabbermouth.Attributes;

public sealed class InitialValueAttribute<T> : Attribute
{
    public T Value { get; }
    public bool Eval { get; }
    public InitialValueAttribute(T value)
    {
        Value = value;
    }
}
public sealed class InitialValueAttribute : Attribute
{
    public string Expression { get; }
    public InitialValueAttribute(string expression)
    {
        Expression = expression;
    }
}