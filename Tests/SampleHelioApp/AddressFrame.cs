using Helio.Controls;

namespace SampleHelioApp;

// the base is declared here too: the generator doesn't see the partials it generates for other layouts
public partial class AddressFrame : GroupBox
{
    public AddressFrame() => InitializeComponent();

    public void CopyFrom(AddressFrame other)
    {
        street.Text = other.street.Text;
        postalCode.Text = other.postalCode.Text;
        city.Text = other.city.Text;
    }
}
