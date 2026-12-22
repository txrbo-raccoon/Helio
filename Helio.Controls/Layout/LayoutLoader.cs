using System.Xml;
using System.Xml.Linq;

namespace Helio.Controls.Layout;

/// <summary>
/// One element of a loaded layout: the live control plus what the generated code would need but the control can't hold
/// </summary>
public sealed class LayoutNode(Control control, ControlType type)
{
    public Control Control => control;
    public ControlType Type => type;

    /// <summary>
    /// x:Name, or null
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Event name to handler method name. Handlers are not subscribed: the class that has them is not loaded.
    /// </summary>
    public Dictionary<string, string> Events { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Properties the layout sets; the others keep the control's defaults and are not saved
    /// </summary>
    public HashSet<string> SetProperties { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Property name to its <c>{Binding ...}</c> text. Kept as written and never evaluated: the source is the app's class.
    /// </summary>
    public Dictionary<string, string> Bindings { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Child elements of a type that isn't a container, such as menu items, tree nodes or grid columns: kept as written and saved back
    /// </summary>
    // shortcut: not built into objects, so the designer doesn't show them; register item types if the designer should edit them
    public List<XElement> Content { get; } = [];

    public List<LayoutNode> Children { get; } = [];
}

public sealed record LayoutDocument(string ClassName, LayoutNode Root);

/// <summary>
/// Thrown by <see cref="LayoutLoader"/>. <see cref="Code"/> is the matching source generator diagnostic.
/// </summary>
public sealed class LayoutException(string code, string message, int line, int column)
    : Exception($"{code} ({line},{column}): {message}")
{
    public string Code => code;
    public int Line => line;
    public int Column => column;
}

/// <summary>
/// Builds a control tree from <c>*.helio.xml</c> at runtime, for the designer. Apps use the source generator instead.
/// </summary>
public static class LayoutLoader
{
    private const string UiNamespace = "urn:helio:ui";
    private const string XNamespace = "urn:helio:x";
    private const string ClrPrefix = "clr-namespace:";
    private const string ControlsNamespace = "Helio.Controls";

    /// <exception cref="LayoutException">On the first error, with the same rules as the source generator</exception>
    public static LayoutDocument Load(string xml, ControlRegistry registry)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            throw new LayoutException("HELIO001", $"Invalid XML: {ex.Message}", ex.LineNumber, ex.LinePosition);
        }

        var root = document.Root!;
        var className = root.Attribute(XName.Get("Class", XNamespace))?.Value.Trim();
        if (string.IsNullOrEmpty(className))
            throw Error("HELIO002", root, "The root element needs x:Class=\"Namespace.ClassName\"");

        var node = Create(root, registry);
        Fill(node, root, registry, []);
        return new LayoutDocument(className, node);
    }

    private static LayoutNode Create(XElement element, ControlRegistry registry)
    {
        var xmlNamespace = element.Name.NamespaceName;
        string? clrNamespace =
            xmlNamespace.Length == 0 || xmlNamespace == UiNamespace ? ControlsNamespace :
            xmlNamespace.StartsWith(ClrPrefix, StringComparison.Ordinal) ? xmlNamespace[ClrPrefix.Length..] :
            null;

        if (clrNamespace is null)
            throw Error("HELIO003", element, $"Unknown XML namespace '{xmlNamespace}', use the Helio namespace or clr-namespace:Your.Namespace");

        var fullName = $"{clrNamespace}.{element.Name.LocalName}";
        var type = registry.Find(fullName) ?? throw Error("HELIO004", element, $"Type '{fullName}' not found");
        if (type.Create is null)
            throw Error("HELIO004", element, $"Type '{fullName}' is abstract");

        try
        {
            return new LayoutNode(type.Create(), type);
        }
        // an error inside a frame's file points at where the frame is used
        catch (LayoutException ex) when (type.IsFrame)
        {
            throw Error(ex.Code, element, $"Frame '{fullName}': {ex.Message}");
        }
    }

    /// <summary>
    /// The x:Class and the namespace-qualified root type of a layout file, or null when it isn't a readable layout
    /// </summary>
    internal static (string Class, string RootType)? ReadHeader(string path)
    {
        try
        {
            var root = XDocument.Load(path).Root!;
            var className = root.Attribute(XName.Get("Class", XNamespace))?.Value.Trim();
            var ns = root.Name.NamespaceName;
            string? clrNamespace = ns.Length == 0 || ns == UiNamespace ? ControlsNamespace :
                ns.StartsWith(ClrPrefix, StringComparison.Ordinal) ? ns[ClrPrefix.Length..] : null;
            return string.IsNullOrEmpty(className) || clrNamespace is null ? null : (className, $"{clrNamespace}.{root.Name.LocalName}");
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // same order as the generated code: properties, then children, then Add into the parent
    private static void Fill(LayoutNode node, XElement element, ControlRegistry registry, HashSet<string> names)
    {
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
                continue;

            if (attribute.Name.NamespaceName == XNamespace && attribute.Name.LocalName is "Class" or "Name")
                continue;

            var name = attribute.Name.LocalName;
            var property = attribute.Name.Namespace == System.Xml.Linq.XNamespace.None ? node.Type.FindProperty(name) : null;

            // kept even for members the registry can't set (e.g. DateTime?): the generator checks bindings
            if (attribute.Name.Namespace == System.Xml.Linq.XNamespace.None && LayoutValues.IsBinding(attribute.Value))
            {
                node.Bindings[name] = attribute.Value.Trim();

                // a {Loc} text shows its translation (or its key) in the designer
                if (Localization.KeyOf(attribute.Value) is { } key && property?.ValueType == typeof(string))
                    property.SetValue(node.Control, Localization.Get(key));
            }
            else if (property is not null)
            {
                if (!property.TryParse(attribute.Value, out var value))
                    throw Error("HELIO008", attribute, $"'{attribute.Value}' is not a valid {property.ValueType.Name} for '{name}'");

                property.SetValue(node.Control, value);
                node.SetProperties.Add(name);
            }
            else if (attribute.Name.Namespace == System.Xml.Linq.XNamespace.None && node.Type.HasEvent(name))
            {
                var handler = attribute.Value.Trim();
                if (!IsIdentifier(handler))
                    throw Error("HELIO008", attribute, $"'{handler}' is not a valid method name for '{name}'");

                node.Events[name] = handler;
            }
            else
            {
                throw Error("HELIO007", attribute, $"'{node.Type.Name}' has no settable property or event named '{attribute.Name}'");
            }
        }

        foreach (var childElement in element.Elements())
        {
            // a template stays as written; one instance previews it in the designer, with its bindings shown as text
            if (childElement.Name.NamespaceName == XNamespace && childElement.Name.LocalName == "ItemTemplate")
            {
                node.Content.Add(new XElement(childElement));
                if (node.Control is Panel host && childElement.Elements().FirstOrDefault() is { } templateRoot)
                {
                    var preview = Create(templateRoot, registry);
                    Fill(preview, templateRoot, registry, []);
                    ShowBindingText(preview);
                    host.Add(preview.Control);
                }

                continue;
            }

            // items of a [LayoutContent] collection; the generator checks them
            if (node.Type.ClrType.IsDefined(typeof(LayoutContentAttribute), inherit: true))
            {
                node.Content.Add(new XElement(childElement));
                continue;
            }

            if (!node.Type.CanHaveChildren || node.Control is not Panel panel)
                throw Error("HELIO006", childElement, $"'{node.Type.Name}' can't have children, only Panel and its subclasses can");

            var child = Create(childElement, registry);

            child.Name = childElement.Attribute(XName.Get("Name", XNamespace))?.Value.Trim();
            if (child.Name is not null && (!IsIdentifier(child.Name) || !names.Add(child.Name)))
                throw Error("HELIO010", childElement, $"x:Name '{child.Name}' is not a valid C# identifier or is already used");

            // like the generated code: #name in stylesheets works unless the layout sets Id itself
            child.Control.Id = child.Name;
            Fill(child, childElement, registry, names);
            panel.Add(child.Control);
            node.Children.Add(child);
        }
    }

    private static void ShowBindingText(LayoutNode node)
    {
        foreach (var (name, text) in node.Bindings)
        {
            if (node.Type.FindProperty(name) is { ValueType: var type } property && type == typeof(string))
                property.SetValue(node.Control, text);
        }

        foreach (var child in node.Children)
            ShowBindingText(child);
    }

    /// <summary>
    /// Whether the text works as an x:Name or a handler name
    /// </summary>
    // shortcut: does not reject C# keywords like "class", which the generator does; check them if users hit it
    public static bool IsIdentifier(string text) =>
        text.Length > 0 && (char.IsLetter(text[0]) || text[0] == '_') && text.All(c => char.IsLetterOrDigit(c) || c == '_');

    private static LayoutException Error(string code, XObject node, string message)
    {
        var info = (IXmlLineInfo)node;
        return new LayoutException(code, message, info.LineNumber, info.LinePosition);
    }
}
