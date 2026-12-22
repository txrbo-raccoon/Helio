using Helio.Controls;

namespace Helio.Tests.Layouts;

public partial class TestWindow
{
    public int OkClicks;
    public int AgreeChanges;

    public TestWindow() => InitializeComponent();

    public Label TitleLabel => title;
    public Button Ok => ok;
    public Panel Body => body;
    public CheckBox Agree => agree;
    public CustomControl Custom => custom;

    private void OnOk(object? sender, EventArgs e) => OkClicks++;

    // the layout sets Checked="true" before this is subscribed, so it must not count that
    private void OnAgreeChanged(object? sender, EventArgs e) => AgreeChanges++;
}

public class CustomControl : Control
{
    public int Level { get; set; }
    public float Ratio { get; set; }
}
