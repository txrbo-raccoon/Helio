using System.Drawing;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Tests.Layouts;

namespace Helio.Tests;

public class LayoutLoaderTests
{
    private static ControlRegistry Registry()
    {
        var registry = ControlRegistry.CreateDefault();
        registry.Register(() => new CustomControl())
            .Property("Level", c => c.Level, (c, v) => c.Level = v)
            .Property("Ratio", c => c.Ratio, (c, v) => c.Ratio = v);
        return registry;
    }

    private static string TestWindowXml([CallerFilePath] string path = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "Layouts", "TestWindow.helio.xml"));

    [Fact]
    public void Load_BuildsTheSameTreeAsTheGenerator()
    {
        var document = LayoutLoader.Load(TestWindowXml(), Registry());

        Assert.Equal("Helio.Tests.Layouts.TestWindow", document.ClassName);
        AssertSame(document.Root, new TestWindow());
    }

    private static void AssertSame(LayoutNode loaded, Control generated)
    {
        Assert.IsAssignableFrom(loaded.Control.GetType(), generated);

        for (var type = loaded.Type; type is not null; type = type.BaseType)
        {
            foreach (var property in type.Properties)
                Assert.Equal(property.GetValue(generated), property.GetValue(loaded.Control));
        }

        var children = generated is Panel panel ? panel.Children : [];
        Assert.Equal(children.Count, loaded.Children.Count);

        for (int i = 0; i < children.Count; i++)
        {
            Assert.Same(loaded.Children[i].Control, ((Panel)loaded.Control).Children[i]);
            AssertSame(loaded.Children[i], children[i]);
        }
    }

    [Fact]
    public void Load_RecordsNamesAndHandlers_WithoutSubscribing()
    {
        var root = LayoutLoader.Load(TestWindowXml(), Registry()).Root;

        var ok = root.Children[1];
        Assert.Equal("ok", ok.Name);
        Assert.Equal("OnOk", ok.Events["Click"]);
        Assert.Null(root.Name);

        var agree = root.Children[2].Children[0];
        Assert.Equal("OnAgreeChanged", agree.Events["CheckedChanged"]);
        Assert.True(((CheckBox)agree.Control).Checked);
    }

    [Fact]
    public void Load_AnchorsFromTheDeclaredSize()
    {
        var root = LayoutLoader.Load(TestWindowXml(), Registry()).Root;
        root.Control.Size = new(500, 400);

        Assert.Equal(new Vector2(390, 360), root.Children[1].Control.Position);
    }

    // same cases as LayoutGeneratorTests.InvalidLayout_ReportsDiagnostic
    [Theory]
    [InlineData("<Window", "HELIO001")]
    [InlineData("<Window xmlns='urn:helio:ui' />", "HELIO002")]
    [InlineData("<Window xmlns='urn:other' xmlns:x='urn:helio:x' x:Class='T.W' />", "HELIO003")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Nope /></Window>", "HELIO004")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Control /></Window>", "HELIO004")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Button><Label /></Button></Window>", "HELIO006")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Nope='1' />", "HELIO007")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='1' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Anchor='Top,Middle' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Anchor='4' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' BackgroundColor='#12' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' BackgroundColor='Control' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Button Click='a b' /></Window>", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Label x:Name='a' /><Label x:Name='a' /></Window>", "HELIO010")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Label x:Name='1a' /></Window>", "HELIO010")]
    public void InvalidLayout_Throws(string xml, string code)
    {
        var ex = Assert.Throws<LayoutException>(() => LayoutLoader.Load(xml, Registry()));
        Assert.Equal(code, ex.Code);
        Assert.True(ex.Line > 0);
    }

    [Fact]
    public void Values_ParseLikeTheGenerator()
    {
        var label = (Label)LayoutLoader.Load(
            "<Label xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.L' Text=' a ' TextColor='#80FF0000' Anchor='right | bottom' Position=' 1.5 , 2 ' />",
            Registry()).Root.Control;

        Assert.Equal(" a ", label.Text);
        Assert.Equal(Color.FromArgb(0x80, 255, 0, 0), label.TextColor);
        Assert.Equal(Anchor.Right | Anchor.Bottom, label.Anchor);
        Assert.Equal(new Vector2(1.5f, 2), label.Position);
    }

    // the sample doubles as a designer test file, so it must only use controls the designer knows and its own frames
    [Fact]
    public void SampleLayout_LoadsWithTheDefaultRegistryAndItsFrames()
    {
        var folder = Path.Combine(Path.GetDirectoryName(TestWindowPath())!, "..", "..", "SampleHelioApp");
        var registry = ControlRegistry.CreateDefault();
        registry.RegisterFrames(folder);
        var root = LayoutLoader.Load(File.ReadAllText(Path.Combine(folder, "MainWindow.helio.xml")), registry).Root;

        var tabs = Assert.IsType<TabControl>(root.Children.Single(x => x.Name == "tabs").Control);
        Assert.Equal(["Entradas", "Datos", "Imagen", "Docking", "Tabla", "Layouts", "Frames", "Más"], tabs.Pages.Select(p => p.Text));

        var frames = root.Children.Single(x => x.Name == "tabs").Children[^2].Children;
        Assert.All(frames.Take(2), x => Assert.True(x.Type.IsFrame));
        Assert.Equal("Facturación", ((GroupBox)frames[1].Control).Text);
    }

    [Fact]
    public void Bindings_AndCollectionItems_AreKeptAsTextAndWrittenBack()
    {
        var xml = File.ReadAllText(Path.Combine(Path.GetDirectoryName(TestWindowPath())!, "BindingWindow.helio.xml"));
        var document = LayoutLoader.Load(xml, ControlRegistry.CreateDefault());

        var name = document.Root.Children.Single(x => x.Name == "name");
        Assert.Equal("{Binding Model.Customer.Name}", name.Bindings["Text"]);
        Assert.Equal("", ((TextBox)name.Control).Text);
        Assert.DoesNotContain("Text", name.SetProperties);

        var color = document.Root.Children.Single(x => x.Name == "color");
        Assert.Equal(["Rojo", "Verde", "Azul"], ((ComboBox)color.Control).Items);

        var grid = document.Root.Children.Single(x => x.Name == "grid");
        Assert.Equal(4, grid.Content.Count);
        Assert.Empty(((DataGrid)grid.Control).Columns);

        var again = LayoutLoader.Load(LayoutWriter.Write(document), ControlRegistry.CreateDefault());
        var written = LayoutWriter.Write(again);
        Assert.Equal(LayoutWriter.Write(document), written);
        Assert.Contains("Binding=\"{Binding Customer.Name, Mode=OneWay}\"", written);
        Assert.Contains("Items=\"Rojo; Verde; Azul\"", written);
        Assert.Contains("Shortcut=\"Ctrl+S\"", written);
    }

    private static string TestWindowPath([CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, "Layouts", "TestWindow.helio.xml");

    [Fact]
    public void Write_RoundTripsToTheSameTree()
    {
        var text = LayoutWriter.Write(LayoutLoader.Load(TestWindowXml(), Registry()));
        var document = LayoutLoader.Load(text, Registry());

        Assert.Equal("Helio.Tests.Layouts.TestWindow", document.ClassName);
        AssertSame(document.Root, new TestWindow());
        Assert.Equal("OnOk", document.Root.Children[1].Events["Click"]);
        Assert.Contains("xmlns:t=\"clr-namespace:Helio.Tests.Layouts\"", text);
        // only what the file set: labels size themselves, untouched defaults stay out
        Assert.DoesNotContain("Size=\"0,0\"", text);
        Assert.DoesNotContain("IsVisible", text);
    }

    [Theory]
    [InlineData("#102030")]
    [InlineData("#80102030")]
    [InlineData("CornflowerBlue")]
    [InlineData("1.5,-2")]
    [InlineData("Top, Right")]
    public void Format_IsReadBackAsTheSameValue(string text)
    {
        var property = text.Contains(',') && char.IsDigit(text[0]) ? "Position" : text.Contains(',') ? "Anchor" : "BackgroundColor";
        var type = Registry().Find("Helio.Controls.Panel")!.FindProperty(property)!;

        Assert.True(type.TryParse(text, out var value));
        Assert.True(type.TryParse(LayoutValues.Format(value), out var again));
        Assert.Equal(value, again);
    }

    // catches a control property added without its registry entry
    [Fact]
    public void DefaultRegistry_CoversEveryPublicControlMember()
    {
        var registry = ControlRegistry.CreateDefault();
        Type[] supported = [typeof(string), typeof(bool), typeof(int), typeof(float), typeof(decimal), typeof(Vector2), typeof(Color)];
        const BindingFlags declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        // layouts can only create types with a public parameterless constructor, like the generated `new T()`
        var controls = typeof(Control).Assembly.GetExportedTypes()
            .Where(t => typeof(Control).IsAssignableFrom(t) && (t.IsAbstract || t.GetConstructor(Type.EmptyTypes) is not null));
        foreach (var clr in controls)
        {
            var type = registry.Find(clr.FullName!);
            Assert.True(type is not null, $"{clr.Name} is not registered");
            Assert.Equal(clr.IsAbstract, type.Create is null);

            foreach (var property in clr.GetProperties(declared))
            {
                if (property.SetMethod is { IsPublic: true } && (supported.Contains(property.PropertyType) || property.PropertyType.IsEnum))
                    Assert.True(type.Properties.Any(p => p.Name == property.Name), $"{clr.Name}.{property.Name} is not registered");
            }

            foreach (var @event in clr.GetEvents(declared))
                Assert.True(type.Events.Contains(@event.Name), $"{clr.Name}.{@event.Name} is not registered");
        }
    }
}
