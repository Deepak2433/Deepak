
using CommunityToolkit.Maui.Extensions;
using FreshFarm.Database;
using Microsoft.Maui.ApplicationModel;

namespace MauiAppMVVMDEMO.Pages;

public partial class CustomerSupport : ContentView
{
    public CustomerSupport()
    {
        InitializeComponent();

        _ = LoadSupportDetailsAsync();
    }

    // =========================================================
    // LOAD SUPPORT DETAILS FROM SQL SERVER
    // =========================================================

    private async Task LoadSupportDetailsAsync()
    {
        try
        {
            string sql = """
                SELECT TOP (1)
                    whatsappNo,
                    MobileNo,
                    Mobile_avl_time,
                    Whatsapp_avl_time
                FROM dbo.Master_Support
                ORDER BY i_id DESC;
                """;

            Conn_Helper connHelper = new Conn_Helper();

            SupportDetails? details =
                await connHelper.QuerySingleOrDefaultAsync<SupportDetails>(sql);

            if (details == null)
            {
                whatsappNo.Text = "Not available";
                mobileNo.Text = "Not available";

                whatsapp_avl_time.Text = "";
                Mobile_avl_time.Text = "";

                return;
            }

            // WhatsApp details
            whatsappNo.Text = details.whatsappNo ?? "";
            whatsapp_avl_time.Text = details.Whatsapp_avl_time ?? "";

            // Mobile call details
            mobileNo.Text = details.MobileNo ?? "";
            Mobile_avl_time.Text = details.Mobile_avl_time ?? "";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                "Customer Support Loading Error: " + ex.Message);

            whatsappNo.Text = "Not available";
            mobileNo.Text = "Not available";

            whatsapp_avl_time.Text = "";
            Mobile_avl_time.Text = "";
        }
    }

    // =========================================================
    // DATABASE RECORD MODEL
    // =========================================================

    private class SupportDetails
    {
        public string? whatsappNo { get; set; }

        public string? MobileNo { get; set; }

        public string? Mobile_avl_time { get; set; }

        public string? Whatsapp_avl_time { get; set; }
    }

    // =========================================================
    // CLOSE POPUP
    // =========================================================

    private async void OnCloseClicked(object sender, EventArgs e)
    {
        await ClosePopupAsync();
    }

    // =========================================================
    // WHATSAPP
    // =========================================================

    private async void OnWhatsAppClicked(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            string number = new string(
                (whatsappNo.Text ?? "")
                .Where(char.IsDigit)
                .ToArray());

            if (string.IsNullOrWhiteSpace(number))
            {
                await ShowErrorAsync("WhatsApp number is not available.");
                return;
            }

            string whatsappUrl = $"https://wa.me/{number}";

            await Launcher.Default.OpenAsync(whatsappUrl);
        }
        catch (Exception)
        {
            await ShowErrorAsync(
                "WhatsApp could not be opened.");
        }
    }

    // =========================================================
    // PHONE CALL
    // =========================================================

    private async void OnCallClicked(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            string number = mobileNo.Text ?? "";

            if (string.IsNullOrWhiteSpace(number))
            {
                await ShowErrorAsync("Mobile number is not available.");
                return;
            }

            if (PhoneDialer.Default.IsSupported)
            {
                PhoneDialer.Default.Open(number);
            }
            else
            {
                await ShowErrorAsync(
                    "Phone calling is not supported on this device.");
            }
        }
        catch (Exception)
        {
            await ShowErrorAsync(
                "Unable to open the phone dialer.");
        }
    }

    // =========================================================
    // FAQ
    // =========================================================

    private async void OnFAQClicked(
        object sender,
        TappedEventArgs e)
    {
        await ClosePopupAsync();

        // FAQ navigation can be added here later.
    }

    // =========================================================
    // CLOSE POPUP METHOD
    // =========================================================

    private async Task ClosePopupAsync()
    {
        try
        {
            await Shell.Current.ClosePopupAsync();
        }
        catch
        {
            // Popup may already be closed.
        }
    }

    // =========================================================
    // ERROR MESSAGE
    // =========================================================

    private static async Task ShowErrorAsync(string message)
    {
        if (Shell.Current != null)
        {
            await Shell.Current.DisplayAlert(
                "Customer Support",
                message,
                "OK");
        }
    }

    // =========================================================
    // COPY NUMBER
    // =========================================================

    private async void OnDeviceIdTapped(
        object sender,
        TappedEventArgs e)
    {
        if (sender is Label label &&
            !string.IsNullOrWhiteSpace(label.Text))
        {
            await Clipboard.Default.SetTextAsync(label.Text);
        }
    }
}
