using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Helio.Tests;

/// <summary>
/// Helio.Sdk through real dotnet builds of a throwaway app (imported by path, with this repository's projects)
/// </summary>
public class SdkTests
{
    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string CreateApp()
    {
        var dir = Directory.CreateTempSubdirectory("helio-sdk-").FullName;
        File.WriteAllText(Path.Combine(dir, "App.csproj"), $"""
            <Project>
                <PropertyGroup><HelioRepoRoot>{RepoRoot}{Path.DirectorySeparatorChar}</HelioRepoRoot></PropertyGroup>
                <Import Project="{RepoRoot}/Helio.Sdk/Sdk/Sdk.props" />
                <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <NoWarn>NU1701</NoWarn>
                </PropertyGroup>
                <ItemGroup>
                    <None Include="App.css;logo.png" CopyToOutputDirectory="PreserveNewest" />
                </ItemGroup>
                <Import Project="{RepoRoot}/Helio.Sdk/Sdk/Sdk.targets" />
            </Project>
            """);
        File.WriteAllText(Path.Combine(dir, "Program.cs"), "new Helio.Core.HelioApp().Run(() => new Helio.Controls.Window());");
        File.WriteAllText(Path.Combine(dir, "App.css"), "Button { color: red; }");
        File.Copy(Path.Combine(RepoRoot, "Tests", "SampleHelioApp", "logo.png"), Path.Combine(dir, "logo.png"));
        // feed credentials live here; a static site must never serve it
        File.WriteAllText(Path.Combine(dir, "nuget.config"), "<configuration />");
        return dir;
    }

    private static void Dotnet(string dir, string arguments)
    {
        // reused MSBuild nodes and compiler servers would inherit the redirected output and keep it open after dotnet exits
        var start = new ProcessStartInfo("dotnet", $"{arguments} -nodeReuse:false -p:UseSharedCompilation=false -p:UseRazorBuildServer=false")
        {
            WorkingDirectory = dir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(8)), "dotnet took too long");
        Assert.True(process.ExitCode == 0, $"dotnet {arguments} failed:\n{output.Result}\n{error.Result}");
    }

    private static string[] Resources(string assembly)
    {
        using var pe = new PEReader(File.OpenRead(assembly));
        var reader = pe.GetMetadataReader();
        return [.. reader.ManifestResources.Select(x => reader.GetString(reader.GetManifestResource(x).Name))];
    }

    [Fact]
    public void Desktop_BuildsAnExecutableWithoutAHost_AndWasm_PublishesAStaticSite()
    {
        var dir = CreateApp();
        try
        {
            Dotnet(dir, "build");
            var desktop = Path.Combine(dir, "bin", "desktop", "Debug", "net10.0");
            Assert.True(File.Exists(Path.Combine(desktop, "App.dll")));
            Assert.True(File.Exists(Path.Combine(desktop, "App.css")));

            Dotnet(dir, "publish -c Release -p:HelioTarget=wasm -o out");
            var site = Path.Combine(dir, "out", "wwwroot");
            Assert.True(File.Exists(Path.Combine(site, "index.html")));
            Assert.True(File.Exists(Path.Combine(site, "App.css")));
            Assert.True(File.Exists(Path.Combine(site, "logo.png")));
            Assert.True(File.Exists(Path.Combine(site, "_content", "Helio.Wasm", "helio-wasm.js")));
            Assert.Empty(Directory.GetFiles(site, "nuget.config", SearchOption.AllDirectories));

            // what File reads is embedded for the in-memory file system; images the browser loads by URL are not
            var resources = Resources(Path.Combine(dir, "bin", "wasm", "Release", "net10.0", "App.dll"));
            Assert.Contains("helio-files/App.css", resources);
            Assert.DoesNotContain("helio-files/logo.png", resources);
            // desktop and wasm keep separate obj folders, so neither saw the other's restore
            Assert.True(Directory.Exists(Path.Combine(dir, "obj", "desktop")));
            Assert.True(Directory.Exists(Path.Combine(dir, "obj", "wasm")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
