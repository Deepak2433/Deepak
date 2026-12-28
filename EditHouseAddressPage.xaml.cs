
using Dapper;
using FreshFarm.Database;
using MauiAppMVVMDEMO.Common;
using Microsoft.Maui.Storage;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

public partial class EditHouseAddressPage : ContentPage
{
    // =========================================================
    // DATABASE HELPER
    // =========================================================

    private readonly Conn_Helper _connHelper = new();

    // =========================================================
    // PAGE STATE
    // =========================================================

    private bool _isSaving;
    private bool _isLoading;

    // =========================================================
    // DATABASE RESULT MODEL
    // =========================================================

    private sealed class SavedAddress
    {
        public string DoorNumber { get; set; } = string.Empty;

        public string HouseName { get; set; } = string.Empty;

        public string StreetName { get; set; } = string.Empty;
    }

    // =========================================================
    // CONSTRUCTOR
    // =========================================================

    public EditHouseAddressPage()
    {
        InitializeComponent();

        // Display locally saved address immediately.

        DeliveryAddressData address =
            DeliveryAddressHelper.GetAddress();

        DoorNumberEntry.Text = address.DoorNumber;

        HouseNameEntry.Text = address.HouseName;

        StreetNameEntry.Text = address.StreetName;
    }

    // =========================================================
    // CURRENT LOGGED-IN USER
    // =========================================================

    private static string GetLoggedInCredentialId()
    {
        return Preferences.Default
            .Get("CredentialId", string.Empty)
            .Trim();
    }

    // =========================================================
    // LOAD ADDRESS FROM SQL SERVER
    //
    // TABLE: dbo.Masters_Address
    // CONNECTION: Conn_Helper / Conn_Session
    // =========================================================

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isLoading)
            return;

        string userId = GetLoggedInCredentialId();

        if (string.IsNullOrWhiteSpace(userId))
        {
            await DisplayAlert(
                "Login Required",
                "Your user ID is missing. Please log in again.",
                "OK");

            return;
        }

        try
        {
            _isLoading = true;

            const string sql = """
                SELECT TOP (1)
                    DoorNo AS DoorNumber,
                    House_Name AS HouseName,
                    Street_Name AS StreetName
                FROM dbo.Masters_Address
                WHERE [id] = @UserId
                ORDER BY i_id DESC;
                """;

            SavedAddress? result =
                await _connHelper.QuerySingleOrDefaultAsync<SavedAddress>(
                    sql,
                    new { UserId = userId });

            if (result != null)
            {
                // Update the input fields.

                DoorNumberEntry.Text =
                    result.DoorNumber ?? string.Empty;

                HouseNameEntry.Text =
                    result.HouseName ?? string.Empty;

                StreetNameEntry.Text =
                    result.StreetName ?? string.Empty;

                // Synchronize local address storage.

                DeliveryAddressData address =
                    DeliveryAddressHelper.GetAddress();

                address.DoorNumber =
                    DoorNumberEntry.Text ?? string.Empty;

                address.HouseName =
                    HouseNameEntry.Text ?? string.Empty;

                address.StreetName =
                    StreetNameEntry.Text ?? string.Empty;

                DeliveryAddressHelper.SaveAddress(address);

                System.Diagnostics.Debug.WriteLine(
                    $"House address loaded for user: {userId}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine(
                    $"No house address found for user: {userId}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Error loading address from SQL: {ex}");

            await DisplayAlert(
                "Database Error",
                "Unable to load the saved address from the database. " +
                "The locally saved address is still available.\n\n" +
                ex.Message,
                "OK");
        }
        finally
        {
            _isLoading = false;
        }
    }

    // =========================================================
    // CANCEL / BACK
    // =========================================================

    private async void OnCancelClicked(
        object sender,
        EventArgs e)
    {
        await Navigation.PopModalAsync();
    }

    // =========================================================
    // SAVE ADDRESS TO SQL SERVER
    //
    // TABLE: dbo.Masters_Address
    // CONNECTION: Conn_Helper / Conn_Session
    // =========================================================

    private async Task SaveAddressToDatabaseAsync(
        string userId,
        string doorNumber,
        string houseName,
        string streetName)
    {
        const string sql = """
            IF EXISTS
            (
                SELECT 1
                FROM dbo.Masters_Address
                    WITH (UPDLOCK, HOLDLOCK)
                WHERE [id] = @UserId
            )
            BEGIN
                UPDATE dbo.Masters_Address
                SET DoorNo = @DoorNo,
                    House_Name = @HouseName,
                    Street_Name = @StreetName
                WHERE [id] = @UserId;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.Masters_Address
                (
                    [id],
                    DoorNo,
                    House_Name,
                    Street_Name
                )
                VALUES
                (
                    @UserId,
                    @DoorNo,
                    @HouseName,
                    @StreetName
                );
            END;
            """;

        await _connHelper.ExecuteInTransactionAsync(
            async (connection, transaction) =>
            {
                await connection.ExecuteAsync(
                    sql,
                    new
                    {
                        UserId = userId,
                        DoorNo = doorNumber,
                        HouseName = string.IsNullOrWhiteSpace(houseName)
                            ? null
                            : houseName,
                        StreetName = streetName
                    },
                    transaction);
            });
    }

    // =========================================================
    // SUBMIT
    // =========================================================

    private async void OnSubmitClicked(
        object sender,
        EventArgs e)
    {
        if (_isSaving)
            return;

        string doorNumber =
            DoorNumberEntry.Text?.Trim() ?? string.Empty;

        string houseName =
            HouseNameEntry.Text?.Trim() ?? string.Empty;

        string streetName =
            StreetNameEntry.Text?.Trim() ?? string.Empty;

        // -----------------------------------------------------
        // VALIDATION: REQUIRED FIELDS
        // -----------------------------------------------------

        if (string.IsNullOrWhiteSpace(doorNumber))
        {
            await DisplayAlert(
                "Required",
                "Please enter your Door No. / House No.",
                "OK");

            DoorNumberEntry.Focus();

            return;
        }

        if (string.IsNullOrWhiteSpace(streetName))
        {
            await DisplayAlert(
                "Required",
                "Please enter your Street Name.",
                "OK");

            StreetNameEntry.Focus();

            return;
        }

        // -----------------------------------------------------
        // VALIDATION: SQL COLUMN LENGTHS
        // -----------------------------------------------------

        if (doorNumber.Length > 20)
        {
            await DisplayAlert(
                "Invalid Door Number",
                "Door No. must not exceed 20 characters.",
                "OK");

            DoorNumberEntry.Focus();

            return;
        }

        if (houseName.Length > 30)
        {
            await DisplayAlert(
                "Invalid House Name",
                "House Name must not exceed 30 characters.",
                "OK");

            HouseNameEntry.Focus();

            return;
        }

        if (streetName.Length > 30)
        {
            await DisplayAlert(
                "Invalid Street Name",
                "Street Name must not exceed 30 characters.",
                "OK");

            StreetNameEntry.Focus();

            return;
        }

        // -----------------------------------------------------
        // CURRENT USER
        // -----------------------------------------------------

        string userId = GetLoggedInCredentialId();

        if (string.IsNullOrWhiteSpace(userId))
        {
            await DisplayAlert(
                "Login Required",
                "Your user ID is missing. Please log in again.",
                "OK");

            return;
        }

        // -----------------------------------------------------
        // SAVE
        // -----------------------------------------------------

        try
        {
            _isSaving = true;

            SubmitButton.IsEnabled = false;

            SubmitButton.Text = "Saving...";

            // STEP 1: SAVE TO SQL SERVER.

            await SaveAddressToDatabaseAsync(
                userId,
                doorNumber,
                houseName,
                streetName);

            // STEP 2: UPDATE LOCAL ADDRESS CACHE.

            // GetAddress() preserves the existing coordinates,
            // FullAddress, Label and SelectedInstruction.

            DeliveryAddressData address =
                DeliveryAddressHelper.GetAddress();

            address.DoorNumber = doorNumber;

            address.HouseName = houseName;

            address.StreetName = streetName;

            // Do not modify:
            // FullAddress
            // Latitude
            // Longitude
            // SelectedInstruction

            bool saved =
                DeliveryAddressHelper.SaveAddress(address);

            if (!saved)
            {
                await DisplayAlert(
                    "Warning",
                    "The address was saved to SQL Server, " +
                    "but local storage could not be updated.",
                    "OK");

                return;
            }

            System.Diagnostics.Debug.WriteLine(
                $"House address saved successfully for user: {userId}");

            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Error saving house address: {ex}");

            await DisplayAlert(
                "Save Failed",
                "Unable to save the house address.\n\n" +
                ex.Message,
                "OK");
        }
        finally
        {
            _isSaving = false;

            SubmitButton.IsEnabled = true;

            SubmitButton.Text = "Submit";
        }
    }
}
