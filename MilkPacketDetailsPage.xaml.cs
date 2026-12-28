
namespace MauiAppMVVMDEMO.Pages.QRScanner;

public partial class MilkPacketDetailsPage : ContentPage
{
    public MilkPacketDetailsPage(
        string productName,
        string milkType,
        string netQuantity,
        string mrp)
    {
        InitializeComponent();

        productNameLabel.Text = productName;
        milkTypeLabel.Text = milkType;
        netQuantityLabel.Text = netQuantity;
        mrpLabel.Text = mrp;
    }

    // =========================================================
    // BACK
    // =========================================================

    private async void OnBackClicked(
        object? sender,
        EventArgs e)
    {
        await Navigation.PopAsync();
    }
}

