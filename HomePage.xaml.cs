using MauiAppMVVMDEMO.Pages.ProductPages;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Extensions;
using FreshFarm.Database;
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Helper;
using Microsoft.Maui.Storage;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;

namespace MauiAppMVVMDEMO.Pages;

public partial class HomePage : ContentPage
{
    public ObservableCollection<Product> Products { get; set; }
        = new ObservableCollection<Product>();

    private readonly Conn_Helper _connHelper = new();

    private int _currentProductIndex = 0;

    private sealed class SavedAddress
    {
        public string DoorNumber { get; set; } = string.Empty;
        public string HouseName { get; set; } = string.Empty;
        public string StreetName { get; set; } = string.Empty;
    }

    private sealed class SavedCoordinates
    {
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }

    private sealed class HomeUserRecord
    {
        public string? Username { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
    }

    public HomePage()
    {
        InitializeComponent();

        string username = Preferences.Get("UserName", "User");
        WelcomeLabel.Text = $"Hello {username} 👋";

        _ = LoadProductsFromSqlAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadWelcomeNameAsync();

        await LoadDeliveryAddressAsync();
    }
    // LOAD CURRENT USER DISPLAY NAME

    private async Task LoadWelcomeNameAsync()
    {
        try
        {
            string credentialId =
                Preferences.Get("CredentialId", string.Empty).Trim();

            // Default name for a new user.
            string displayName =
                Preferences.Get("UserName", "User");

            if (!string.IsNullOrWhiteSpace(credentialId))
            {
                const string sql = """
                SELECT
                    M.[Name] AS Username,
                    P.[First_Name] AS FirstName,
                    P.[Last_Name] AS LastName
                FROM dbo.Masters AS M
                LEFT JOIN dbo.MasterProfileData AS P
                    ON P.[id] = M.[Id]
                WHERE M.[Id] = @CredentialId;
                """;

                HomeUserRecord? user =
                    await _connHelper.QuerySingleOrDefaultAsync<HomeUserRecord>(
                        sql,
                        new { CredentialId = credentialId });

                if (user != null)
                {
                    string firstName =
                        user.FirstName?.Trim() ?? string.Empty;

                    string lastName =
                        user.LastName?.Trim() ?? string.Empty;

                    string fullName =
                        $"{firstName} {lastName}".Trim();

                    // Updated profile name takes priority.
                    if (!string.IsNullOrWhiteSpace(fullName))
                    {
                        displayName = fullName;
                    }
                    else if (!string.IsNullOrWhiteSpace(user.Username))
                    {
                        displayName = user.Username.Trim();
                    }
                }
            }

            WelcomeLabel.Text = $"Hello {displayName} 👋";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"HomePage welcome name error: {ex}");

            // Keep the login username if SQL loading fails.
            string username =
                Preferences.Get("UserName", "User");

            WelcomeLabel.Text = $"Hello {username} 👋";
        }
    }


    // CURRENT LOGGED-IN USER

    private static string GetLoggedInCredentialId()
    {
        return Preferences.Get("CredentialId", string.Empty).Trim();
    }

    // GET HOUSE ADDRESS FOR THE CURRENT USER

    private async Task<SavedAddress?> GetHouseAddressAsync(
        string credentialId)
    {
        const string sql = """
            SELECT TOP (1)
                DoorNo AS DoorNumber,
                House_Name AS HouseName,
                Street_Name AS StreetName
            FROM dbo.Masters_Address
            WHERE id = @CredentialId
            ORDER BY i_id DESC;
            """;

        return await _connHelper.QuerySingleOrDefaultAsync<SavedAddress>(
            sql,
            new { CredentialId = credentialId });
    }

    // GET COORDINATES FOR THE SAME LOGGED-IN USER

    private async Task<SavedCoordinates?> GetUserCoordinatesAsync(
        string credentialId)
    {
        const string sql = """
            SELECT TOP (1)
                Latitude,
                Longitude
            FROM dbo.Master_Geo_Tagging
            WHERE id = @CredentialId
              AND Latitude IS NOT NULL
              AND Longitude IS NOT NULL;
            """;

        SavedCoordinates? coordinates =
            await _connHelper.QuerySingleOrDefaultAsync<SavedCoordinates>(
                sql,
                new { CredentialId = credentialId });

        if (coordinates == null)
            return null;

        if (coordinates.Latitude < -90 ||
            coordinates.Latitude > 90 ||
            coordinates.Longitude < -180 ||
            coordinates.Longitude > 180)
        {
            return null;
        }

        return coordinates;
    }

    // LOAD DELIVERY ADDRESS

    private async Task LoadDeliveryAddressAsync()
    {
        try
        {
            string userId = GetLoggedInCredentialId();

            System.Diagnostics.Debug.WriteLine(
                $"HomePage CredentialId: [{userId}]");

            if (string.IsNullOrWhiteSpace(userId))
            {
                HomeAddressLabel.Text = "Login user ID not found";
                return;
            }

            // TABLE 1: dbo.Masters_Address

            SavedAddress? address =
                await GetHouseAddressAsync(userId);

            string doorNo = address?.DoorNumber?.Trim() ?? string.Empty;
            string houseName = address?.HouseName?.Trim() ?? string.Empty;
            string streetName = address?.StreetName?.Trim() ?? string.Empty;

            // TABLE 2: dbo.Master_Geo_Tagging

            SavedCoordinates? coordinates =
                await GetUserCoordinatesAsync(userId);

            System.Diagnostics.Debug.WriteLine(
                $"HomePage SQL house address: {doorNo}, {houseName}, {streetName}");

            System.Diagnostics.Debug.WriteLine(
                $"HomePage SQL coordinates: {coordinates?.Latitude}, {coordinates?.Longitude}");

            // REVERSE GEOCODE THE SAVED COORDINATES

            string mapAddress = string.Empty;

            if (coordinates != null &&
                (coordinates.Latitude != 0 || coordinates.Longitude != 0))
            {
                mapAddress = await GetMapAddressFromCoordinatesAsync(
                    coordinates.Latitude,
                    coordinates.Longitude);
            }

            // COMBINE BOTH TABLES INTO THE COMPLETE ADDRESS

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

            HomeAddressLabel.Text =
                !string.IsNullOrWhiteSpace(fullAddress)
                    ? (fullAddress.Length>25 ? fullAddress.Substring(0,25)+"................" :fullAddress)
                    : "Address not found for this user in SQL Server.";

            System.Diagnostics.Debug.WriteLine(
                $"Final HomePage address: {fullAddress}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"HomePage SQL address error: {ex}");

            HomeAddressLabel.Text = "Unable to load delivery address.";
        }
    }

    // GET MAP ADDRESS FROM SAVED COORDINATES

    private async Task<string> GetMapAddressFromCoordinatesAsync(
        double latitude,
        double longitude)
    {
        string lat = latitude.ToString(CultureInfo.InvariantCulture);
        string lon = longitude.ToString(CultureInfo.InvariantCulture);

        string url =
            $"https://nominatim.openstreetmap.org/reverse" +
            $"?format=jsonv2&addressdetails=1&zoom=18&lat={lat}&lon={lon}";

        using var client = new HttpClient();

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "MauiAppMVVMDEMO/1.0");

        using var response = await client.GetAsync(url);

        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        if (document.RootElement.TryGetProperty(
            "display_name",
            out JsonElement displayName))
        {
            return displayName.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    // ADD ADDRESS PART WITHOUT DUPLICATES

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

    // FORMAT HOME ADDRESS

    private string FormatHomeAddress(string fullAddress)
    {
        if (string.IsNullOrWhiteSpace(fullAddress))
            return "Select delivery location";

        string cleaned = fullAddress
            .Replace("\r\n", ", ")
            .Replace("\n", ", ")
            .Replace("\r", ", ");

        string[] parts = cleaned.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries |
            StringSplitOptions.TrimEntries);

        return parts.Length switch
        {
            0 => "Select delivery location",
            1 => parts[0],
            _ => $"{parts[0]}, {parts[1]}"
        };
    }

    // CAROUSEL POSITION CHANGED

    private void ProductsCarousel_PositionChanged(
        object sender,
        PositionChangedEventArgs e)
    {
        _currentProductIndex = e.CurrentPosition;
    }


    // LOAD PRODUCTS FROM SQL SERVER

    private async Task LoadProductsFromSqlAsync()
    {
        try
        {
            const string sql = """
            SELECT
                CONVERT(nvarchar(50), P.ProductId) AS ProductId,
                CONVERT(nvarchar(50), P.CategoryId) AS CategoryId,
                CONVERT(nvarchar(50), P.UnitId) AS UnitId,

                C.CategoryName AS CategoryName,
                P.ProductName AS Name,

                COALESCE(NULLIF(U.UnitSymbol, ''), U.UnitName, '') AS Unit,

                CASE
                    WHEN P.ShelfLifeDays IS NULL THEN ''
                    ELSE CONCAT(P.ShelfLifeDays, ' Days Shelf Life')
                END AS ShelfLife,

                COALESCE(P.Caption1, '') AS Caption1,
                COALESCE(P.Caption2, '') AS Caption2,

                COALESCE(CONVERT(nvarchar(50), R.PriceList_Id), '') AS PriceListId,

                COALESCE(R.Rate, 0) AS Rate,
                COALESCE(R.MRP, 0) AS MRP,
                COALESCE(R.Disc, 0) AS Disc,
                COALESCE(R.Disc_Pct, 0) AS Disc_Pct,

                COALESCE(CONVERT(nvarchar(50), PI.ImageId), '') AS ImageId,

                COALESCE(ID.FileName, '') AS Image,
                IMG.ImageData AS ImageData

            FROM dbo.Products AS P

            LEFT JOIN dbo.ProductCategories AS C
                ON C.CategoryId = P.CategoryId

            LEFT JOIN dbo.ProductUnits AS U
                ON U.UnitId = P.UnitId

            OUTER APPLY
            (
                SELECT TOP (1)
                    ER.PriceList_Id,
                    ER.Rate,
                    ER.MRP,
                    ER.Disc,
                    ER.Disc_Pct
                FROM dbo.Masters_Effective_Rates AS ER
                WHERE ER.Id = P.ProductId
                  AND ER.Unit_Id = P.UnitId
                  AND ER.WEF <= CONVERT(date, GETDATE())
                ORDER BY ER.WEF DESC, ER.I_Id DESC
            ) AS R

            OUTER APPLY
            (
                SELECT TOP (1)
                    MI.ImageId
                FROM dbo.Masters_Images AS MI
                WHERE MI.Id = P.ProductId
                ORDER BY
                    CASE WHEN MI.IsPrimary = 1 THEN 0 ELSE 1 END,
                    MI.SNo,
                    MI.I_Id DESC
            ) AS PI

            LEFT JOIN dbo.APP_ImageData AS IMG
                ON IMG.ImageId = TRY_CONVERT(uniqueidentifier, PI.ImageId)

            LEFT JOIN dbo.APP_ImageDetails AS ID
                ON TRY_CONVERT(uniqueidentifier, ID.ImageId) =
                   TRY_CONVERT(uniqueidentifier, PI.ImageId)

            WHERE P.IsActive = 1

            ORDER BY P.I_Id ASC;;
            """;

            List<Product> productList =
                (await _connHelper.QueryAsync<Product>(sql)).ToList();

            Products.Clear();

            foreach (Product product in productList)
            {
                Products.Add(product);
            }

            ProductsCarousel.ItemsSource = Products;

            _currentProductIndex = 0;

            if (Products.Count > 0)
            {
                StartAutoSlide();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"HomePage SQL Product Loading Error: {ex}");

            await DisplayAlert(
                "Product Loading Error",
                ex.Message,
                "OK");
        }
    }




    // AUTOMATIC SLIDESHOW

    private void StartAutoSlide()
    {
        Dispatcher.StartTimer(
            TimeSpan.FromSeconds(3),
            () =>
            {
                if (Products == null || Products.Count == 0)
                    return true;

                _currentProductIndex++;

                if (_currentProductIndex >= Products.Count)
                    _currentProductIndex = 0;

                ProductsCarousel.ScrollTo(
                    _currentProductIndex,
                    position: ScrollToPosition.Center,
                    animate: true);

                return true;
            });
    }

    // ADD PRODUCT / VIEW PRODUCT

    private async void OnAddProductClicked(
        object sender,
        EventArgs e)
    {
        if (sender is Button button &&
            button.CommandParameter is Product product)
        {
            await Navigation.PushAsync(
    new ProductDetailsPage(
        product.ProductId,
        product.Name,
        0));
        }
    }

    // CUSTOMER SUPPORT

    private async void OnjTapped(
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
