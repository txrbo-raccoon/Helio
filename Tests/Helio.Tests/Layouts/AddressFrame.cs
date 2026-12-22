using Helio.Controls;

namespace Helio.Tests.Layouts;

// the base must be declared here too: the generator doesn't see the other layouts' generated partials
public partial class AddressFrame : Panel
{
    public AddressFrame() => InitializeComponent();

    public TextBox Street => street;
}
