using System.Numerics;
using System.Runtime.CompilerServices;
using Helio.Balloon;
using Helio.Controls;
using Helio.Controls.Layout;
using Helio.Tests.Layouts;

namespace Helio.Tests;

public class FrameTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("helio-frames");

    public void Dispose() => _dir.Delete(recursive: true);

    private static string LayoutsFolder([CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, "Layouts");

    private static ControlRegistry Frames(string folder)
    {
        var registry = ControlRegistry.CreateDefault();
        registry.RegisterFrames(folder);
        return registry;
    }

    private string Write(string name, string xml)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllText(path, xml);
        return path;
    }

    [Fact]
    public void Generated_FrameKeepsItsContent_AndTakesTheUsersProperties()
    {
        var window = new FrameWindow();

        Assert.Equal(new Vector2(380, 70), window.Home.Size);
        Assert.Equal(new Vector2(300, 70), window.Work.Size);
        Assert.Equal(new Vector2(10, 100), window.Work.Position);
        Assert.Equal(2, window.Home.Children.Count);
        Assert.NotSame(window.Home.Street, window.Work.Street);
    }

    [Fact]
    public void Loader_BuildsFramesFromTheirFiles_AndWritesThemBack()
    {
        var registry = Frames(LayoutsFolder());
        Assert.Null(registry.Find("Helio.Tests.Layouts.FrameWindow"));

        var xml = File.ReadAllText(Path.Combine(LayoutsFolder(), "FrameWindow.helio.xml"));
        var document = LayoutLoader.Load(xml, registry);
        var generated = new FrameWindow();

        var home = document.Root.Children[0];
        Assert.True(home.Type.IsFrame);
        Assert.False(home.Type.CanHaveChildren);
        Assert.Equal("AddressFrame", home.Type.Name);
        Assert.Empty(home.Children);
        Assert.Equal(generated.Home.Size, home.Control.Size);
        Assert.Equal(generated.Home.BackgroundColor, ((Panel)home.Control).BackgroundColor);
        Assert.Equal(2, ((Panel)home.Control).Children.Count);
        Assert.Equal(generated.Work.Size, document.Root.Children[1].Control.Size);

        var written = LayoutWriter.Write(document);
        Assert.Contains("<t:AddressFrame x:Name=\"home\"", written);
        Assert.DoesNotContain("street", written);
        Assert.Equal(written, LayoutWriter.Write(LayoutLoader.Load(written, registry)));
    }

    [Fact]
    public void Frame_CanBeTheRootOfAnotherFrame_InAnyFileOrder()
    {
        Write("a.helio.xml", """<t:Inner xmlns="urn:helio:ui" xmlns:x="urn:helio:x" xmlns:t="clr-namespace:F" x:Class="F.Outer" BackgroundColor="Red" />""");
        Write("b.helio.xml", """<Panel xmlns="urn:helio:ui" xmlns:x="urn:helio:x" x:Class="F.Inner" Size="50,40"><Button Text="x" /></Panel>""");

        var registry = Frames(_dir.FullName);
        var outer = registry.Find("F.Outer")!;

        Assert.Same(registry.Find("F.Inner"), outer.BaseType);
        var control = (Panel)outer.Create!();
        Assert.Equal(new Vector2(50, 40), control.Size);
        Assert.Single(control.Children);
        Assert.NotNull(outer.FindProperty("BackgroundColor"));
    }

    [Fact]
    public void Frame_ThatContainsItself_FailsWithTheLineOfItsUse()
    {
        Write("loop.helio.xml", """
            <Panel xmlns="urn:helio:ui" xmlns:x="urn:helio:x" xmlns:t="clr-namespace:F" x:Class="F.Loop">
                <t:Loop />
            </Panel>
            """);

        var registry = Frames(_dir.FullName);
        var ex = Assert.Throws<LayoutException>(() => LayoutLoader.Load(
            """
            <Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x" xmlns:t="clr-namespace:F" x:Class="F.W">

                <t:Loop />
            </Window>
            """, registry));

        Assert.Equal("HELIO004", ex.Code);
        Assert.Equal(3, ex.Line);
        Assert.Contains("contains itself", ex.Message);
    }

    [Fact]
    public void RegisterFrames_ReplacesTheFramesOfTheLastFolder_AndSkipsWindowsAndBuildOutput()
    {
        var registry = Frames(LayoutsFolder());
        Assert.NotNull(registry.Find("Helio.Tests.Layouts.AddressFrame"));

        Directory.CreateDirectory(Path.Combine(_dir.FullName, "obj"));
        Write(Path.Combine("obj", "old.helio.xml"), """<Panel xmlns="urn:helio:ui" xmlns:x="urn:helio:x" x:Class="F.Old" />""");
        Write("broken.helio.xml", "<Panel");
        registry.RegisterFrames(_dir.FullName);

        Assert.Null(registry.Find("Helio.Tests.Layouts.AddressFrame"));
        Assert.Null(registry.Find("F.Old"));
        Assert.NotNull(registry.Find("Helio.Controls.Panel"));
    }

    [Fact]
    public void Designer_PlacesAFrameWithItsOwnSize_AsOneControl()
    {
        var registry = Frames(LayoutsFolder());
        var window = new Window { Size = new(800, 600), TextMeasurer = new FakeRenderContext() };
        var canvas = new DesignCanvas { Size = new(800, 600), Registry = registry };
        window.Add(canvas);
        canvas.Document = LayoutLoader.Load("""<Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x" x:Class="T.W" Size="500,300" />""", registry);
        window.Draw(new FakeRenderContext());

        canvas.Tool = registry.Find("Helio.Tests.Layouts.AddressFrame");
        var point = new Vector2(16 + 20, 16 + 20);
        window.HandleMouseDown(point, MouseButton.Left);
        window.HandleMouseUp(point, MouseButton.Left);

        var frame = Assert.Single(canvas.Document.Root.Children);
        Assert.Equal(new Vector2(300, 70), frame.Control.Size);
        Assert.Same(frame, canvas.Pick(point + new Vector2(20, 25)));
    }
}
