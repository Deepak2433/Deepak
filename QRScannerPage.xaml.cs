
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace MauiAppMVVMDEMO.Pages.QRScanner;

public partial class QRScannerPage : ContentPage
{
    private bool _isProcessingScan;

    public QRScannerPage()
    {
        InitializeComponent();

        cameraBarcodeReaderView.Options =
            new BarcodeReaderOptions
            {
                Formats = BarcodeFormats.TwoDimensional,
                AutoRotate = true,
                Multiple = false
            };
    }

    // =========================================================
    // QR CODE DETECTED
    // =========================================================

    private void BarcodesDetected(
        object sender,
        BarcodeDetectionEventArgs e)
    {
        if (_isProcessingScan)
        {
            return;
        }

        BarcodeResult? result =
            e.Results.FirstOrDefault();

        if (result == null)
        {
            return;
        }

        string qrValue =
            result.Value?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(qrValue))
        {
            return;
        }

        _isProcessingScan = true;

        MainThread.BeginInvokeOnMainThread(
            async () =>
            {
                await ProcessQrCode(qrValue);
            });
    }

    // =========================================================
    // PROCESS QR VALUE
    // =========================================================

    private async Task ProcessQrCode(string qrValue)
    {
        try
        {
            // Stop scanning while processing.
            cameraBarcodeReaderView.IsDetecting = false;

            // =================================================
            // FIRST TEST QR
            // =================================================

            if (qrValue.Equals(
                "FF-MILK-STD-500",
                StringComparison.OrdinalIgnoreCase))
            {
                await Navigation.PushAsync(
                    new MilkPacketDetailsPage(
                        productName: "Standardised Milk",
                        milkType: "Standardised",
                        netQuantity: "500 ml",
                        mrp: "₹30"));

                return;
            }

            // =================================================
            // UNKNOWN QR
            // =================================================

            await DisplayAlert(
                "Invalid QR Code",
                "This QR code is not a FreshFarm milk packet QR code.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "QR Scanner",
                ex.Message,
                "OK");
        }
        finally
        {
            _isProcessingScan = false;

            cameraBarcodeReaderView.IsDetecting = true;
        }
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

    protected override void OnDisappearing()
    {
        cameraBarcodeReaderView.IsDetecting = false;

        base.OnDisappearing();
    }
}

