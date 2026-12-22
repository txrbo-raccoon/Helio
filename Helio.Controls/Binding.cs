using System.Collections.Specialized;
using System.ComponentModel;

namespace Helio.Controls;

/// <summary>
/// A live property path such as <c>Customer.Address.City</c>, compiled by the layout generator from <c>{Binding ...}</c>:
/// each step is a typed getter, so nothing is looked up by reflection. Every object along the path that implements
/// <see cref="INotifyPropertyChanged"/> is watched; replacing one re-attaches the rest of the path.
/// </summary>
// shortcut: subscriptions keep the target alive as long as the source lives; add Dispose to generated code if long-lived view models leak windows
public sealed class Binding
{
    public readonly record struct Step(string Name, Func<object, object?> Get);

    private readonly Step[] _steps;
    private readonly Action<object, object?>? _set;
    // owner of each step: the root, then the value of the step before; null past a null link
    private readonly object?[] _owners;
    private bool _writing;

    /// <param name="set">Writes the last step on its owner; null for one-way bindings</param>
    /// <param name="steps">Empty for <c>{Binding}</c>: the value is the root itself, and any change it announces counts</param>
    public Binding(object root, Step[] steps, Action<object, object?>? set = null)
    {
        _steps = steps;
        _set = set;
        _owners = new object?[Math.Max(steps.Length, 1)];
        _owners[0] = root;
        Watch(root, true);
        if (steps.Length == 0)
            Value = root;
        else
            Attach(1);
    }

    /// <summary>
    /// Value at the end of the path; null when it is null or a link before it is
    /// </summary>
    public object? Value { get; private set; }

    /// <summary>
    /// Raised when <see cref="Value"/> may have changed, except while <see cref="Set"/> writes it
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Text for a <c>StringFormat</c>: a composite format such as "{0:C2} total", or a format of the value itself such as "C2";
    /// empty or a value that isn't <see cref="IFormattable"/> gives its plain text. Uses the current culture.
    /// </summary>
    public static string Format(object? value, string format)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        if (format.Contains('{'))
            return string.Format(culture, format, value);

        return value is IFormattable formattable && format.Length > 0 ? formattable.ToString(format, culture) : Convert.ToString(value, culture) ?? "";
    }

    /// <summary>
    /// Writes the value back to the source; does nothing when a link is null or the binding is one-way
    /// </summary>
    public void Set(object? value)
    {
        if (_set is null || _steps.Length == 0 || _owners[^1] is not { } owner)
            return;

        _writing = true;
        try
        {
            _set(owner, value);
        }
        finally
        {
            _writing = false;
        }

        Value = _steps[^1].Get(owner);
    }

    // re-reads the owners from step `from` on, moving subscriptions to the new ones
    private void Attach(int from)
    {
        for (int i = from; i < _steps.Length; i++)
        {
            var owner = _owners[i - 1] is { } previous ? _steps[i - 1].Get(previous) : null;
            if (ReferenceEquals(owner, _owners[i]))
                continue;

            Watch(_owners[i], false);
            _owners[i] = owner;
            Watch(owner, true);
        }

        Value = _owners[^1] is { } last ? _steps[^1].Get(last) : null;
    }

    private void Watch(object? owner, bool on)
    {
        if (owner is not INotifyPropertyChanged notify)
            return;

        if (on)
            notify.PropertyChanged += OnPropertyChanged;
        else
            notify.PropertyChanged -= OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_steps.Length == 0)
        {
            Changed?.Invoke();
            return;
        }

        for (int i = 0; i < _steps.Length; i++)
        {
            // an empty name means every property changed
            if (ReferenceEquals(_owners[i], sender) && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == _steps[i].Name))
            {
                Attach(i + 1);
                if (!_writing)
                    Changed?.Invoke();
                return;
            }
        }
    }
}

/// <summary>
/// Keeps a control's item list (such as <see cref="ListBox.Items"/>) a copy of a bound collection, following
/// <see cref="INotifyCollectionChanged"/> when the collection raises it
/// </summary>
/// <param name="convert">Turns a source item into a list item when the types differ, e.g. int into decimal</param>
public sealed class ListSync<T>(List<T> target, Func<object?, T>? convert = null)
{
    private System.Collections.IEnumerable? _source;

    public System.Collections.IEnumerable? Source
    {
        get => _source;
        set
        {
            if (_source is INotifyCollectionChanged old)
                old.CollectionChanged -= OnCollectionChanged;

            _source = value;

            if (value is INotifyCollectionChanged notify)
                notify.CollectionChanged += OnCollectionChanged;

            Copy();
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Copy();

    private void Copy()
    {
        target.Clear();
        if (_source is null)
            return;

        foreach (var item in _source)
            target.Add(convert is null ? (T)item! : convert(item));
    }
}

/// <summary>
/// Names the collection property that child elements of this type fill in a layout, e.g. <c>MenuItem</c> children of a <c>MenuBar</c>
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class LayoutContentAttribute(string property) : Attribute
{
    public string Property => property;
}
