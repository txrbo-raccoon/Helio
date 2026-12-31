using System.Diagnostics.CodeAnalysis;
using Helio.Controls;
using Helio.Core;
using Helio.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Helio.Tests;

/// <summary>
/// HelioApp on Helio.Sdk's targets: the host the generator registers from HelioTarget
/// </summary>
[Collection("HelioApp.Host")]
public class AppHostTests
{
    private sealed class FakeHost(bool perSession) : IAppHost
    {
        public bool WindowPerSession => perSession;
        public List<Window> Shown { get; } = [];
        public void Run(Func<Window> createWindow) => Shown.Add(createWindow());
    }

    [Fact]
    public void Run_GoesToTheHost_AndAWindowInstanceIsRefusedWhereEachUserNeedsOwnWindows()
    {
        try
        {
            var wasm = new FakeHost(perSession: false);
            HelioApp.Host = wasm;
            var window = new Window();
            new HelioApp().Run(window);
            Assert.Same(window, Assert.Single(wasm.Shown));

            var web = new FakeHost(perSession: true);
            HelioApp.Host = web;
            Assert.Throws<InvalidOperationException>(() => new HelioApp().Run(new Window()));
            new HelioApp().Run(() => new Window());
            Assert.Single(web.Shown);
        }
        finally
        {
            HelioApp.Host = null;
        }
    }

    [Theory]
    [InlineData("web", "global::Helio.Web.WebAppHost")]
    [InlineData("wasm", "global::Helio.Wasm.WasmAppHost")]
    [InlineData("android", "global::Helio.Core.AndroidAppHost")]
    [InlineData("desktop", null)]
    [InlineData(null, null)]
    public void Generator_RegistersTheTargetsHost(string? target, string? host)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("App", [], references, new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new LayoutGenerator().AsSourceGenerator()], optionsProvider: new Options(target));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        var generated = driver.GetRunResult().GeneratedTrees.SingleOrDefault(x => x.FilePath.EndsWith("HelioAppHost.g.cs"));
        if (host is null)
        {
            Assert.Null(generated);
            return;
        }

        Assert.Contains($"HelioApp.Host = new {host}()", generated!.ToString());
        // Helio.Wasm isn't referenced by the tests, so only the web registration can compile here
        if (target == "web")
            Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error && d.Location.SourceTree == output.SyntaxTrees.Last());
    }

    private sealed class Options(string? target) : AnalyzerConfigOptionsProvider
    {
        private sealed class Global(string? target) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
            {
                value = key == "build_property.HelioTarget" ? target : null;
                return value is not null;
            }
        }

        public override AnalyzerConfigOptions GlobalOptions { get; } = new Global(target);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Global(null);
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Global(null);
    }
}
