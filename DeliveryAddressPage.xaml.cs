
using Dapper;
using FreshFarm.Database;
using MauiAppMVVMDEMO.Common;
using Microsoft.Maui.Storage;
using System.Globalization;
using System.Collections.Generic;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

public partial class DeliveryAddressPage : ContentPage
{
    // ============================================================
    // DATABASE HELPER
    // ============================================================

    private readonly Conn_Helper _connHelper = new();

    // ============================================================
    // PAGE STATE
    // ============================================================

    private HashSet<string> _selectedInstructions =
    new(StringComparer.OrdinalIgnoreCase);


    private bool _isSavingInstruction;

    // ============================================================
    // DATABASE RESULT MODELS
    // ============================================================

    private sealed class SavedAddress
    {
        public string DoorNumber { get; set; } = string.Empty;

        public string HouseName { get; set; } = string.Empty;

        public string StreetName { get; set; } = string.Empty;
    }

    private sealed class GeoCoordinate
    {
        public double Latitude { get; set; }

        public double Longitude { get; set; }
    }

    private sealed class InstructionRecord
    {
        public int DeliveryInstructionSelection { get; set; }

        public string? DeliveryInstruction { get; set; }
    }

    // ============================================================
    // CONSTRUCTOR
    // ============================================================

    public DeliveryAddressPage()
    {
        InitializeComponent();
    }

    // ============================================================
    // PAGE APPEARING
    // ============================================================

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadSavedDeliveryAddressAsync();

        await LoadSavedDeliveryInstructionAsync();
    }

    // ============================================================
    // CURRENT LOGGED-IN USER
    // ============================================================

    private static string GetLoggedInCredentialId()
    {
        return Preferences.Default
            .Get("CredentialId", string.Empty)
            .Trim();
    }

    // ============================================================
    // LOAD ADDRESS FROM BOTH SQL TABLES
    //
    // TABLE 1: dbo.Masters_Address
    // TABLE 2: dbo.Master_Geo_Tagging
    //
    // CONNECTION: Conn_Helper / Conn_Session
    // ============================================================

    private async Task LoadSavedDeliveryAddressAsync()
    {
        try
        {
            string userId = GetLoggedInCredentialId();

            System.Diagnostics.Debug.WriteLine(
                $"DeliveryAddressPage CredentialId: [{userId}]");

            if (string.IsNullOrWhiteSpace(userId))
            {
                AddressLine1Label.Text = "Login user ID not found";
                AddressLabel.Text = string.Empty;
                AddressLine2Label.Text = string.Empty;
                return;
            }

            const string addressSql = """
            SELECT TOP (1)
                DoorNo AS DoorNumber,
                House_Name AS HouseName,
                Street_Name AS StreetName
            FROM dbo.Masters_Address
            WHERE [id] = @UserId
            ORDER BY i_id DESC;
            """;

            SavedAddress? address =
                await _connHelper.QuerySingleOrDefaultAsync<SavedAddress>(
                    addressSql,
                    new { UserId = userId });

            const string geoSql = """
            SELECT TOP (1)
                Latitude,
                Longitude
            FROM dbo.Master_Geo_Tagging
            WHERE [id] = @UserId
              AND Latitude IS NOT NULL
              AND Longitude IS NOT NULL;
            """;

            GeoCoordinate? coordinates =
                await _connHelper.QuerySingleOrDefaultAsync<GeoCoordinate>(
                    geoSql,
                    new { UserId = userId });

            string doorNo = address?.DoorNumber?.Trim() ?? string.Empty;
            string houseName = address?.HouseName?.Trim() ?? string.Empty;
            string streetName = address?.StreetName?.Trim() ?? string.Empty;

            double? latitude = coordinates?.Latitude;
            double? longitude = coordinates?.Longitude;

            string mapAddress = string.Empty;

            if (latitude.HasValue &&
                longitude.HasValue &&
                latitude.Value >= -90 &&
                latitude.Value <= 90 &&
                longitude.Value >= -180 &&
                longitude.Value <= 180 &&
                (latitude.Value != 0 || longitude.Value != 0))
            {
                mapAddress = await GetMapAddressFromCoordinatesAsync(
                    latitude.Value,
                    longitude.Value);
            }

            var parts = new List<string>();

            AddAddressPart(parts, doorNo);
            AddAddressPart(parts, houseName);
            AddAddressPart(parts, streetName);

            foreach (string part in mapAddress.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries))
            {
                AddAddressPart(parts, part);
            }

            string fullAddress = string.Join(", ", parts);

            AddressLine1Label.Text =
                !string.IsNullOrWhiteSpace(fullAddress)
                    ? fullAddress
                    : "Address not found for this user in SQL Server.";

            AddressLabel.Text = string.Empty;
            AddressLine2Label.Text = string.Empty;

            System.Diagnostics.Debug.WriteLine(
                $"Final DeliveryAddressPage address: {fullAddress}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"DeliveryAddressPage SQL address error: {ex}");

            AddressLine1Label.Text = "Unable to load delivery address.";
            AddressLabel.Text = string.Empty;
            AddressLine2Label.Text = string.Empty;
        }
    }

    // ============================================================
    // REVERSE GEOCODING
    // OPENSTREETMAP / NOMINATIM
    // ============================================================

    private async Task<string> GetMapAddressFromCoordinatesAsync(
        double latitude,
        double longitude)
    {
        string lat = latitude.ToString(
            CultureInfo.InvariantCulture);

        string lon = longitude.ToString(
            CultureInfo.InvariantCulture);

        string url =
            "https://nominatim.openstreetmap.org/reverse" +
            $"?format=jsonv2&addressdetails=1&zoom=18&lat={lat}&lon={lon}";

        using var client = new HttpClient();

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "MauiAppMVVMDEMO/1.0");

        using var response = await client.GetAsync(url);

        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();

        using var document = System.Text.Json.JsonDocument.Parse(json);

        if (document.RootElement.TryGetProperty(
            "display_name",
            out var displayName))
        {
            return displayName.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    // ============================================================
    // ADD UNIQUE ADDRESS PART
    // ============================================================

    private static void AddAddressPart(
        List<string> parts,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        value = value.Trim();

        if (!parts.Any(existing => string.Equals(
            existing,
            value,
            StringComparison.OrdinalIgnoreCase)))
        {
            parts.Add(value);
        }
    }

    // ============================================================
    // DELIVERY INSTRUCTIONS
    // TABLE: dbo.Master_Insructions
    // ============================================================

    private static bool IsValidDeliveryInstruction(
        string instruction)
    {
        return instruction is
            "Pet At Home" or
            "Leave At Door" or
            "Place in Bag" or
            "Ring the Bell" or
            "Leave with Security" or
            "Leave on Shoe Rack";
    }

    // ============================================================
    // LOAD SAVED INSTRUCTION FOR CURRENT USER
    // ============================================================

    private async Task LoadSavedDeliveryInstructionAsync()
    {
        try
        {
            string userId = GetLoggedInCredentialId();

            // Clear previously selected instructions
            _selectedInstructions.Clear();

            if (string.IsNullOrWhiteSpace(userId))
            {
                ApplyInstructionSelection();

                System.Diagnostics.Debug.WriteLine(
                    "Cannot load delivery instruction: CredentialId is empty.");

                return;
            }

            const string sql = """
            SELECT
                Delivery_Instruction_Selection
                    AS DeliveryInstructionSelection,
                Delivery_Instruction
                    AS DeliveryInstruction
            FROM dbo.Master_Insructions
            WHERE [id] = @UserId;
            """;

            IEnumerable<InstructionRecord> results =
                await _connHelper.QueryAsync<InstructionRecord>(
                    sql,
                    new { UserId = userId });

            foreach (var result in results)
            {
                string instruction =
                    result.DeliveryInstruction?.Trim() ?? string.Empty;

                if (result.DeliveryInstructionSelection == 1 &&
                    IsValidDeliveryInstruction(instruction))
                {
                    _selectedInstructions.Add(instruction);
                }
            }

            ApplyInstructionSelection();

            System.Diagnostics.Debug.WriteLine(
                $"Instructions loaded: UserId={userId}, " +
                $"Selected={string.Join(", ", _selectedInstructions)}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Load delivery instruction failed: {ex}");

            await DisplayAlert(
                "Database Error",
                $"Could not load the saved delivery instructions.\n{ex.Message}",
                "OK");
        }
    }

    // ============================================================
    // SAVE OR DESELECT DELIVERY INSTRUCTION
    //
    // USES Conn_Helper TRANSACTION SUPPORT
    // ============================================================

    private async Task SelectInstruction(string instruction)
{
    if (_isSavingInstruction)
        return;

    string userId = GetLoggedInCredentialId();

    if (string.IsNullOrWhiteSpace(userId))
    {
        await DisplayAlert(
            "Login Required",
            "Could not identify the logged-in user.",
            "OK");

        return;
    }

    if (!IsValidDeliveryInstruction(instruction))
        return;

    // Create a temporary copy of the selected instructions.
    var newInstructions = new HashSet<string>(
        _selectedInstructions,
        StringComparer.OrdinalIgnoreCase);

    // Toggle the tapped instruction.
    if (!newInstructions.Add(instruction))
    {
        newInstructions.Remove(instruction);
    }

    _isSavingInstruction = true;

    try
    {
        const string deleteSql = """
            DELETE FROM dbo.Master_Insructions
            WHERE [id] = @UserId;
            """;

        const string insertSql = """
            INSERT INTO dbo.Master_Insructions
            (
                [id],
                Delivery_Instruction_Selection,
                Delivery_Instruction
            )
            VALUES
            (
                @UserId,
                1,
                @Instruction
            );
            """;

        await _connHelper.ExecuteInTransactionAsync(
            async (connection, transaction) =>
            {
                await connection.ExecuteAsync(
                    deleteSql,
                    new { UserId = userId },
                    transaction);

                var records = newInstructions.Select(x => new
                {
                    UserId = userId,
                    Instruction = x
                }).ToList();

                if (records.Count > 0)
                {
                    await connection.ExecuteAsync(
                        insertSql,
                        records,
                        transaction);
                }
            });

        // Update the UI only after successful database save.
        _selectedInstructions = newInstructions;

        ApplyInstructionSelection();

        await DisplayInstructionCardAnimation(instruction);
    }
    catch (Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(
            $"Save delivery instruction failed: {ex}");

        await DisplayAlert(
            "Save Failed",
            $"The delivery instruction was not saved.\n{ex.Message}",
            "OK");

        await LoadSavedDeliveryInstructionAsync();
    }
    finally
    {
        _isSavingInstruction = false;
    }
}

    // ============================================================
    // CARD ANIMATION
    // ============================================================

    private async Task DisplayInstructionCardAnimation(
        string instruction)
    {
        VisualElement? card = instruction switch
        {
            "Pet At Home" => PetAtHomeCard,

            "Leave At Door" => LeaveAtDoorCard,

            "Place in Bag" => PlaceInBagCard,

            "Ring the Bell" => RingBellCard,

            "Leave with Security" => LeaveWithSecurityCard,

            "Leave on Shoe Rack" => LeaveOnShoeRackCard,

            _ => null
        };

        if (card == null)
            return;

        await card.ScaleTo(
            1.04,
            90,
            Easing.CubicOut);

        await card.ScaleTo(
            1.0,
            100,
            Easing.CubicIn);
    }

    // ============================================================
    // SIX XAML TAP HANDLERS
    // ============================================================

    private async void OnPetAtHomeTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Pet At Home");
    }

    private async void OnLeaveAtDoorTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Leave At Door");
    }

    private async void OnPlaceInBagTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Place in Bag");
    }

    private async void OnRingBellTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Ring the Bell");
    }

    private async void OnLeaveWithSecurityTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Leave with Security");
    }

    private async void OnLeaveOnShoeRackTapped(
        object sender,
        TappedEventArgs e)
    {
        await SelectInstruction("Leave on Shoe Rack");
    }

    // ============================================================
    // UPDATE CHECKBOXES AND CARD BACKGROUNDS
    // ============================================================

    private void UpdateInstructionCard(
    Border card,
    Border selectedMark,
    string instruction)
    {
        bool selected =
            _selectedInstructions.Contains(instruction);

        selectedMark.IsVisible = selected;

        card.StrokeThickness = selected ? 2 : 1;

        card.Stroke = selected
            ? Color.FromArgb("#26965B")
            : Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#555555")
                : Color.FromArgb("#D0D0D0");

        card.BackgroundColor = selected
            ? Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#20392D")
                : Color.FromArgb("#EAF7EF")
            : Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#1E1E1E")
                : Colors.White;
    }
    private void ApplyInstructionSelection()
    {
        UpdateInstructionCard(
            PetAtHomeCard,
            PetAtHomeSelectedMark,
            "Pet At Home");

        UpdateInstructionCard(
            LeaveAtDoorCard,
            LeaveAtDoorSelectedMark,
            "Leave At Door");

        UpdateInstructionCard(
            PlaceInBagCard,
            PlaceInBagSelectedMark,
            "Place in Bag");

        UpdateInstructionCard(
            RingBellCard,
            RingBellSelectedMark,
            "Ring the Bell");

        UpdateInstructionCard(
            LeaveWithSecurityCard,
            LeaveWithSecuritySelectedMark,
            "Leave with Security");

        UpdateInstructionCard(
            LeaveOnShoeRackCard,
            LeaveOnShoeRackSelectedMark,
            "Leave on Shoe Rack");
    }
    // ============================================================
    // SELECTED / UNSELECTED CARD COLORS
    // ============================================================

    private Color GetCardBackground(string instruction)
    {
        bool selected =
            _selectedInstructions.Contains(instruction);

        if (selected)
        {
            return Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#2A2A2A")
                : Color.FromArgb("#F2F2F2");
        }

        return Application.Current?.RequestedTheme == AppTheme.Dark
            ? Color.FromArgb("#1E1E1E")
            : Colors.White;
    }


    // ============================================================
    // EDIT HOUSE ADDRESS
    // ============================================================

    private async void OnEditHouseAddressTapped(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            await Navigation.PushModalAsync(
                new EditHouseAddressPage());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Edit address navigation error: {ex}");

            await DisplayAlert(
                "Error",
                "Unable to open the address editor.",
                "OK");
        }
    }
    // ============================================================
    // UPDATE ADDRESS / OPEN MAP PAGE
    // ============================================================

    private async void OnUpdateAddressClicked(
        object sender,
        EventArgs e)
    {
        try
        {
            await Navigation.PushAsync(
                new DeliveryLocationPage());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"DeliveryLocationPage navigation error: {ex}");

            await DisplayAlert(
                "Navigation Error",
                ex.Message,
                "OK");
        }
    }
}
