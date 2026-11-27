namespace Blabbermouth.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public sealed class NullValueAttribute<T> : Attribute
{
    public T Value { get; }
    public bool Eval { get; }
    public NullValueAttribute(T value)
    {
        Value = value;
    }
}
[AttributeUsage(AttributeTargets.Property)]
public sealed class NullValueAttribute : Attribute
{
    public string Expression { get; }
    public NullValueAttribute(string expression)
    {
        Expression = expression;
    }
}