using Microsoft.CodeAnalysis;

namespace Helio.Generators;

internal static class LayoutDiagnostics
{
    private const string Category = "Helio.Layout";

    public static readonly DiagnosticDescriptor InvalidXml = Error("HELIO001", "Invalid layout XML", "Invalid XML: {0}");
    public static readonly DiagnosticDescriptor MissingClass = Error("HELIO002", "Missing x:Class", "The root element needs x:Class=\"Namespace.ClassName\"");
    public static readonly DiagnosticDescriptor UnknownNamespace = Error("HELIO003", "Unknown XML namespace", "Unknown XML namespace '{0}', use the Helio namespace or clr-namespace:Your.Namespace");
    public static readonly DiagnosticDescriptor UnknownElement = Error("HELIO004", "Unknown element", "Type '{0}' not found");
    public static readonly DiagnosticDescriptor NotAControl = Error("HELIO005", "Element is not a control", "'{0}' does not derive from Helio.Controls.Control");
    public static readonly DiagnosticDescriptor NoChildren = Error("HELIO006", "Element can't have children", "'{0}' can't have children, only Panel and its subclasses can");
    public static readonly DiagnosticDescriptor UnknownMember = Error("HELIO007", "Unknown attribute", "'{0}' has no settable property or event named '{1}'");
    public static readonly DiagnosticDescriptor InvalidValue = Error("HELIO008", "Invalid attribute value", "'{0}' is not a valid {1} for '{2}'{3}");
    public static readonly DiagnosticDescriptor UnsupportedType = Error("HELIO009", "Unsupported property type", "Property '{0}' of type '{1}' can't be set from a layout");
    public static readonly DiagnosticDescriptor InvalidName = Error("HELIO010", "Invalid x:Name", "x:Name '{0}' is not a valid C# identifier or is already used");
    public static readonly DiagnosticDescriptor InvalidBinding = Error("HELIO011", "Invalid binding", "Invalid binding '{0}': {1}");
    public static readonly DiagnosticDescriptor BindingType = Error("HELIO012", "Binding type mismatch", "Binding '{0}' can't convert {1} to {2}{3}");
    public static readonly DiagnosticDescriptor InvalidItem = Error("HELIO013", "Invalid collection item", "'{0}' can't go in '{1}.{2}', which holds {3}");

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
