using System.Drawing;
using System.Numerics;
using Helio.Controls;

namespace Helio.Balloon;

/// <summary>
/// Modal file browser, for layouts by default, shown as a popup: Escape or Cancel closes it
/// </summary>
public class FileDialog : Panel
{
    public const string Extension = ".helio.xml";

    private static readonly Vector2 DialogSize = new(480, 360);

    private readonly bool _save;
    private readonly string[] _extensions;
    private readonly Action<string> _accepted;
    private readonly Label _folderLabel = new() { Position = new Vector2(12, 40) };
    private readonly EntryList _entries = new() { Position = new Vector2(12, 62), Size = new Vector2(456, 200) };
    private readonly TextBox _fileName = new() { Position = new Vector2(92, 272), Size = new Vector2(376, 26) };
    private readonly Label _error = new() { Position = new Vector2(12, 330), StyleClass = "error" };
    // full paths behind the list rows
    private readonly List<string> _paths = [];

    private FileDialog(bool save, string folder, Action<string> accepted, string? title, string[]? extensions)
    {
        _save = save;
        _extensions = extensions ?? [Extension];
        _accepted = accepted;

        Size = DialogSize;

        var ok = new Button { Text = save ? "Save" : "Open", Position = new Vector2(292, 306), Size = new Vector2(84, 28) };
        var cancel = new Button { Text = "Cancel", Position = new Vector2(384, 306), Size = new Vector2(84, 28) };
        ok.Click += (_, _) => Accept();
        cancel.Click += (_, _) => Close();

        _entries.SelectionChanged += (_, _) =>
        {
            if (_entries.SelectedIndex >= 0 && File.Exists(_paths[_entries.SelectedIndex]))
                _fileName.Text = Path.GetFileName(_paths[_entries.SelectedIndex]);
        };
        _entries.Activated += (_, _) =>
        {
            if (_entries.SelectedIndex >= 0)
                Choose(_paths[_entries.SelectedIndex]);
        };

        Add(new Label { Text = title ?? (save ? "Save layout as" : "Open layout"), FontSize = 18, Position = new Vector2(12, 10) });
        Add(_folderLabel);
        Add(_entries);
        Add(new Label { Text = "File name", Position = new Vector2(12, 278) });
        Add(_fileName);
        Add(ok);
        Add(cancel);
        Add(_error);

        Navigate(folder);
    }

    /// <summary>
    /// Shows the dialog centered in the window
    /// </summary>
    /// <param name="accepted">Called with the chosen full path; not called on cancel</param>
    /// <param name="extensions">Files listed, ".png" style; layouts when null</param>
    public static FileDialog Show(Window window, bool save, string folder, Action<string> accepted, string? title = null, string[]? extensions = null)
    {
        var dialog = new FileDialog(save, folder, accepted, title, extensions);
        window.ShowPopup(dialog, (window.Size - DialogSize) / 2, modal: true);
        window.Focus(dialog._fileName);
        return dialog;
    }

    public string Folder { get; private set; } = "";

    /// <summary>
    /// Rows as shown: "..", folders ending in a separator, then the files
    /// </summary>
    public IReadOnlyList<string> Entries => _entries.Items;

    public string FileName
    {
        get => _fileName.Text;
        set => _fileName.Text = value;
    }

    public string Error => _error.Text;

    public void Navigate(string folder)
    {
        string[] folders, files;
        try
        {
            folders = Directory.GetDirectories(folder);
            files = Directory.GetFiles(folder).Where(x => _extensions.Any(e => x.EndsWith(e, StringComparison.OrdinalIgnoreCase))).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error.Text = ex.Message;
            return;
        }

        Folder = Path.GetFullPath(folder);
        _folderLabel.Text = Folder;
        _error.Text = "";
        _paths.Clear();
        _entries.Items.Clear();
        _entries.SelectedIndex = -1;

        // at a root, the other drives take the place of ".."
        if (Directory.GetParent(Folder) is { } parent)
            AddEntry("..", parent.FullName);
        else
            foreach (var drive in Directory.GetLogicalDrives().Where(x => !string.Equals(Path.GetFullPath(x), Folder, StringComparison.OrdinalIgnoreCase)))
                AddEntry(drive, drive);

        foreach (var path in folders.Order(StringComparer.OrdinalIgnoreCase))
            AddEntry(Path.GetFileName(path) + Path.DirectorySeparatorChar, path);

        foreach (var path in files.Order(StringComparer.OrdinalIgnoreCase))
            AddEntry(Path.GetFileName(path), path);
    }

    private void AddEntry(string text, string path)
    {
        _entries.Items.Add(text);
        _paths.Add(path);
    }

    /// <summary>
    /// What OK does with the typed name: enter a folder, or accept a file
    /// </summary>
    public void Accept()
    {
        var name = _fileName.Text.Trim();
        if (name.Length == 0)
        {
            _error.Text = "Type or pick a file name";
            return;
        }

        var path = Path.Combine(Folder, name);
        if (_save && !Directory.Exists(path) && !path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            path += Extension;

        Choose(path);
    }

    private void Choose(string path)
    {
        if (Directory.Exists(path))
        {
            Navigate(path);
            _fileName.Text = "";
            return;
        }

        if (!_save && !File.Exists(path))
        {
            _error.Text = $"{Path.GetFileName(path)} not found";
            return;
        }

        if (_save && !Directory.Exists(Path.GetDirectoryName(path)))
        {
            _error.Text = $"Folder {Path.GetDirectoryName(path)} not found";
            return;
        }

        if (_save && File.Exists(path) && Root is Window window)
        {
            MessageBox.Show(window, $"{Path.GetFileName(path)} already exists.\nReplace it?", "Save layout", MessageBoxButtons.YesNo, result =>
            {
                if (result == MessageBoxResult.Yes)
                    Finish(path);
            });
            return;
        }

        Finish(path);
    }

    private void Finish(string path)
    {
        Close();
        _accepted(path);
    }

    private void Close() => (Root as Window)?.ClosePopup(this);

    protected override void OnDraw(Helio.Rendering.IRenderContext ctx)
    {
        base.OnDraw(ctx);
        ctx.DrawRect(AbsolutePosition, Size, Styled("BorderColor", Color.Gray));
    }

    /// <summary>
    /// List that opens an entry on Enter or on a click on the already selected row
    /// </summary>
    private sealed class EntryList : ListBox
    {
        public event EventHandler? Activated;

        protected override void OnRowClick(int row, float x)
        {
            if (row == SelectedIndex)
                Activated?.Invoke(this, EventArgs.Empty);
            else
                base.OnRowClick(row, x);
        }

        protected override void OnKeyDown(Key key)
        {
            if (key == Key.Enter)
                Activated?.Invoke(this, EventArgs.Empty);
            else
                base.OnKeyDown(key);
        }
    }
}
