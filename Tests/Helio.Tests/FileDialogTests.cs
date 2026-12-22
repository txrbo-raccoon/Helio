using System.Numerics;
using Helio.Balloon;
using Helio.Controls;

namespace Helio.Tests;

[Collection("Assets")]
public sealed class FileDialogTests : IDisposable
{
    private const string Layout = "<Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='300,200'><Button x:Name='ok' /></Window>";

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("helio-tests-");
    private readonly Window _window = new() { Size = new(800, 600), TextMeasurer = new FakeRenderContext() };

    public FileDialogTests()
    {
        _dir.CreateSubdirectory("sub");
        File.WriteAllText(Path.Combine(_dir.FullName, "a.helio.xml"), Layout);
        File.WriteAllText(Path.Combine(_dir.FullName, "b.txt"), "");
    }

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public void ListsParentFoldersAndLayoutsOnly_AndEntersFolders()
    {
        var dialog = FileDialog.Show(_window, save: false, _dir.FullName, _ => {});

        Assert.Equal(["..", "sub" + Path.DirectorySeparatorChar, "a.helio.xml"], dialog.Entries);

        dialog.FileName = "sub";
        dialog.Accept();

        Assert.Equal(Path.Combine(_dir.FullName, "sub"), dialog.Folder);
        Assert.Equal("", dialog.FileName);
        Assert.True(_window.HasPopups);
    }

    [Fact]
    public void Open_NeedsAnExistingFile_ThenClosesWithItsPath()
    {
        string? chosen = null;
        var dialog = FileDialog.Show(_window, save: false, _dir.FullName, path => chosen = path);

        dialog.FileName = "missing.helio.xml";
        dialog.Accept();
        Assert.Null(chosen);
        Assert.NotEqual("", dialog.Error);

        dialog.FileName = "a.helio.xml";
        dialog.Accept();
        Assert.Equal(Path.Combine(_dir.FullName, "a.helio.xml"), chosen);
        Assert.False(_window.HasPopups);
    }

    [Fact]
    public void Save_AddsTheExtension_AndAsksBeforeReplacing()
    {
        string? chosen = null;
        var dialog = FileDialog.Show(_window, save: true, _dir.FullName, path => chosen = path);

        dialog.FileName = "a";
        dialog.Accept();
        Assert.Null(chosen);

        MessageBoxTests.Top(_window).Close(MessageBoxResult.No);
        Assert.Null(chosen);
        Assert.True(_window.HasPopups);

        dialog.Accept();
        MessageBoxTests.Top(_window).Close(MessageBoxResult.Yes);
        Assert.Equal(Path.Combine(_dir.FullName, "a.helio.xml"), chosen);

        chosen = null;
        var second = FileDialog.Show(_window, save: true, _dir.FullName, path => chosen = path);
        second.FileName = "new";
        second.Accept();
        Assert.Equal(Path.Combine(_dir.FullName, "new.helio.xml"), chosen);
    }

    [Fact]
    public void Designer_GuardsUnsavedChanges_AndSavesToTheOpenedFile()
    {
        var designer = new DesignerWindow(null) { TextMeasurer = new FakeRenderContext() };
        Assert.Null(designer.FilePath);
        Assert.Equal("Balloon - untitled", designer.Title);

        var path = Path.Combine(_dir.FullName, "a.helio.xml");
        Assert.True(designer.Open(path));
        Assert.False(designer.IsDirty);

        var ok = designer.Canvas.Document!.Root.Children[0];
        designer.Canvas.SetProperty(ok, ok.Type.FindProperty("Position")!, new Vector2(5, 6));
        Assert.True(designer.IsDirty);
        Assert.EndsWith(" *", designer.Title);

        designer.New();
        MessageBoxTests.Top(designer).Close(MessageBoxResult.No);
        Assert.Equal(path, designer.FilePath);

        designer.Save();
        Assert.False(designer.IsDirty);
        Assert.Contains("Position=\"5,6\"", File.ReadAllText(path));

        designer.New();
        Assert.Null(designer.FilePath);
        Assert.Empty(designer.Canvas.Document!.Root.Children);
    }

    [Fact]
    public void Designer_DiscardsAfterASecondChoice_AndKeepsTheDocumentWhenOpenFails()
    {
        var designer = new DesignerWindow(null) { TextMeasurer = new FakeRenderContext() };
        var root = designer.Canvas.Document!.Root;
        designer.Canvas.SetProperty(root, root.Type.FindProperty("Size")!, new Vector2(10, 10));

        designer.New();
        Assert.True(designer.IsDirty);
        MessageBoxTests.Top(designer).Close(MessageBoxResult.Yes);
        Assert.False(designer.IsDirty);

        var broken = Path.Combine(_dir.FullName, "broken.helio.xml");
        File.WriteAllText(broken, "<Window");
        var document = designer.Canvas.Document;

        Assert.False(designer.Open(broken));
        Assert.Same(document, designer.Canvas.Document);
        Assert.Null(designer.FilePath);
    }

    [Fact]
    public void Designer_SaveWithoutAFile_OpensSaveAs()
    {
        var designer = new DesignerWindow(null) { TextMeasurer = new FakeRenderContext() };
        designer.Save();
        Assert.True(designer.HasPopups);
    }
}
