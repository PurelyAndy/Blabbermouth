namespace Blabbermouth.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public sealed class InitialValueAttribute<T> : Attribute
{
    public T Value { get; }
    public bool Eval { get; }
    public InitialValueAttribute(T value)
    {
        Value = value;
    }
}
[AttributeUsage(AttributeTargets.Property)]
public sealed class InitialValueAttribute : Attribute
{
    public string Expression { get; }
    public InitialValueAttribute(string expression)
    {
        Expression = expression;
    }
}
