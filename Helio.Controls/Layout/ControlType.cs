namespace Helio.Controls.Layout;

/// <summary>
/// What a layout can do with one control type: create it, set its properties, name handlers for its events
/// </summary>
public class ControlType
{
    private protected readonly List<LayoutProperty> _properties = [];
    private protected readonly List<string> _events = [];

    internal ControlType(Type clrType, Func<Control>? create, ControlType? baseType, string? frameClass = null)
    {
        ClrType = clrType;
        Create = create;
        BaseType = baseType;
        FullName = frameClass ?? clrType.FullName!;
        IsFrame = frameClass is not null;
    }

    /// <summary>
    /// For a frame, the type of its layout's root (the class itself isn't loaded)
    /// </summary>
    public Type ClrType { get; }

    /// <summary>
    /// Namespace-qualified name, as layouts resolve it
    /// </summary>
    public string FullName { get; }

    public string Name => FullName[(FullName.LastIndexOf('.') + 1)..];

    public string Namespace => FullName.LastIndexOf('.') is >= 0 and var dot ? FullName[..dot] : "";

    /// <summary>
    /// A layout used as a control (<see cref="ControlRegistry.RegisterFrames"/>): built from its file, its content isn't edited where it's used
    /// </summary>
    public bool IsFrame { get; }

    public ControlType? BaseType { get; }

    /// <summary>
    /// Null for abstract types, which only contribute members to their subclasses
    /// </summary>
    public Func<Control>? Create { get; }

    // a data grid only hosts its own cell editor
    public bool CanHaveChildren => !IsFrame && typeof(Panel).IsAssignableFrom(ClrType) && !typeof(DataGrid).IsAssignableFrom(ClrType);

    private protected Func<Control, bool>? _sizesItself;

    /// <summary>
    /// Whether this control sets its own <see cref="Control.Size"/> during layout, so layouts don't store it and the designer has no resize handles
    /// </summary>
    public bool SizesItself(Control control) => _sizesItself?.Invoke(control) ?? BaseType?.SizesItself(control) ?? false;

    /// <summary>
    /// Properties declared on this type, without inherited ones
    /// </summary>
    public IReadOnlyList<LayoutProperty> Properties => _properties;

    /// <summary>
    /// Events declared on this type, without inherited ones
    /// </summary>
    public IReadOnlyList<string> Events => _events;

    public LayoutProperty? FindProperty(string name)
    {
        for (var type = this; type is not null; type = type.BaseType)
        {
            if (type._properties.Find(x => x.Name == name) is { } property)
                return property;
        }

        return null;
    }

    public bool HasEvent(string name)
    {
        for (var type = this; type is not null; type = type.BaseType)
        {
            if (type._events.Contains(name))
                return true;
        }

        return false;
    }
}

public sealed class ControlType<T> : ControlType where T : Control
{
    internal ControlType(Func<T>? create, ControlType? baseType) : base(typeof(T), create, baseType) {}

    public ControlType<T> Property<TValue>(string name, Func<T, TValue> get, Action<T, TValue> set)
    {
        var parse = LayoutValues.ParserFor<TValue>()
                    ?? throw new ArgumentException($"Layouts can't set {typeof(TValue).Name} properties", nameof(TValue));
        _properties.Add(new LayoutProperty<T, TValue>(name, get, set, parse));
        return this;
    }

    /// <param name="when">Null when the type always sizes itself, else whether this control does now (an AutoSize property)</param>
    public ControlType<T> AutoSized(Func<T, bool>? when = null)
    {
        _sizesItself = control => when?.Invoke((T)control) ?? true;
        return this;
    }

    public ControlType<T> Event(string name)
    {
        _events.Add(name);
        return this;
    }
}
