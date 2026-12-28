
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Extensions;
using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System.Diagnostics;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

public partial class AccountPage : ContentPage
{
    private readonly Conn_Helper _connHelper;

    // Holds account details returned from SQL Server.
    private sealed class AccountRecord
    {
        public string? Username { get; set; }

        public string? FirstName { get; set; }

        public string? LastName { get; set; }

        public string? MobileNumber { get; set; }
    }

    public AccountPage()
    {
        InitializeComponent();

        // Initialize the existing database helper.
        _connHelper = new Conn_Helper();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Reset the display every time this page appears.
        UsernameLabel.Text = Preferences.Get("UserName", "User");
        MobileNumberLabel.Text = string.Empty;

        await LoadAccountDetailsAsync();
    }

    // ==========================================
    // LOAD ACCOUNT DETAILS
    // ==========================================

    private async Task LoadAccountDetailsAsync()
    {
        string credentialId =
            Preferences.Get("CredentialId", string.Empty);

        if (string.IsNullOrWhiteSpace(credentialId))
        {
            Debug.WriteLine(
                "[ACCOUNT] Current user's CredentialId is missing.");

            return;
        }

        try
        {
            string sql = @"
                SELECT
                    M.[Name] AS Username,
                    P.[First_Name] AS FirstName,
                    P.[Last_Name] AS LastName,
                    P.[Mobile_Number] AS MobileNumber
                FROM dbo.Masters AS M
                LEFT JOIN dbo.MasterProfileData AS P
                    ON P.[id] = M.[Id]
                WHERE M.[Id] = @CredentialId;";

            // Retrieve the current user's account details.
            AccountRecord? account =
                await _connHelper.QuerySingleOrDefaultAsync<AccountRecord>(
                    sql,
                    new
                    {
                        CredentialId = credentialId
                    });

            if (account == null)
            {
                Debug.WriteLine(
                    $"[ACCOUNT] No master record matched CredentialId: {credentialId}");

                return;
            }

            string username =
                string.IsNullOrWhiteSpace(account.Username)
                    ? Preferences.Get("UserName", "User")
                    : account.Username.Trim();

            string firstName =
                account.FirstName?.Trim() ?? string.Empty;

            string lastName =
                account.LastName?.Trim() ?? string.Empty;

            string mobileNumber =
                account.MobileNumber?.Trim() ?? string.Empty;

            string fullName = $"{firstName} {lastName}".Trim();

            // Saved profile name takes priority.
            // If no profile name exists, display the master username.
            UsernameLabel.Text =
                string.IsNullOrWhiteSpace(fullName)
                    ? username
                    : fullName;

            // Display the saved mobile number.
            MobileNumberLabel.Text = mobileNumber;

            Debug.WriteLine(
                "[ACCOUNT] Account details loaded successfully.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ACCOUNT PROFILE ERROR] {ex}");

            await DisplayAlert(
                "Account Error Details",
                ex.Message,
                "OK");
        }
    }

    // ==========================================
    // ACCOUNT NAVIGATION
    // ==========================================

    private async void SettingsButton_Clicked(
        object sender,
        EventArgs e)
    {
        await Navigation.PushAsync(new LogoutPage());
    }

    private async void ComposeImage_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new ProfileDetailsPage());
    }

    private async void Subscribed_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new MySubscriptionsPage());
    }

    private async void Delievery_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new DeliveryAddressPage());
    }

    private async void Pause_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new PauseDeliveriesPage());
    }

    private async void Order_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new OrderHistoryPage());
    }

    private async void Transcation_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(new TranscationHistoryPage());
    }

    // ==========================================
    // CUSTOMER SUPPORT
    // ==========================================


    

    private async void OnmTapped(
        object sender,
        EventArgs e)
    {
        await this.ShowPopupAsync(
            new CustomerSupport(),
            new PopupOptions
            {
                CanBeDismissedByTappingOutsideOfPopup = true,
                PageOverlayColor = Color.FromArgb("#99000000")
            });
    }

    
}
