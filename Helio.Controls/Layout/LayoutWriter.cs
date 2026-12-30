using System.Text;
using System.Xml;
using System.Numerics;
using System.Xml.Linq;

namespace Helio.Controls.Layout;

/// <summary>
/// Turns a loaded or edited layout back into <c>*.helio.xml</c> text that <see cref="LayoutLoader"/> and the generator read
/// </summary>
public static class LayoutWriter
{
    private static readonly XNamespace Ui = "urn:helio:ui";
    private static readonly XNamespace X = "urn:helio:x";

    // shortcut: XML comments and attribute order of the original file are not kept; keep the source XElements if users miss them
    public static string Write(LayoutDocument document)
    {
        var namespaces = new Dictionary<string, XNamespace>(StringComparer.Ordinal);
        var root = Element(document.Root, namespaces);

        var header = new List<XAttribute> { new("xmlns", Ui.NamespaceName), new(XNamespace.Xmlns + "x", X.NamespaceName) };
        foreach (var ns in namespaces.Values)
            header.Add(new XAttribute(XNamespace.Xmlns + (header.Count == 2 ? "t" : $"t{header.Count - 1}"), ns.NamespaceName));
        header.Add(new XAttribute(X + "Class", document.ClassName));
        root.ReplaceAttributes(header, root.Attributes().ToList());

        var text = new StringBuilder();
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, IndentChars = "    " };
        using (var writer = XmlWriter.Create(text, settings))
            root.Save(writer);

        return text.AppendLine().ToString();
    }

    private static XElement Element(LayoutNode node, Dictionary<string, XNamespace> namespaces)
    {
        var clrNamespace = node.Type.Namespace;
        var ns = clrNamespace == "Helio.Controls" ? Ui : Namespace(namespaces, clrNamespace);
        var element = new XElement(ns + node.Type.Name);

        if (node.Name is not null)
            element.Add(new XAttribute(X + "Name", node.Name));

        // base type members first, as a hand-written layout usually lists them
        var chain = new List<ControlType>();
        for (var type = node.Type; type is not null; type = type.BaseType)
            chain.Insert(0, type);

        foreach (var type in chain)
        {
            foreach (var property in type.Properties)
            {
                if (!node.SetProperties.Contains(property.Name) || (property.Name == "Size" && node.Type.SizesItself(node.Control)))
                    continue;

                // a folded expander is only as tall as its header
                var value = property.Name == "Size" && node.Control is Expander expander
                    ? LayoutValues.Format(new Vector2(expander.Size.X, expander.FullHeight))
                    : property.Format(node.Control);
                element.Add(new XAttribute(property.Name, value));
            }
        }

        foreach (var (name, binding) in node.Bindings)
            element.Add(new XAttribute(name, binding));

        foreach (var (name, handler) in node.Events)
            element.Add(new XAttribute(name, handler));

        foreach (var item in node.Content)
            element.Add(new XElement(item));

        foreach (var child in node.Children)
            element.Add(Element(child, namespaces));

        return element;
    }

    private static XNamespace Namespace(Dictionary<string, XNamespace> namespaces, string clrNamespace)
    {
        if (!namespaces.TryGetValue(clrNamespace, out var ns))
            namespaces[clrNamespace] = ns = "clr-namespace:" + clrNamespace;

        return ns;
    }
}
