using System.Collections.Immutable;
using System.Drawing;
using System.Numerics;
using Helio.Controls;
using Helio.Generators;
using Helio.Tests.Layouts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Helio.Tests;

public class LayoutGeneratorTests
{
    [Fact]
    public void GeneratedWindow_BuildsTheDeclaredTree()
    {
        var window = new TestWindow();

        Assert.Equal("Layout \"test\"", window.Title);
        Assert.Equal(new Vector2(400, 300), window.Size);
        Assert.Equal(Color.FromArgb(255, 0x10, 0x20, 0x30).ToArgb(), window.BackgroundColor.ToArgb());

        Assert.Equal("Título", window.TitleLabel.Text);
        Assert.Equal(20, window.TitleLabel.FontSize);
        Assert.Equal(Anchor.Bottom | Anchor.Right, window.Ok.Anchor);
        Assert.Equal(Color.CornflowerBlue, window.Body.BackgroundColor);

        Assert.Equal(3, window.Body.Children.Count);
        var textBox = Assert.IsType<TextBox>(window.Body.Children[1]);
        Assert.Equal(Anchor.Top | Anchor.Left | Anchor.Right, textBox.Anchor);
        Assert.False(textBox.Enabled);

        Assert.Equal(3, window.Custom.Level);
        Assert.Equal(0.5f, window.Custom.Ratio);
    }

    [Fact]
    public void GeneratedWindow_WiresEvents_WithoutFiringThemDuringInit()
    {
        var window = new TestWindow();
        Assert.True(window.Agree.Checked);
        Assert.Equal(0, window.AgreeChanges);

        window.HandleMouseDown(new(300, 270), MouseButton.Left);
        window.HandleMouseUp(new(300, 270), MouseButton.Left);
        Assert.Equal(1, window.OkClicks);

        window.Agree.Checked = false;
        Assert.Equal(1, window.AgreeChanges);
    }

    [Fact]
    public void GeneratedWindow_AnchorsFromTheDeclaredSize()
    {
        var window = new TestWindow();
        window.Size = new(500, 400);

        Assert.Equal(new Vector2(390, 360), window.Ok.Position);
        Assert.Equal(new Vector2(480, 300), window.Body.Size);
    }

    [Theory]
    [InlineData("<Window", "HELIO001")]
    [InlineData("<Window xmlns='urn:helio:ui' />", "HELIO002")]
    [InlineData("<Window xmlns='urn:other' xmlns:x='urn:helio:x' x:Class='T.W' />", "HELIO003")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Nope /></Window>", "HELIO004")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Button><Label /></Button></Window>", "HELIO006")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Nope='1' />", "HELIO007")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='1' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Anchor='Top,Middle' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' BackgroundColor='#12' />", "HELIO008")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Label x:Name='a' /><Label x:Name='a' /></Window>", "HELIO010")]
    [InlineData("<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Label x:Name='1a' /></Window>", "HELIO010")]
    public void InvalidLayout_ReportsDiagnostic(string xml, string id)
    {
        var (diagnostics, _) = Generate(xml);
        Assert.Contains(diagnostics, d => d.Id == id);
    }

    private const string Model = "namespace T; public class M { public string Name { get; set; } = \"\"; public int Count { get; } public System.Collections.Generic.List<int> Numbers { get; } = new(); } public partial class W { public M Model { get; } = new(); string Twice(int n) => (2 * n).ToString(); }";

    [Theory]
    [InlineData("<TextBox Text='{Binding Model.Nope}' />", "HELIO011")]
    [InlineData("<TextBox Text='{Binding Model..Name}' />", "HELIO011")]
    [InlineData("<TextBox Text='{Binding Model.Name, Mode=Sideways}' />", "HELIO011")]
    [InlineData("<NumericUpDown Value='{Binding Model.Count, Mode=TwoWay}' />", "HELIO011")]
    [InlineData("<CheckBox Checked='{Binding Model.Name}' />", "HELIO012")]
    [InlineData("<ListBox Items='{Binding Model.Numbers}' />", "HELIO012")]
    [InlineData("<DataGrid><DataGridTextColumn Binding='{Binding Name}' /></DataGrid>", "HELIO011")]
    [InlineData("<MenuBar><Button /></MenuBar>", "HELIO013")]
    [InlineData("<CheckBox Checked='{Loc Yes}' />", "HELIO011")]
    [InlineData("<Label Text='{Loc }' />", "HELIO011")]
    [InlineData("<Chart Values='1; x' />", "HELIO008")]
    [InlineData("<FlowPanel><x:ItemTemplate><Button /></x:ItemTemplate></FlowPanel>", "HELIO011")]
    [InlineData("<FlowPanel ItemsSource='{Binding Model.Numbers}'><x:ItemTemplate><Button /><Button /></x:ItemTemplate></FlowPanel>", "HELIO011")]
    [InlineData("<FlowPanel ItemsSource='{Binding Model.Numbers}'><x:ItemTemplate><Button x:Name='b' /></x:ItemTemplate></FlowPanel>", "HELIO010")]
    [InlineData("<Panel><x:ItemTemplate><Button /></x:ItemTemplate></Panel>", "HELIO006")]
    [InlineData("<CheckBox Checked='{Binding Model.Count, StringFormat=N0}' />", "HELIO011")]
    [InlineData("<Label Text='{Binding Model.Name, Converter=Missing}' />", "HELIO011")]
    [InlineData("<TextBox Text='{Binding Model.Name, StringFormat=X, Mode=TwoWay}' />", "HELIO011")]
    [InlineData("<MenuBar><MenuItem Shortcut='Ctrl+Nope' /></MenuBar>", "HELIO008")]
    public void InvalidBinding_ReportsDiagnostic(string element, string id)
    {
        var (diagnostics, _) = Generate($"<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'>{element}</Window>", Model);
        Assert.Contains(diagnostics, d => d.Id == id);
    }

    [Fact]
    public void BindingLayout_CompilesWithoutErrors()
    {
        const string xml = """
            <Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'>
                <TextBox Text='{Binding Model.Name}' />
                <Label Text='{Binding Path=Model.Count, Mode=OneWay}' />
                <NumericUpDown Value='{Binding Model.Count}' />
                <ComboBox Items='a; b' />
                <Label Text="{Binding Model.Count, StringFormat='{0:N0}, total'}" />
                <FlowPanel ItemsSource='{Binding Model.Numbers}'>
                    <x:ItemTemplate><Label Text='{Binding Converter=Twice}' /></x:ItemTemplate>
                </FlowPanel>
            </Window>
            """;

        var (diagnostics, errors) = Generate(xml, Model);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
    }

    [Fact]
    public void ValidLayout_CompilesWithoutErrors()
    {
        const string xml = "<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='10.5,-2'><Button x:Name='b' Click='OnClick' /></Window>";
        const string code = "namespace T; partial class W { void OnClick(object? s, System.EventArgs e) {} }";

        var (diagnostics, errors) = Generate(xml, code);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
    }

    [Fact]
    public void MissingHandler_FailsCompilation()
    {
        const string xml = "<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W'><Button Click='Missing' /></Window>";

        var (_, errors) = Generate(xml, "namespace T; partial class W {}");

        Assert.NotEmpty(errors);
    }

    private static (ImmutableArray<Diagnostic> Generator, Diagnostic[] CompileErrors) Generate(string xml, string code = "")
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));

        var compilation = CSharpCompilation.Create(
            "LayoutTest",
            [CSharpSyntaxTree.ParseText(code)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new LayoutGenerator().AsSourceGenerator()],
            [new InMemoryText("Test.helio.xml", xml)]);

        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        var errors = output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        return (diagnostics, errors);
    }

    private sealed class InMemoryText(string path, string text) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}
