using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Helper;

using FreshFarm.Database;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

public partial class DeliveryLocationPage : ContentPage
{
    private readonly Conn_Helper _connHelper = new Conn_Helper();

    private double _selectedLatitude;
    private double _selectedLongitude;

    private int _addressRequestId;
    private bool _ignoreNextMapMove;
    private bool _mapReady;
    private bool _isLoadingAddress;

    private string _selectedMapAddress = string.Empty;

    private CancellationTokenSource? _addressCancellation;

    private sealed record GeoSchema(
        string SchemaName,
        string TableName,
        string IdColumn,
        string LatitudeColumn,
        string LongitudeColumn);

    private sealed class GeoColumn
    {
        public string SchemaName { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string ColumnName { get; set; } = string.Empty;
    }

    private sealed class AddressRecord
    {
        public string? DoorNumber { get; set; }
        public string? HouseName { get; set; }
        public string? StreetName { get; set; }
    }

    private sealed class GeoCoordinate
    {
        public decimal Latitude { get; set; }
        public decimal Longitude { get; set; }
    }

    public DeliveryLocationPage(
        double latitude = 0,
        double longitude = 0)
    {
        InitializeComponent();

        if (latitude == 0 && longitude == 0)
        {
            DeliveryAddressData address =
                DeliveryAddressHelper.GetAddress();

            if (address.Latitude != 0 &&
                address.Longitude != 0)
            {
                latitude = address.Latitude;
                longitude = address.Longitude;
            }
        }

        if (latitude == 0 && longitude == 0)
        {
            latitude = 16.5062;
            longitude = 80.6480;
        }

        _selectedLatitude = latitude;
        _selectedLongitude = longitude;

        SelectedAddressLabel.Text = "Detecting address...";
        ConfirmLocationButton.IsEnabled = false;
    }

    // ============================================================
    // GEO-TAGGING TABLE SCHEMA
    // ============================================================

    //private static async Task<GeoSchema> GetGeoSchemaAsync(
    //    SqlConnection connection,
    //    SqlTransaction? transaction = null)
    //{
    //    const string sql = """
    //        SELECT
    //            s.name AS SchemaName,
    //            t.name AS TableName,
    //            c.name AS ColumnName
    //        FROM sys.tables t
    //        INNER JOIN sys.schemas s
    //            ON s.schema_id = t.schema_id
    //        INNER JOIN sys.columns c
    //            ON c.object_id = t.object_id
    //        WHERE t.name IN
    //        (
    //            'Master_GeoTagging',
    //            'Master_Geo_Tagging'
    //        )
    //        ORDER BY
    //            CASE t.name
    //                WHEN 'Master_GeoTagging' THEN 1
    //                WHEN 'Master_Geo_Tagging' THEN 2
    //                ELSE 3
    //            END,
    //            c.column_id;
    //        """;

    //    IEnumerable<GeoColumn> result =
    //        await connection.QueryAsync<GeoColumn>(
    //            sql,
    //            transaction: transaction);

    //    var columns = result
    //        .Select(c => (
    //            Schema: c.SchemaName,
    //            Table: c.TableName,
    //            Column: c.ColumnName))
    //        .ToList();

    //    string[] idNames =
    //    {
    //        "id",
    //        "UserId",
    //        "User_ID",
    //        "UserIdValue"
    //    };

    //    string[] latitudeNames =
    //    {
    //        "Latitude",
    //        "Lat",
    //        "Geo_Latitude",
    //        "GeoLatitude"
    //    };

    //    string[] longitudeNames =
    //    {
    //        "Longitude",
    //        "Lon",
    //        "Lng",
    //        "Geo_Longitude",
    //        "GeoLongitude"
    //    };

    //    foreach (var tableGroup in columns.GroupBy(
    //                 c => new { c.Schema, c.Table }))
    //    {
    //        string? id = FindColumn(tableGroup, idNames);
    //        string? lat = FindColumn(tableGroup, latitudeNames);
    //        string? lon = FindColumn(tableGroup, longitudeNames);

    //        if (id != null && lat != null && lon != null)
    //        {
    //            return new GeoSchema(
    //                tableGroup.Key.Schema,
    //                tableGroup.Key.Table,
    //                id,
    //                lat,
    //                lon);
    //        }
    //    }

    //    throw new InvalidOperationException(
    //        "Could not identify the geo-tagging table and its ID, " +
    //        "latitude, and longitude columns. Check the actual " +
    //        "Master_Geo_Tagging table schema.");
    //}

    private static string? FindColumn(
        IEnumerable<(string Schema, string Table, string Column)> columns,
        string[] candidates)
    {
        foreach (string candidate in candidates)
        {
            var match = columns.FirstOrDefault(
                c => string.Equals(
                    c.Column,
                    candidate,
                    StringComparison.OrdinalIgnoreCase));

            if (match.Column != null)
                return match.Column;
        }

        return null;
    }

    private static string QuoteIdentifier(string identifier)
    {
        return "[" + identifier.Replace("]", "]]") + "]";
    }

    private static string LimitText(string? value, int maxLength)
    {
        value = value?.Trim() ?? string.Empty;

        return value.Length <= maxLength
            ? value
            : value[..maxLength];
    }

    // ============================================================
    // SAVE HOUSE ADDRESS TO dbo.Masters_Address
    // ============================================================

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
            WHERE id = @UserId
        )
        BEGIN
            UPDATE dbo.Masters_Address
            SET DoorNo = @DoorNumber,
                House_Name = @HouseName,
                Street_Name = @StreetName
            WHERE id = @UserId;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.Masters_Address
                (id, DoorNo, House_Name, Street_Name)
            VALUES
                (@UserId, @DoorNumber, @HouseName, @StreetName);
        END;
        """;

        int result = await _connHelper.ExecuteAsync(
            sql,
            new
            {
                UserId = userId,
                DoorNumber = doorNumber,
                HouseName = houseName,
                StreetName = streetName
            });

        System.Diagnostics.Debug.WriteLine(
            $"Address rows affected: {result}");
    }

    // ============================================================
    // SAVE COORDINATES TO GEO-TAGGING TABLE
    // ============================================================

    private async Task SaveLocationToDatabaseAsync(
     string userId,
     decimal latitude,
     decimal longitude)
    {
        const string sql = """
        IF EXISTS
        (
            SELECT 1
            FROM dbo.Master_Geo_Tagging
            WHERE id = @UserId
        )
        BEGIN
            UPDATE dbo.Master_Geo_Tagging
            SET Latitude = @Latitude,
                Longitude = @Longitude
            WHERE id = @UserId;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.Master_Geo_Tagging
                (id, Latitude, Longitude)
            VALUES
                (@UserId, @Latitude, @Longitude);
        END;
        """;

        int result = await _connHelper.ExecuteAsync(
            sql,
            new
            {
                UserId = userId,
                Latitude = latitude,
                Longitude = longitude
            });

        System.Diagnostics.Debug.WriteLine(
            $"Geo-tagging rows affected: {result}");

        System.Diagnostics.Debug.WriteLine(
            $"Saved User ID: {userId}");

        System.Diagnostics.Debug.WriteLine(
            $"Saved Latitude: {latitude}");

        System.Diagnostics.Debug.WriteLine(
            $"Saved Longitude: {longitude}");
    }
    // ============================================================
    // READ HOUSE ADDRESS
    // ============================================================

    private async Task ReadAddressFromDatabaseAsync(
        string userId,
        DeliveryAddressData address)
    {
        const string sql = """
            SELECT TOP (1)
                DoorNo AS DoorNumber,
                House_Name AS HouseName,
                Street_Name AS StreetName
            FROM dbo.Masters_Address
            WHERE id = @UserId
            ORDER BY i_id DESC;
            """;

        AddressRecord? result =
            await _connHelper.QuerySingleOrDefaultAsync<AddressRecord>(
                sql,
                new { UserId = userId });

        if (result == null)
            return;

        address.DoorNumber = result.DoorNumber ?? string.Empty;
        address.HouseName = result.HouseName ?? string.Empty;
        address.StreetName = result.StreetName ?? string.Empty;
    }

    // ============================================================
    // READ COORDINATES
    // ============================================================

    private async Task<(double Latitude, double Longitude)?>
        ReadLocationFromDatabaseAsync(string userId)
    {
        const string schemaSql = """
            SELECT
                s.name AS SchemaName,
                t.name AS TableName,
                c.name AS ColumnName
            FROM sys.tables t
            INNER JOIN sys.schemas s
                ON s.schema_id = t.schema_id
            INNER JOIN sys.columns c
                ON c.object_id = t.object_id
            WHERE t.name IN
            (
                'Master_GeoTagging',
                'Master_Geo_Tagging'
            )
            ORDER BY
                CASE t.name
                    WHEN 'Master_GeoTagging' THEN 1
                    WHEN 'Master_Geo_Tagging' THEN 2
                    ELSE 3
                END,
                c.column_id;
            """;

        IEnumerable<GeoColumn> result =
            await _connHelper.QueryAsync<GeoColumn>(schemaSql);

        var columns = result
            .Select(c => (
                Schema: c.SchemaName,
                Table: c.TableName,
                Column: c.ColumnName))
            .ToList();

        string[] idNames =
        {
            "id",
            "UserId",
            "User_ID",
            "UserIdValue"
        };

        string[] latitudeNames =
        {
            "Latitude",
            "Lat",
            "Geo_Latitude",
            "GeoLatitude"
        };

        string[] longitudeNames =
        {
            "Longitude",
            "Lon",
            "Lng",
            "Geo_Longitude",
            "GeoLongitude"
        };

        foreach (var group in columns.GroupBy(
                     c => new { c.Schema, c.Table }))
        {
            string? id = FindColumn(group, idNames);
            string? lat = FindColumn(group, latitudeNames);
            string? lon = FindColumn(group, longitudeNames);

            if (id == null || lat == null || lon == null)
                continue;

            string table =
                $"{QuoteIdentifier(group.Key.Schema)}." +
                $"{QuoteIdentifier(group.Key.Table)}";

            string sql = $"""
                SELECT TOP (1)
                    {QuoteIdentifier(lat)} AS Latitude,
                    {QuoteIdentifier(lon)} AS Longitude
                FROM {table}
                WHERE {QuoteIdentifier(id)} = @UserId;
                """;

            GeoCoordinate? coordinate =
                await _connHelper.QuerySingleOrDefaultAsync<GeoCoordinate>(
                    sql,
                    new { UserId = userId });

            if (coordinate == null)
                return null;

            double latitude = (double)coordinate.Latitude;
            double longitude = (double)coordinate.Longitude;

            if (latitude < -90 || latitude > 90 ||
                longitude < -180 || longitude > 180)
            {
                return null;
            }

            return (latitude, longitude);
        }

        throw new InvalidOperationException(
            "Could not identify the geo-tagging table and its columns.");
    }

    // ============================================================
    // WEBVIEW EVENTS
    // ============================================================

    private async void OnMapWebViewNavigated(
        object sender,
        WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success)
        {
            SelectedAddressLabel.Text = "Map could not be loaded.";
            _mapReady = false;
        }
    }

    private async void OnMapWebViewNavigating(
        object sender,
        WebNavigatingEventArgs e)
    {
        string url = e.Url ?? string.Empty;

        if (url.StartsWith("maui://mapready"))
        {
            e.Cancel = true;

            if (!_mapReady)
            {
                _mapReady = true;

                await UpdateSelectedLocation(
                    _selectedLatitude,
                    _selectedLongitude);
            }

            return;
        }

        if (url.StartsWith("maui://maperror"))
        {
            e.Cancel = true;
            _mapReady = false;

            SelectedAddressLabel.Text = "Map could not be loaded.";
            ConfirmLocationButton.IsEnabled = false;

            return;
        }

        const string prefix = "maui://manualcenter|";

        if (!url.StartsWith(prefix))
            return;

        e.Cancel = true;

        string[] parts = url[prefix.Length..].Split('|');

        if (parts.Length != 2 ||
            !double.TryParse(
                parts[0],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double latitude) ||
            !double.TryParse(
                parts[1],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double longitude))
        {
            return;
        }

        if (_ignoreNextMapMove)
        {
            _ignoreNextMapMove = false;
            return;
        }

        await HandleMapCenterChanged(latitude, longitude);
    }

    // ============================================================
    // LEAFLET MAP
    // ============================================================

    private void LoadMap()
    {
        string lat = _selectedLatitude.ToString(
            CultureInfo.InvariantCulture);

        string lon = _selectedLongitude.ToString(
            CultureInfo.InvariantCulture);

        string html = $@"
<!DOCTYPE html>
<html>
<head>
<meta name='viewport' content='width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no' />
<link rel='stylesheet' href='https://unpkg.com/leaflet@1.9.4/dist/leaflet.css' />
<script src='https://unpkg.com/leaflet@1.9.4/dist/leaflet.js'></script>
<style>
html, body, #map {{
    width:100%; height:100%; margin:0; padding:0;
}}
body {{ overflow:hidden; }}
#map {{ position:absolute; inset:0; }}
.leaflet-container {{ width:100%; height:100%; background:#ddd; }}
.leaflet-control-attribution {{ font-size:9px; }}
</style>
</head>
<body>
<div id='map'></div>
<script>
window.map = null;

function initializeMap() {{
    try {{
        if (typeof L === 'undefined') {{
            window.location.href = 'maui://maperror|leaflet';
            return;
        }}

        window.map = L.map('map', {{
            zoomControl:true,
            attributionControl:true
        }});

        window.map.setView([{lat}, {lon}], 16);

        L.tileLayer(
            'https://tile.openstreetmap.org/{{z}}/{{x}}/{{y}}.png',
            {{
                maxZoom:19,
                minZoom:2,
                attribution:'&copy; OpenStreetMap contributors'
            }}
        ).addTo(window.map);

        setTimeout(function() {{
            if (window.map) window.map.invalidateSize(true);
        }}, 300);

        setTimeout(function() {{
            if (window.map) window.map.invalidateSize(true);
        }}, 1000);

        var dragging = false;

        window.map.on('dragstart', function() {{
            dragging = true;
        }});

        window.map.on('dragend', function() {{
            if (!dragging) return;
            dragging = false;

            setTimeout(function() {{
                if (!window.map) return;
                var center = window.map.getCenter();

                window.location.href =
                    'maui://manualcenter|' +
                    center.lat.toFixed(7) + '|' +
                    center.lng.toFixed(7);
            }}, 300);
        }});

        window.map.whenReady(function() {{
            window.map.invalidateSize(true);
            window.location.href = 'maui://mapready';
        }});
    }}
    catch (error) {{
        window.location.href = 'maui://maperror|' +
            encodeURIComponent(error.message || error.toString());
    }}
}}

initializeMap();
</script>
</body>
</html>";

        DeliveryMapWebView.Source =
            new HtmlWebViewSource { Html = html };
    }

    private async Task MoveMapToLocation(
        double latitude,
        double longitude)
    {
        if (!_mapReady)
            return;

        string lat = latitude.ToString(
            CultureInfo.InvariantCulture);

        string lon = longitude.ToString(
            CultureInfo.InvariantCulture);

        string javascript = $@"
if (window.map) {{
    window.map.setView([{lat}, {lon}], 16, {{
        animate:true,
        duration:0.8
    }});

    setTimeout(function() {{
        if (window.map) window.map.invalidateSize(true);
    }}, 300);
}}";

        try
        {
            await DeliveryMapWebView.EvaluateJavaScriptAsync(
                javascript);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"MoveMapToLocation error: {ex.Message}");
        }
    }

    // ============================================================
    // ADDRESS DISPLAY
    // ============================================================

    private string FormatAddressForDisplay(string mapAddress)
    {
        DeliveryAddressData address =
            DeliveryAddressHelper.GetAddress();

        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(address.DoorNumber))
            parts.Add(address.DoorNumber.Trim());

        if (!string.IsNullOrWhiteSpace(address.HouseName))
            parts.Add(address.HouseName.Trim());

        if (!string.IsNullOrWhiteSpace(address.StreetName))
            parts.Add(address.StreetName.Trim());

        string houseAddress = string.Join(", ", parts);

        mapAddress = mapAddress?.Trim().TrimStart(',') ?? string.Empty;

        if (string.IsNullOrWhiteSpace(houseAddress))
            return mapAddress;

        if (string.IsNullOrWhiteSpace(mapAddress))
            return houseAddress;

        return $"{houseAddress}, {mapAddress}";
    }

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
            System.Diagnostics.Debug.WriteLine(ex.Message);

            await DisplayAlert(
                "Error",
                "Unable to open the address editor.",
                "OK");
        }
    }

    // ============================================================
    // SEARCH
    // ============================================================

    private async void OnSearchCompleted(
        object sender,
        EventArgs e)
    {
        await SearchLocation();
    }

    private async void OnSearchIconTapped(
        object sender,
        TappedEventArgs e)
    {
        await SearchLocation();
    }

    private async Task SearchLocation()
    {
        string searchText =
            SearchEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(searchText))
            return;

        try
        {
            ConfirmLocationButton.IsEnabled = false;
            SelectedAddressLabel.Text = "Searching...";

            string url =
                "https://nominatim.openstreetmap.org/search" +
                $"?format=json&q={Uri.EscapeDataString(searchText)}" +
                "&limit=1&addressdetails=1";

            using var client = new HttpClient();

            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "MauiAppMVVMDEMO/1.0");

            string response = await client.GetStringAsync(url);

            using JsonDocument json =
                JsonDocument.Parse(response);

            JsonElement root = json.RootElement;

            if (root.GetArrayLength() == 0)
            {
                SelectedAddressLabel.Text = "Location not found.";
                return;
            }

            JsonElement result = root[0];

            if (!double.TryParse(
                    result.GetProperty("lat").GetString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double latitude) ||
                !double.TryParse(
                    result.GetProperty("lon").GetString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double longitude))
            {
                SelectedAddressLabel.Text = "Invalid location.";
                return;
            }

            _selectedLatitude = latitude;
            _selectedLongitude = longitude;

            _ignoreNextMapMove = true;

            await MoveMapToLocation(latitude, longitude);

            await UpdateSelectedLocation(latitude, longitude);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Location search error: {ex.Message}");

            SelectedAddressLabel.Text =
                "Unable to search this location.";

            ConfirmLocationButton.IsEnabled = false;
        }
    }

    // ============================================================
    // CURRENT LOCATION
    // ============================================================

    private async void OnUseCurrentLocationTapped(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            ConfirmLocationButton.IsEnabled = false;

            SelectedAddressLabel.Text =
                "Getting your current location...";

            var location =
                await new Maps_Helper().GetLocation_Info();

            if (!location.ContainsKey("Latitude") ||
                !location.ContainsKey("Longitude"))
            {
                SelectedAddressLabel.Text =
                    "Current location could not be detected.";

                return;
            }

            double latitude =
                Convert.ToDouble(
                    location["Latitude"],
                    CultureInfo.InvariantCulture);

            double longitude =
                Convert.ToDouble(
                    location["Longitude"],
                    CultureInfo.InvariantCulture);

            _selectedLatitude = latitude;
            _selectedLongitude = longitude;

            _ignoreNextMapMove = true;

            await MoveMapToLocation(latitude, longitude);

            await UpdateSelectedLocation(latitude, longitude);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Current location error: {ex.Message}");

            SelectedAddressLabel.Text =
                "Unable to get your current location.";

            ConfirmLocationButton.IsEnabled = false;
        }
    }

    private async Task HandleMapCenterChanged(
        double latitude,
        double longitude)
    {
        _selectedLatitude = latitude;
        _selectedLongitude = longitude;

        await UpdateSelectedLocation(latitude, longitude);
    }

    // ============================================================
    // REVERSE GEOCODING
    // ============================================================

    private async Task UpdateSelectedLocation(
        double latitude,
        double longitude)
    {
        int requestId =
            Interlocked.Increment(ref _addressRequestId);

        _addressCancellation?.Cancel();
        _addressCancellation?.Dispose();

        _addressCancellation =
            new CancellationTokenSource();

        CancellationToken token =
            _addressCancellation.Token;

        try
        {
            _isLoadingAddress = true;

            ConfirmLocationButton.IsEnabled = false;

            SelectedAddressLabel.Text = "Detecting address...";

            SelectedCoordinatesLabel.Text =
                $"{latitude:F6}, {longitude:F6}";

            string address =
                await GetAddress(latitude, longitude, token);

            if (token.IsCancellationRequested ||
                requestId != _addressRequestId)
            {
                return;
            }

            _selectedMapAddress = address;

            SelectedAddressLabel.Text =
                FormatAddressForDisplay(address);

            ConfirmLocationButton.IsEnabled =
                !string.IsNullOrWhiteSpace(address) &&
                address != "Address not found";
        }
        catch (OperationCanceledException)
        {
            // A newer request has replaced this one.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Address detection error: {ex.Message}");

            if (requestId == _addressRequestId)
            {
                SelectedAddressLabel.Text = "Address not found";
                ConfirmLocationButton.IsEnabled = false;
            }
        }
        finally
        {
            if (requestId == _addressRequestId)
                _isLoadingAddress = false;
        }
    }

    private async Task<string> GetAddress(
        double latitude,
        double longitude,
        CancellationToken token)
    {
        try
        {
            using var client = new HttpClient();

            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "MauiAppMVVMDEMO/1.0");

            string url =
                "https://nominatim.openstreetmap.org/reverse" +
                "?format=json" +
                $"&lat={latitude.ToString(CultureInfo.InvariantCulture)}" +
                $"&lon={longitude.ToString(CultureInfo.InvariantCulture)}" +
                "&zoom=18&addressdetails=1";

            using HttpResponseMessage response =
                await client.GetAsync(url, token);

            if (!response.IsSuccessStatusCode)
                return "Address not found";

            string json =
                await response.Content.ReadAsStringAsync(token);

            using JsonDocument document =
                JsonDocument.Parse(json);

            if (!document.RootElement.TryGetProperty(
                    "display_name",
                    out JsonElement displayName))
            {
                return "Address not found";
            }

            return displayName.GetString() ?? "Address not found";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Reverse geocoding error: {ex.Message}");

            return "Address not found";
        }
    }

    // ============================================================
    // CONFIRM: SAVE BOTH TABLES IN ONE TRANSACTION
    // ============================================================

    private async void OnConfirmLocationClicked(
        object sender,
        EventArgs e)
    {
        if (!_mapReady)
            return;

        if (_selectedLatitude == 0 &&
            _selectedLongitude == 0)
        {
            await DisplayAlert(
                "Location",
                "Please select a valid location.",
                "OK");

            return;
        }

        string addressText =
            _selectedMapAddress.Trim();

        if (string.IsNullOrWhiteSpace(addressText) ||
            addressText == "Detecting address..." ||
            addressText == "Address not found")
        {
            await DisplayAlert(
                "Location",
                "Please wait until the address is detected.",
                "OK");

            return;
        }

        string userId = Preferences.Get(
            "CredentialId",
            string.Empty);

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
            ConfirmLocationButton.IsEnabled = false;

            DeliveryAddressData address =
                DeliveryAddressHelper.GetAddress();

            // SAVE ADDRESS

            await SaveAddressToDatabaseAsync(
                userId,
                address.DoorNumber ?? string.Empty,
                address.HouseName ?? string.Empty,
                address.StreetName ?? string.Empty);

            // SAVE GEO-TAGGING COORDINATES

            await SaveLocationToDatabaseAsync(
                userId,
                Convert.ToDecimal(_selectedLatitude),
                Convert.ToDecimal(_selectedLongitude));

            address.FullAddress = addressText;
            address.Latitude = _selectedLatitude;
            address.Longitude = _selectedLongitude;

            bool saved =
                DeliveryAddressHelper.SaveAddress(address);

            if (!saved)
            {
                await DisplayAlert(
                    "Warning",
                    "The database was updated, but local address storage failed.",
                    "OK");

                return;
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Delivery location save error: {ex}");

            await DisplayAlert(
                "Database Error",
                "Unable to save your delivery location.\n\n" +
                ex.Message,
                "OK");
        }
        finally
        {
            ConfirmLocationButton.IsEnabled =
                _mapReady &&
                !string.IsNullOrWhiteSpace(_selectedMapAddress) &&
                _selectedMapAddress != "Address not found" &&
                _selectedMapAddress != "Detecting address...";
        }
    }

    // ============================================================
    // PAGE LOAD
    // ============================================================

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        DeliveryAddressData savedAddress =
            DeliveryAddressHelper.GetAddress();

        string userId = Preferences.Get(
            "CredentialId",
            string.Empty);

        if (!string.IsNullOrWhiteSpace(userId))
        {
            try
            {
                await ReadAddressFromDatabaseAsync(
                    userId,
                    savedAddress);

                var coordinates =
                    await ReadLocationFromDatabaseAsync(userId);

                if (coordinates.HasValue)
                {
                    _selectedLatitude =
                        coordinates.Value.Latitude;

                    _selectedLongitude =
                        coordinates.Value.Longitude;
                }

                DeliveryAddressHelper.SaveAddress(savedAddress);
            }
            catch (Exception ex)
            {
                // Keep local values if database access fails.
                System.Diagnostics.Debug.WriteLine(
                    $"Delivery data read error: {ex}");
            }
        }

        if (!string.IsNullOrWhiteSpace(savedAddress.FullAddress))
        {
            _selectedMapAddress =
                savedAddress.FullAddress.Trim();

            SelectedAddressLabel.Text =
                FormatAddressForDisplay(_selectedMapAddress);
        }

        SelectedCoordinatesLabel.Text =
            $"{_selectedLatitude:F6}, {_selectedLongitude:F6}";

        if (!_mapReady)
        {
            LoadMap();
        }
        else
        {
            await MoveMapToLocation(
                _selectedLatitude,
                _selectedLongitude);
        }
    }

    protected override void OnDisappearing()
    {
        _addressCancellation?.Cancel();
        _addressCancellation?.Dispose();
        _addressCancellation = null;

        base.OnDisappearing();
    }
}