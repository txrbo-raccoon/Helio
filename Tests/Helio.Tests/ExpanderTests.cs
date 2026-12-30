using System.Numerics;
using Helio.Controls;
using Helio.Controls.Layout;

namespace Helio.Tests;

public class ExpanderTests
{
    private readonly FakeRenderContext _ctx = new();
    private readonly Window _window;

    public ExpanderTests() => _window = new Window { Size = new(400, 300), TextMeasurer = _ctx };

    private void Click(Vector2 point)
    {
        _window.HandleMouseMove(point);
        _window.HandleMouseDown(point, MouseButton.Left);
        _window.HandleMouseUp(point, MouseButton.Left);
        _window.PerformLayout();
    }

    [Fact]
    public void Header_FoldsIt_AndDockedSiblingsCloseUp()
    {
        var expander = new Expander { Dock = DockStyle.Top, Size = new(0, 100) };
        var bottom = new Button { Size = new(50, 20), Position = new(0, 40), Anchor = Anchor.Bottom | Anchor.Left };
        var next = new Panel { Dock = DockStyle.Top, Size = new(0, 40) };
        expander.Add(bottom);
        _window.Add(expander);
        _window.Add(next);
        _window.PerformLayout();
        Assert.Equal(100, next.Position.Y);

        // the body doesn't fold it
        Click(new(200, 60));
        Assert.True(expander.Expanded);

        Click(new(200, 10));
        Assert.False(expander.Expanded);
        Assert.Equal(28, next.Position.Y);
        // where the button was is now the next panel
        Assert.Same(next, _window.HitTest(new(10, 60)));

        Click(new(200, 10));
        Assert.Equal(100, next.Position.Y);
        Assert.Equal(new Vector2(0, 40), bottom.Position);
    }

    [Fact]
    public void Content_StartsUnderTheHeader_AlsoInTouchMode()
    {
        var expander = new Expander { Size = new(200, 100) };
        var child = new Button { Size = new(50, 20) };
        expander.Add(child);
        _window.Add(expander);
        _window.PerformLayout();
        Assert.Equal(28, child.AbsolutePosition.Y);

        _window.TouchMode = true;
        _window.PerformLayout();
        Assert.Equal(40, child.AbsolutePosition.Y);
    }

    [Fact]
    public void Folded_KeepsKeyboardOutOfItsContent()
    {
        var expander = new Expander { Size = new(200, 100) };
        var inside = new TextBox { Position = new(0, 10), Size = new(100, 24) };
        var after = new TextBox { Position = new(0, 200), Size = new(100, 24) };
        expander.Add(inside);
        _window.Add(expander);
        _window.Add(after);
        _window.Focus(inside);

        expander.Expanded = false;
        Assert.Same(expander, _window.Focused);
        _window.MoveFocus(forward: true);
        Assert.Same(after, _window.Focused);

        _window.Focus(expander);
        _window.HandleKeyDown(Key.Enter);
        Assert.True(expander.Expanded);
    }

    [Fact]
    public void ResizedWhileFolded_UnfoldsToTheNewHeight()
    {
        var expander = new Expander { Size = new(200, 100), Anchor = Anchor.All, Expanded = false };
        _window.Add(expander);
        _window.PerformLayout();

        _window.Size += new Vector2(0, 50);
        _window.PerformLayout();
        Assert.Equal(28, expander.Size.Y);

        expander.Expanded = true;
        _window.PerformLayout();
        Assert.Equal(150, expander.Size.Y);
    }

    [Fact]
    public void SavedFolded_KeepsItsFullHeight()
    {
        var registry = ControlRegistry.CreateDefault();
        var document = LayoutLoader.Load("""
            <Window xmlns='urn:helio:ui' xmlns:x='urn:helio:x' x:Class='T.W' Size='400,300'>
                <Expander Expanded='false' Size='200,100' />
            </Window>
            """, registry);
        var window = (Window)document.Root.Control;
        window.TextMeasurer = _ctx;
        window.PerformLayout();

        Assert.Equal(28, document.Root.Children[0].Control.Size.Y);
        Assert.Contains("Size=\"200,100\"", LayoutWriter.Write(document));
    }

    [Fact]
    public void ToggleSwitch_TogglesByClickAndSpace()
    {
        var toggle = new ToggleSwitch { Text = "On" };
        _window.Add(toggle);
        _window.PerformLayout();

        Click(new(10, 10));
        Assert.True(toggle.Checked);
        _window.HandleKeyDown(Key.Space);
        Assert.False(toggle.Checked);
    }

    [Fact]
    public void LoadingControls_AskForFramesOnlyWhileShown()
    {
        bool Animates(Control control)
        {
            var window = new Window { Size = new(400, 300) };
            window.Add(control);
            window.Draw(_ctx);
            return window.IsInvalidated;
        }

        Assert.True(Animates(new Throbber { Size = new(32, 32) }));
        Assert.False(Animates(new Throbber { Size = new(32, 32), IsVisible = false }));
        Assert.True(Animates(new ProgressBar { Size = new(100, 20), Indeterminate = true }));
        Assert.False(Animates(new ProgressBar { Size = new(100, 20) }));
    }
}
