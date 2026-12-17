namespace ModernFormsNext.DataBinding;

// A generated or hand-written getter can be shared across bindings. The binding
// manager still owns metadata, notifications and conversion.
internal abstract class CompiledBindingSourceAccessor
{
    internal abstract Type SourceType { get; }
    internal abstract Type ValueType { get; }
    internal string MemberName { get; }

    private protected CompiledBindingSourceAccessor(string memberName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberName);
        if (memberName.Contains('.'))
            throw new ArgumentException("A compiled source accessor requires a direct property name.", nameof(memberName));
        MemberName = memberName;
    }

    internal abstract object? Read(object source);

    internal static CompiledBindingSourceAccessor Create<TSource, TValue>(string memberName, Func<TSource, TValue> read)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(read);
        return new TypedAccessor<TSource, TValue>(memberName, read);
    }

    private sealed class TypedAccessor<TSource, TValue>(string memberName, Func<TSource, TValue> read)
        : CompiledBindingSourceAccessor(memberName) where TSource : class
    {
        internal override Type SourceType => typeof(TSource);
        internal override Type ValueType => typeof(TValue);
        internal override object? Read(object source) => read((TSource)source);
    }
}
