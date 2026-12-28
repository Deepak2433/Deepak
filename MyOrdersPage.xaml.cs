using FreshFarm.Database;
using System.IO;
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Pages.AccountPages;
using MauiAppMVVMDEMO.Pages.Common;
using MauiAppMVVMDEMO.Pages.ProductPages;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls.Shapes;
using System.Text.Json;

namespace MauiAppMVVMDEMO.Pages;

public partial class MyOrdersPage : ContentPage
{
    // =========================================================
    // DATE VARIABLES
    // =========================================================

    private DateTime selectedMonth;

    private DateTime selectedDate;

    private DateTime currentMonth =
        DeliveryHelper.GetIndiaToday();


    // =========================================================
    // PERFORMANCE CACHE
    //
    // These caches contain only the dates that currently have
    // orders. They do NOT change delivery functionality.
    // =========================================================

    private HashSet<DateTime> _deliveryOrderDates = new();

    private HashSet<DateTime> _deliveredOrderDates = new();

    // =========================================================
    // SQL CONNECTION
    // =========================================================

    private readonly Conn_Helper _connHelper = new();


    // =========================================================
    // PRODUCTS LOADED FROM SQL SERVER
    // =========================================================

    private List<OrderProductRow> _cachedOrderProducts = new();


    // =========================================================
    // CONTINUOUS DATE RANGE
    // =========================================================

    private DateTime dateRangeStart;

    private DateTime dateRangeEnd;


    // =========================================================
    // DATE RANGE SETTINGS
    // =========================================================

    private const int InitialPastDays = 30;

    private const int InitialFutureDays = 180;

    private const int PastExpansionDays = 30;

    private const int FutureExpansionDays = 180;


    // =========================================================
    // PREVENT MULTIPLE RANGE EXPANSIONS
    // =========================================================

    private bool isExpandingDates;


    // =========================================================
    // PAGE LOADING CONTROL
    // =========================================================

    private bool _isPageLoaded;

    private bool _isRefreshing;


    // =========================================================
    // CACHED DELIVERY DATA
    //
    // We load JSON once instead of repeatedly parsing it
    // for every date.
    // =========================================================

    private List<DeliveryData> _cachedDeliveries =
        new();

    private List<DeliveryData> _cachedDeliveredOrders =
        new();


    // =========================================================
    // CACHED PRODUCTS
    //
    // Prevents product_json from being deserialized again
    // for every product card.
    // =========================================================

    private List<Product> _cachedProducts =
        new();


    // =========================================================
    // CONSTRUCTOR
    // =========================================================

    public MyOrdersPage()
    {
        InitializeComponent();

      
        InitializeDateState();
    }


    // =========================================================
    // PRODUCT DATA LOADED FROM SQL SERVER
    // =========================================================

    private class OrderProductRow
    {
        public string ProductId { get; set; } = "";

        public string ProductName { get; set; } = "";

        public string UnitName { get; set; } = "";

        public string UnitSymbol { get; set; } = "";

        public byte[]? ImageData { get; set; }
    }

    // =========================================================
    // INITIAL DATE STATE
    // =========================================================

    private void InitializeDateState()
    {
        try
        {
            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;


            // =================================================
            // IMPORTANT:
            //
            // FIRST OPEN MUST ALWAYS START FROM THE MINIMUM
            // EDITABLE DELIVERY DATE.
            // =================================================

            if (selectedDate == default ||
                selectedDate.Date < minimumDate.Date)
            {
                selectedDate =
                    minimumDate;
            }


            selectedMonth =
                new DateTime(
                    selectedDate.Year,
                    selectedDate.Month,
                    1);


            monthlabel.Text =
                selectedMonth.ToString(
                    "MMMM yyyy");


            CreateInitialDateRange(
                minimumDate);


            LoadDates();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"InitializeDateState Error: {ex}");
        }
    }




    // =========================================================
    // BUILD ORDER DATE CACHE
    //
    // Reads delivery_json and delivered_json only once.
    //
    // IMPORTANT:
    // This does NOT modify either JSON.
    // It only creates quick date lookups for the UI.
    // =========================================================

    // =========================================================
    // BUILD ORDER DATE CACHE FROM SQL DATA
    // =========================================================

    private void BuildOrderDateCache()
    {
        try
        {
            _deliveryOrderDates.Clear();
            _deliveredOrderDates.Clear();


            foreach (DeliveryData delivery in _cachedDeliveries)
            {
                if (delivery.Quantity <= 0)
                    continue;

                if (DateTime.TryParse(
                    delivery.DeliveryDate,
                    out DateTime deliveryDate))
                {
                    _deliveryOrderDates.Add(deliveryDate.Date);
                }
            }


            foreach (DeliveryData delivery in _cachedDeliveredOrders)
            {
                if (delivery.Quantity <= 0)
                    continue;

                if (DateTime.TryParse(
                    delivery.DeliveryDate,
                    out DateTime deliveryDate))
                {
                    _deliveredOrderDates.Add(deliveryDate.Date);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"BuildOrderDateCache Error: {ex}");
        }
    }


    // =========================================================
    // PAGE APPEARING
    //
    // IMPORTANT PERFORMANCE FIX:
    //
    // Heavy delivery processing is executed in the background.
    //
    // UI work remains on the MAUI UI thread.
    //
    // NO DELIVERY FUNCTIONALITY IS CHANGED.
    // =========================================================



    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isRefreshing)
            return;

        _isRefreshing = true;

        try
        {
            // 1. Handle expired pauses
            PauseHelper.TryAutoResume();

            // 2. FIRST load existing delivery records from SQL
            await ReloadDataCachesAsync();

            // 3. Set the minimum editable delivery date
            DateTime minimumDate =
                DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

            if (selectedDate == default ||
                selectedDate.Date < minimumDate)
            {
                selectedDate = minimumDate;
            }

            selectedMonth = new DateTime(
                selectedDate.Year,
                selectedDate.Month,
                1);

            monthlabel.Text = selectedMonth.ToString("MMMM yyyy");

            EnsureSelectedDateInsideRange();

            // 4. Display existing SQL deliveries immediately
            LoadDates();
            LoadDeliveries();

            await ScrollToSelectedDateAsync();

            _isPageLoaded = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"MyOrders OnAppearing Error: {ex}");
        }
        finally
        {
            _isRefreshing = false;
        }

        // 5. Generate future deliveries separately.
        // Existing orders are already displayed.
        _ = GenerateDeliveriesAndRefreshAsync();
    }



    private async Task GenerateDeliveriesAndRefreshAsync()
    {
        try
        {
            // Generate delivery records in SQL
            await DeliveryHelper.EnsureAllDailyDeliveriesAsync();

            // Move completed deliveries
            await DeliveredHelper.MoveCompletedDeliveriesAsync();

            // Refresh the page after generation
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await ReloadDataCachesAsync();

                EnsureSelectedDateInsideRange();

                LoadDates();

                LoadDeliveries();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GenerateDeliveriesAndRefreshAsync Error: {ex}");
        }
    }




    // =========================================================
    // PAGE DISAPPEARING
    // =========================================================

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
    }


    // =========================================================
    // REFRESH AFTER PAUSE / RESUME
    // =========================================================

    // =========================================================
    // REFRESH AFTER PAUSE / RESUME
    // =========================================================


    // =========================================================
    // LOAD PRODUCT NAME, UNIT AND IMAGE FROM SQL SERVER
    // =========================================================

    // =========================================================
    // LOAD PRODUCT NAME, UNIT AND IMAGE FROM SQL SERVER
    // =========================================================

    private async Task LoadProductsFromDatabaseAsync()
    {
        try
        {
            const string sql = """
            SELECT
                P.ProductId,
                P.ProductName,
                PU.UnitName,
                PU.UnitSymbol,
                IDATA.ImageData
            FROM dbo.Products AS P
            LEFT JOIN dbo.ProductUnits AS PU
                ON PU.UnitId = P.UnitId
            OUTER APPLY
            (
                SELECT TOP 1
                    MI.ImageId
                FROM dbo.Masters_Images AS MI
                WHERE MI.Id = P.ProductId
                ORDER BY
                    CASE
                        WHEN MI.IsPrimary = 1 THEN 0
                        ELSE 1
                    END,
                    MI.I_Id DESC
            ) AS MI
            LEFT JOIN dbo.APP_ImageData AS IDATA
                ON IDATA.ImageId = MI.ImageId
            ORDER BY P.ProductName;
            """;

            _cachedOrderProducts =
                (await _connHelper.QueryAsync<OrderProductRow>(sql))
                .ToList();

            foreach (OrderProductRow product in _cachedOrderProducts)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SQL PRODUCT: {product.ProductName}, " +
                    $"IMAGE BYTES: {product.ImageData?.Length ?? 0}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadProductsFromDatabaseAsync Error: {ex}");

            _cachedOrderProducts = new List<OrderProductRow>();

            throw;
        }
    }


    private async Task RefreshAfterPauseResumeAsync()
    {
        try
        {
            // =============================================
            // AUTO RESUME EXPIRED PAUSES
            // =============================================

            PauseHelper.TryAutoResume();

            // =============================================
            // GENERATE DELIVERY ORDERS IN SQL SERVER
            // =============================================

            await DeliveryHelper.EnsureAllDailyDeliveriesAsync();

            // =============================================
            // MOVE COMPLETED DELIVERIES
            // =============================================

            await DeliveredHelper.MoveCompletedDeliveriesAsync();

            // =============================================
            // GET MINIMUM EDITABLE DATE
            // =============================================

            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;

            if (selectedDate == default ||
                selectedDate.Date < minimumDate)
            {
                selectedDate = minimumDate;
            }

            selectedMonth = new DateTime(
                selectedDate.Year,
                selectedDate.Month,
                1);

            monthlabel.Text =
                selectedMonth.ToString("MMMM yyyy");

            CreateInitialDateRange(minimumDate);

            // =============================================
            // RELOAD SQL DATA
            // =============================================

            await ReloadDataCachesAsync();

            EnsureSelectedDateInsideRange();

            LoadDates();

            LoadDeliveries();

            await Task.Delay(50);

            await ScrollToSelectedDateAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"RefreshAfterPauseResumeAsync Error: {ex}");
        }
    }



    // =========================================================
    // RELOAD DATA CACHES
    // =========================================================

    // =========================================================
    // RELOAD DATA CACHES FROM SQL SERVER
    // =========================================================

    private async Task ReloadDataCachesAsync()
{
    try
    {

            System.Diagnostics.Debug.WriteLine(
    "MY ORDERS: ReloadDataCachesAsync STARTED");
        // =============================================
        // LOAD ALL DELIVERY ORDERS FROM SQL
        // =============================================

        

            System.Diagnostics.Debug.WriteLine(
            "MY ORDERS: ReloadDataCachesAsync STARTED");

            string credentialId =
                Preferences.Get("CredentialId", string.Empty);

            System.Diagnostics.Debug.WriteLine(
                $"MY ORDERS: CREDENTIAL ID = [{credentialId}]");

            List<DeliveryData> allDeliveries =
                await DeliveryHelper.GetDeliveriesFromSqlAsync();

            System.Diagnostics.Debug.WriteLine(
    "MY ORDERS: ReloadDataCachesAsync STARTED");

       

            System.Diagnostics.Debug.WriteLine(
                $"MY ORDERS: CREDENTIAL ID = [{credentialId}]");


            System.Diagnostics.Debug.WriteLine(
                $"MY ORDERS: SQL ROW COUNT = {allDeliveries.Count}");

            foreach (DeliveryData delivery in allDeliveries)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SQL DELIVERY: Product={delivery.ProductName}, " +
                    $"Date={delivery.DeliveryDate}, " +
                    $"Quantity={delivery.Quantity}, " +
                    $"Status={delivery.Status}");
            }

            System.Diagnostics.Debug.WriteLine(
                $"MY ORDERS: SQL ROW COUNT = {allDeliveries.Count}");

            foreach (DeliveryData delivery in allDeliveries)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SQL DELIVERY: Product={delivery.ProductName}, " +
                    $"Date={delivery.DeliveryDate}, " +
                    $"Quantity={delivery.Quantity}, " +
                    $"Status={delivery.Status}");
            }




            // =============================================
            // PENDING / SKIPPED DELIVERY RECORDS
            // =============================================

            _cachedDeliveries =
            allDeliveries
                .Where(d =>
                    !string.Equals(
                        d.Status,
                        "Delivered",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();


        // =============================================
        // COMPLETED DELIVERY RECORDS
        // =============================================

        _cachedDeliveredOrders =
            allDeliveries
                .Where(d =>
                    string.Equals(
                        d.Status,
                        "Delivered",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Product details are loaded separately.
            // A product query failure must not prevent delivery display.

            try
            {
                await LoadProductsFromDatabaseAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Product loading failed: {ex}");
            }

            // Existing price source for now
            _cachedProducts = GetProducts();

            // Build calendar date cache from delivery records
            BuildOrderDateCache();

        }
    catch (Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(
            $"ReloadDataCachesAsync Error: {ex}");

        throw;
    }
}



    // =========================================================
    // REFRESH VIEW
    // =========================================================


    private async void PageRefreshView_Refreshing(
        object sender,
        EventArgs e)
    {
        try
        {
            if (_isRefreshing)
                return;

            _isRefreshing = true;

            await Task.Yield();

            // =============================================
            // AUTO RESUME EXPIRED PAUSES
            // =============================================

            PauseHelper.TryAutoResume();

            // =============================================
            // GENERATE SQL DELIVERY ORDERS
            // =============================================

            await DeliveryHelper.EnsureAllDailyDeliveriesAsync();

            // =============================================
            // MOVE COMPLETED DELIVERIES
            // =============================================

            await DeliveredHelper.MoveCompletedDeliveriesAsync();

            // =============================================
            // RELOAD SQL DATA
            // =============================================

            await ReloadDataCachesAsync();

            EnsureSelectedDateInsideRange();

            LoadDates();

            LoadDeliveries();

            await ScrollToSelectedDateAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"MyOrders Refresh Error: {ex}");
        }
        finally
        {
            _isRefreshing = false;

            if (PageRefreshView != null)
            {
                PageRefreshView.IsRefreshing = false;
            }
        }
    }



    // =========================================================
    // PAUSE DELIVERIES
    // =========================================================

    private async void PauseDeliveries_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PushAsync(
            new PauseDeliveriesPage());
    }


    // =========================================================
    // DATE SCROLL
    // =========================================================

    private void DatesScrollView_Scrolled(
        object sender,
        ScrolledEventArgs e)
    {
        try
        {
            double scrollX =
                e.ScrollX;


            double contentWidth =
                DatesScrollView.ContentSize.Width;


            double viewportWidth =
                DatesScrollView.Width;


            if (contentWidth <= 0 ||
                viewportWidth <= 0)
            {
                return;
            }


            double maximumScrollX =
                Math.Max(
                    0,
                    contentWidth - viewportWidth);


            const double edgeTolerance = 5;


            if (scrollX <= edgeTolerance)
            {
                // Intentionally left empty.
            }


            if (scrollX >=
                maximumScrollX - edgeTolerance)
            {
                // Intentionally left empty.
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"DatesScrollView_Scrolled Error: {ex}");
        }
    }


    // =========================================================
    // INITIAL DATE RANGE
    // =========================================================

    private void CreateInitialDateRange(
        DateTime minimumDate)
    {
        dateRangeStart =
            minimumDate
                .Date
                .AddDays(-InitialPastDays);


        dateRangeEnd =
            minimumDate
                .Date
                .AddDays(InitialFutureDays);
    }


    // =========================================================
    // ENSURE SELECTED DATE IS INSIDE RANGE
    // =========================================================

    private void EnsureSelectedDateInsideRange()
    {
        try
        {
            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;


            if (dateRangeStart == default ||
                dateRangeEnd == default)
            {
                CreateInitialDateRange(
                    minimumDate);
            }


            if (selectedDate.Date <
                dateRangeStart.Date)
            {
                dateRangeStart =
                    selectedDate.Date
                        .AddDays(-InitialPastDays);
            }


            if (selectedDate.Date >
                dateRangeEnd.Date)
            {
                dateRangeEnd =
                    selectedDate.Date
                        .AddDays(InitialFutureDays);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"EnsureSelectedDateInsideRange Error: {ex}");
        }
    }


    // =========================================================
    // EXPAND FUTURE DATES
    // =========================================================

    private async Task ExpandFutureDates()
    {
        try
        {
            if (isExpandingDates)
            {
                return;
            }


            isExpandingDates = true;


            DateTime oldEnd =
                dateRangeEnd;


            DateTime newEnd =
                dateRangeEnd
                    .AddDays(FutureExpansionDays);


            dateRangeEnd =
                newEnd;


            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                for (
                    DateTime date =
                        oldEnd.AddDays(1);
                    date <= newEnd;
                    date = date.AddDays(1))
                {
                    Border dateBorder =
                        CreateDateBorder(
                            date,
                            _cachedDeliveries,
                            _cachedDeliveredOrders);


                    dateLayout.Children.Add(
                        dateBorder);
                }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"ExpandFutureDates Error: {ex}");
        }
        finally
        {
            isExpandingDates = false;
        }
    }


    // =========================================================
    // EXPAND PAST DATES
    // =========================================================

    private async Task ExpandPastDates()
    {
        try
        {
            if (isExpandingDates)
            {
                return;
            }


            isExpandingDates = true;


            DateTime oldStart =
                dateRangeStart;


            DateTime newStart =
                dateRangeStart
                    .AddDays(-PastExpansionDays);


            double oldScrollX =
                DatesScrollView.ScrollX;


            List<Border> newDateBorders =
                new();


            for (
                DateTime date =
                    newStart;
                date < oldStart;
                date = date.AddDays(1))
            {
                Border dateBorder =
                    CreateDateBorder(
                        date,
                        _cachedDeliveries,
                        _cachedDeliveredOrders);


                newDateBorders.Add(
                    dateBorder);
            }


            dateRangeStart =
                newStart;


            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                int insertIndex = 0;


                foreach (
                    Border border
                    in newDateBorders)
                {
                    dateLayout.Children.Insert(
                        insertIndex,
                        border);

                    insertIndex++;
                }
            });


            double addedWidth =
                PastExpansionDays * 45;


            await Task.Delay(30);


            await DatesScrollView.ScrollToAsync(
                oldScrollX + addedWidth,
                0,
                false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"ExpandPastDates Error: {ex}");
        }
        finally
        {
            isExpandingDates = false;
        }
    }


    // =========================================================
    // LOAD ALL ORDERS
    // =========================================================


    private void LoadDeliveries()
    {
        try
        {
            deliveryProductsLayout.Children.Clear();

            decimal orderTotal = 0;

            // =============================================
            // DEBUG: CHECK ALL CACHED DELIVERY RECORDS
            // =============================================

            System.Diagnostics.Debug.WriteLine(
                $"TOTAL PENDING CACHE: {_cachedDeliveries.Count}");

            System.Diagnostics.Debug.WriteLine(
                $"TOTAL DELIVERED CACHE: {_cachedDeliveredOrders.Count}");

            System.Diagnostics.Debug.WriteLine(
                $"SELECTED DATE: {selectedDate:yyyy-MM-dd}");

            foreach (DeliveryData item in _cachedDeliveries)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"PENDING CACHE: Product={item.ProductName}, " +
                    $"Date=[{item.DeliveryDate}], " +
                    $"Quantity={item.Quantity}, " +
                    $"Status={item.Status}");
            }

            // =============================================
            // FILTER PENDING DELIVERIES
            // =============================================

            List<DeliveryData> selectedDeliveries =
                _cachedDeliveries
                    .Where(d =>
                        d.Quantity > 0 &&
                        DateTime.TryParse(
                            d.DeliveryDate,
                            out DateTime deliveryDate) &&
                        deliveryDate.Date == selectedDate.Date)
                    .ToList();

            // =============================================
            // FILTER DELIVERED ORDERS
            // =============================================

            List<DeliveryData> selectedDeliveredOrders =
                _cachedDeliveredOrders
                    .Where(d =>
                        d.Quantity > 0 &&
                        DateTime.TryParse(
                            d.DeliveryDate,
                            out DateTime deliveryDate) &&
                        deliveryDate.Date == selectedDate.Date)
                    .ToList();

            System.Diagnostics.Debug.WriteLine(
                $"MATCHING PENDING: {selectedDeliveries.Count}");

            System.Diagnostics.Debug.WriteLine(
                $"MATCHING DELIVERED: {selectedDeliveredOrders.Count}");

            // =============================================
            // NO ORDERS
            // =============================================

            if (selectedDeliveries.Count == 0 &&
                selectedDeliveredOrders.Count == 0)
            {
                Border noOrdersBorder = new Border
                {
                    Margin = new Thickness(20, 20, 20, 0),
                    Padding = new Thickness(20),
                    BackgroundColor = Color.FromArgb("#E5E5E5"),
                    Stroke = Colors.Transparent,
                    StrokeShape = new RoundRectangle
                    {
                        CornerRadius = new CornerRadius(12)
                    },
                    Content = new Label
                    {
                        Text = "No Orders",
                        FontSize = 18,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = Color.FromArgb("#666666"),
                        HorizontalOptions = LayoutOptions.Center,
                        VerticalOptions = LayoutOptions.Center,
                        HorizontalTextAlignment = TextAlignment.Center
                    }
                };

                deliveryProductsLayout.Children.Add(noOrdersBorder);

                orderTotalLabel.Text = "₹0";
                NoCheckoutRequiredLayout.IsVisible = false;

                return;
            }

            NoCheckoutRequiredLayout.IsVisible =
                selectedDeliveries.Count > 0;

            // =============================================
            // DISPLAY PENDING DELIVERIES
            // =============================================

            foreach (DeliveryData delivery in selectedDeliveries)
            {
                View card = CreateDeliveryCard(delivery);

                deliveryProductsLayout.Children.Add(card);

                decimal productPrice =
                    GetProductPrice(delivery.ProductName);

                orderTotal += productPrice * delivery.Quantity;
            }

            // =============================================
            // DISPLAY DELIVERED ORDERS
            // =============================================

            foreach (DeliveryData delivery in selectedDeliveredOrders)
            {
                View card = CreateDeliveredDeliveryCard(delivery);

                deliveryProductsLayout.Children.Add(card);

                decimal productPrice =
                    GetProductPrice(delivery.ProductName);

                orderTotal += productPrice * delivery.Quantity;
            }

            orderTotalLabel.Text = $"₹{orderTotal:0.##}";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadDeliveries Error: {ex}");

            orderTotalLabel.Text = "₹0";
        }
    }



    // =========================================================
    // GET DELIVERY JSON
    // =========================================================

    private List<DeliveryData> GetDeliveryOrders()
    {
        try
        {
            string json =
                App_Dummy_Prop.delivery_json;


            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<DeliveryData>();
            }


            return JsonSerializer.Deserialize<
                List<DeliveryData>>(
                    json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    })
                ?? new List<DeliveryData>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetDeliveryOrders Error: {ex}");

            return new List<DeliveryData>();
        }
    }


    // =========================================================
    // GET PRODUCTS
    // =========================================================

    private List<Product> GetProducts()
    {
        try
        {
            string json =
                App_Dummy_Prop.product_json;


            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<Product>();
            }


            return JsonSerializer.Deserialize<
                List<Product>>(
                    json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    })
                ?? new List<Product>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetProducts Error: {ex}");

            return new List<Product>();
        }
    }


    // =========================================================
    // CREATE DELIVERED DELIVERY CARD
    // =========================================================

    private View CreateDeliveredDeliveryCard(
        DeliveryData delivery)
    {
        string productImageSource =
            GetProductImage(
                delivery.ProductName);


        Image productImage =
     new Image
     {
         Source = GetProductImageSource(
             delivery.ProductName),

         WidthRequest = 90,
         HeightRequest = 90,
         Aspect = Aspect.AspectFit
     };

        Label productName =
            new Label
            {
                Text =
                    delivery.ProductName,

                FontSize = 20,

                FontAttributes =
                    FontAttributes.Bold
            };


        string productUnitText =
            GetProductUnit(
                delivery.ProductName);


        Label productUnit =
            new Label
            {
                Text =
                    productUnitText,

                FontSize = 15,

                TextColor =
                    Colors.Gray
            };


        Label deliveryDate =
            new Label
            {
                Text =
                    $"Delivered : " +
                    $"{FormatDeliveryDate(
                        delivery.DeliveryDate)}",

                FontSize = 15,

                TextColor =
                    Colors.Gray
            };


        Label statusLabel =
            new Label
            {
                Text = "Delivered",

                FontSize = 15,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Colors.Green
            };


        Label quantityLabel =
            new Label
            {
                Text =
                    delivery.Quantity.ToString(),

                FontSize = 18,

                TextColor =
                    Color.FromArgb("#888888"),

                VerticalOptions =
                    LayoutOptions.Center
            };


        Button minusButton =
            new Button
            {
                Text = "-",

                WidthRequest = 35,

                HeightRequest = 35,

                BackgroundColor =
                    Color.FromArgb("#D3D3D3"),

                TextColor =
                    Color.FromArgb("#888888"),

                IsEnabled = false
            };


        Button plusButton =
            new Button
            {
                Text = "+",

                WidthRequest = 35,

                HeightRequest = 35,

                BackgroundColor =
                    Color.FromArgb("#D3D3D3"),

                TextColor =
                    Color.FromArgb("#888888"),

                IsEnabled = false
            };


        HorizontalStackLayout quantityLayout =
            new HorizontalStackLayout
            {
                HorizontalOptions =
                    LayoutOptions.Start,

                Spacing = 10,

                VerticalOptions =
                    LayoutOptions.Center
            };


        quantityLayout.Children.Add(
            minusButton);

        quantityLayout.Children.Add(
            quantityLabel);

        quantityLayout.Children.Add(
            plusButton);


        Button refundReplacementButton =
            new Button
            {
                Text = "Refund/Replacement",

                BackgroundColor =
                    Colors.Black,

                TextColor =
                    Colors.White,

                FontSize = 14,

                FontAttributes =
                    FontAttributes.Bold,

                CornerRadius = 8,

                Padding =
                    new Thickness(15, 8),

                HorizontalOptions =
                    LayoutOptions.Start
            };


        refundReplacementButton.Clicked +=
            async (sender, e) =>
            {
                try
                {
                    string orderId =
                        delivery.OrderId ?? string.Empty;


                    await Navigation.PushAsync(
                        new RefundReplacementPage(
                            delivery.ProductName,
                            productUnitText,
                            delivery.Quantity,
                            orderId,
                            productImageSource));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"RefundReplacement Navigation Error: {ex}");
                }
            };


        VerticalStackLayout productDetails =
            new VerticalStackLayout
            {
                Spacing = 8
            };


        productDetails.Children.Add(
            productName);

        productDetails.Children.Add(
            productUnit);

        productDetails.Children.Add(
            deliveryDate);

        productDetails.Children.Add(
            quantityLayout);

        productDetails.Children.Add(
            statusLabel);

        productDetails.Children.Add(
            refundReplacementButton);


        Grid grid =
            new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition
                    {
                        Width = 100
                    },

                    new ColumnDefinition
                    {
                        Width =
                            GridLength.Star
                    }
                }
            };


        grid.Add(
            productImage,
            0,
            0);

        grid.Add(
            productDetails,
            1,
            0);


        Border card =
            new Border
            {
                Margin =
                    new Thickness(
                        20,
                        20,
                        20,
                        0),

                Padding = 15,

                BackgroundColor =
                    Colors.White,

                Stroke =
                    Color.FromArgb("#E0E0E0"),

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(15)
                    },

                Content =
                    grid
            };


        return card;
    }


    // =========================================================
    // MOVE TO NEXT DELIVERY DATE
    // =========================================================

    private void MoveToNextDeliveryDate()
    {
        try
        {
            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;


            if (selectedDate == default)
            {
                selectedDate =
                    minimumDate;
            }
            else if (selectedDate < minimumDate)
            {
                selectedDate =
                    minimumDate;
            }


            selectedMonth =
                new DateTime(
                    selectedDate.Year,
                    selectedDate.Month,
                    1);


            monthlabel.Text =
                selectedMonth.ToString(
                    "MMMM yyyy");


            CreateInitialDateRange(
                minimumDate);


            LoadDates();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"MoveToNextDeliveryDate Error: {ex}");
        }
    }


    // =========================================================
    // LOAD MONTH
    // =========================================================

    private async void LoadMonth()
    {
        try
        {
            monthlabel.Text =
                selectedMonth.ToString(
                    "MMMM yyyy");


            EnsureSelectedDateInsideRange();


            LoadDates();


            LoadDeliveries();


            await ScrollToSelectedDateAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadMonth Error: {ex}");
        }
    }


    // =========================================================
    // LOAD DATES
    // =========================================================

    private void LoadDates()
    {
        try
        {
            dateLayout.Children.Clear();

            int daysInMonth =
                DateTime.DaysInMonth(
                    selectedMonth.Year,
                    selectedMonth.Month);

            for (int day = 1; day <= daysInMonth; day++)
            {
                DateTime currentDate =
                    new DateTime(
                        selectedMonth.Year,
                        selectedMonth.Month,
                        day);

                Border dateBorder =
                    CreateDateBorder(
                        currentDate,
                        _cachedDeliveries,
                        _cachedDeliveredOrders);

                dateLayout.Children.Add(dateBorder);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadDates Error: {ex}");
        }
    }


    private async Task ScrollToSelectedDateAsync()
    {
        try
        {
            if (DatesScrollView == null ||
                dateLayout == null)
            {
                return;
            }

            DateTime targetDate =
                selectedDate.Date;

            await MainThread.InvokeOnMainThreadAsync(
                async () =>
                {
                    // Give Android time to finish measuring the
                    // newly-created date strip.
                    await Task.Delay(100);

                    int targetIndex = -1;

                    for (int i = 0;
                         i < dateLayout.Children.Count;
                         i++)
                    {
                        if (dateLayout.Children[i]
                            is Border border &&
                            border.BindingContext is DateTime date &&
                            date.Date == targetDate)
                        {
                            targetIndex = i;
                            break;
                        }
                    }

                    if (targetIndex < 0)
                    {
                        return;
                    }

                    // Each date Border is 40 wide.
                    // Spacing comes from the XAML StackLayout.
                    double itemWidth = 40;

                    double spacing = 5;

                    double targetX =
                        targetIndex *
                        (itemWidth + spacing);

                    double viewportWidth =
                        DatesScrollView.Width;

                    double contentWidth =
                        dateLayout.Width;

                    if (contentWidth <= 0)
                    {
                        contentWidth =
                            dateLayout.Children.Count *
                            (itemWidth + spacing);
                    }

                    // Put selected date approximately in the
                    // center of the visible strip.
                    targetX -=
                        Math.Max(
                            0,
                            (viewportWidth - itemWidth) / 2);

                    double maximumX =
                        Math.Max(
                            0,
                            contentWidth - viewportWidth);

                    targetX =
                        Math.Max(
                            0,
                            Math.Min(
                                targetX,
                                maximumX));

                    await DatesScrollView.ScrollToAsync(
                        targetX,
                        0,
                        false);
                });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"ScrollToSelectedDateAsync Error: {ex}");
        }
    }

    private async void DateSelected(DateTime date)
    {
        try
        {
            // -----------------------------------------------------
            // 1. KEEP EXACT DATE USER TAPPED
            // -----------------------------------------------------

            selectedDate =
                date.Date;


            // -----------------------------------------------------
            // 2. CHANGE MONTH ONLY IF REQUIRED
            // -----------------------------------------------------

            selectedMonth =
                new DateTime(
                    selectedDate.Year,
                    selectedDate.Month,
                    1);


            // -----------------------------------------------------
            // 3. UPDATE MONTH LABEL
            // -----------------------------------------------------

            monthlabel.Text =
                selectedMonth.ToString(
                    "MMMM yyyy");


            // -----------------------------------------------------
            // 4. REBUILD DATE STRIP
            //
            // selectedDate is NOT changed by LoadDates().
            // -----------------------------------------------------

            LoadDates();


            // -----------------------------------------------------
            // 5. LOAD ORDERS FOR THE DATE USER SELECTED
            // -----------------------------------------------------

            LoadDeliveries();


            // -----------------------------------------------------
            // 6. WAIT FOR ANDROID LAYOUT
            // -----------------------------------------------------

            await Task.Delay(100);


            // -----------------------------------------------------
            // 7. SCROLL TO THE DATE USER ACTUALLY TAPPED
            // -----------------------------------------------------

            await ScrollToSelectedDateAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"DateSelected Error: {ex}");
        }
    }


    // =========================================================
    // CREATE DATE BORDER
    // =========================================================

    private Border CreateDateBorder(
        DateTime date,
        List<DeliveryData> deliveries,
        List<DeliveryData> deliveredOrders)
    {
        Label dateLabel =
            new Label
            {
                Text =
                    date.Day.ToString(),

                HorizontalOptions =
                    LayoutOptions.Center,

                VerticalOptions =
                    LayoutOptions.Center,

                FontAttributes =
                    FontAttributes.Bold,

                FontSize = 13
            };


        bool isSelected =
            selectedDate.Date ==
            date.Date;


        // =====================================================
        // USE CACHED DATE SET
        //
        // This avoids scanning delivery lists for every date.
        // =====================================================

        bool hasOrders =
            HasOrdersForDate(date);


        Color backgroundColor;


        if (isSelected)
        {
            backgroundColor =
                Color.FromArgb("#FFD86B");
        }
        else if (!hasOrders)
        {
            backgroundColor =
                Color.FromArgb("#E5E5E5");
        }
        else
        {
            backgroundColor =
                Colors.White;
        }


        Border dateBorder =
            new Border
            {
                WidthRequest = 40,

                HeightRequest = 40,

                BackgroundColor =
                    backgroundColor,

                Stroke =
                    Color.FromArgb("#D9D9D9"),

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(10)
                    },

                Content =
                    dateLabel,

                BindingContext =
                    date
            };


        TapGestureRecognizer tap =
            new TapGestureRecognizer();


        tap.Tapped +=
            (sender, e) =>
            {
                DateSelected(date);
            };


        dateBorder.GestureRecognizers.Add(
            tap);


        return dateBorder;
    }


    // =========================================================
    // CHECK ORDERS FOR DATE
    //
    // USE CACHED ORDER DATE SETS.
    //
    // NO JSON DESERIALIZATION.
    // =========================================================

    private bool HasOrdersForDate(
        DateTime date)
    {
        try
        {
            return
                _deliveryOrderDates.Contains(date.Date)
                ||
                _deliveredOrderDates.Contains(date.Date);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"HasOrdersForDate Error: {ex}");

            return false;
        }
    }


    // =========================================================
    // GET PRODUCT PRICE
    // =========================================================

    private decimal GetProductPrice(
        string productName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(
                productName))
            {
                return 0;
            }


            Product? product =
                _cachedProducts.FirstOrDefault(
                    p =>
                        string.Equals(
                            p.Name,
                            productName,
                            StringComparison.OrdinalIgnoreCase));


            if (product == null)
            {
                return 0;
            }


            return Math.Max(
                0,
                product.MRP);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetProductPrice Error: {ex}");

            return 0;
        }
    }


    // =========================================================
    // PREVIOUS MONTH
    // =========================================================

    private void PreviousMonth_Tapped(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            selectedMonth =
                selectedMonth.AddMonths(-1);


            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;


            bool isCurrentMonth =
                selectedMonth.Year ==
                    minimumDate.Year
                &&
                selectedMonth.Month ==
                    minimumDate.Month;


            if (isCurrentMonth)
            {
                selectedDate =
                    minimumDate;
            }
            else
            {
                selectedDate =
                    new DateTime(
                        selectedMonth.Year,
                        selectedMonth.Month,
                        1);
            }


            EnsureSelectedDateInsideRange();


            LoadMonth();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"PreviousMonth_Tapped Error: {ex}");
        }
    }


    // =========================================================
    // NEXT MONTH
    // =========================================================

    private void NextMonth_Tapped(
        object sender,
        TappedEventArgs e)
    {
        try
        {
            selectedMonth =
                selectedMonth.AddMonths(1);


            DateTime minimumDate =
                DeliveryHelper
                    .GetMinimumEditableDeliveryDate()
                    .Date;


            bool isCurrentMonth =
                selectedMonth.Year ==
                    minimumDate.Year
                &&
                selectedMonth.Month ==
                    minimumDate.Month;


            if (isCurrentMonth)
            {
                selectedDate =
                    minimumDate;
            }
            else
            {
                selectedDate =
                    new DateTime(
                        selectedMonth.Year,
                        selectedMonth.Month,
                        1);
            }


            EnsureSelectedDateInsideRange();


            LoadMonth();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"NextMonth_Tapped Error: {ex}");
        }
    }

    // =========================================================
    // GET PRODUCT NAME FROM SQL CACHE
    // =========================================================

    private string GetProductDisplayName(string productName)
    {
        OrderProductRow? product =
            GetOrderProduct(productName);

        return product?.ProductName ?? productName;
    }

    // =========================================================
    // CREATE DELIVERY CARD
    // =========================================================

    private View CreateDeliveryCard(
        DeliveryData delivery)
    {
        Image productImage =
     new Image
     {
         Source = GetProductImageSource(
             delivery.ProductName),

         WidthRequest = 90,
         HeightRequest = 90,
         Aspect = Aspect.AspectFit
     };

        Label productName =
            new Label
            {
                Text =
                   GetProductDisplayName(delivery.ProductName),

                FontSize = 20,

                FontAttributes =
                    FontAttributes.Bold
            };


        Label productUnit =
            new Label
            {
                Text =
                    GetProductUnit(
                        delivery.ProductName),

                FontSize = 15,

                TextColor =
                    Colors.Gray
            };


        Label deliveryDate =
            new Label
            {
                Text =
                    $"Delivery : " +
                    $"{FormatDeliveryDate(
                        delivery.DeliveryDate)}",

                FontSize = 15,

                TextColor =
                    Colors.Gray
            };


        Label quantityLabel =
            new Label
            {
                Text =
                    delivery.Quantity.ToString(),

                FontSize = 18,

                VerticalOptions =
                    LayoutOptions.Center
            };


        Button minusButton =
            new Button
            {
                Text = "-",

                WidthRequest = 35,

                HeightRequest = 35,

                BackgroundColor =
                    Colors.Black,

                TextColor =
                    Colors.White
            };


        Button plusButton =
            new Button
            {
                Text = "+",

                WidthRequest = 35,

                HeightRequest = 35,

                BackgroundColor =
                    Colors.Black,

                TextColor =
                    Colors.White
            };


        minusButton.Clicked += async (sender, e) =>
        {
            try
            {
                DateTime deliveryDate;

                if (!DateTime.TryParse(
                    delivery.DeliveryDate,
                    out deliveryDate))
                {
                    return;
                }

                deliveryDate = deliveryDate.Date;

                // Read the current Add Quantity from SQL.
                int currentAddQuantity =
                    await AddHelper.GetAddQuantityAsync(
                        delivery.ProductName,
                        deliveryDate);

                // Calculate the original subscription quantity.
                // For standalone additions, this will be zero.
                int baseQuantity =
                    Math.Max(
                        0,
                        delivery.Quantity - currentAddQuantity);

                if (currentAddQuantity <= 0)
                    return;

                int newAddQuantity =
                    currentAddQuantity - 1;

                int newDeliveryQuantity =
                    baseQuantity + newAddQuantity;

                // Save only Add Quantity in Subscription_Additions.
                await AddHelper.SetAddQuantityAsync(
                    delivery.ProductName,
                    newAddQuantity,
                    deliveryDate);

                // Update the final delivery quantity.
                bool updated =
                    await DeliveryHelper.UpdateDeliveryQuantityAsync(
                        delivery.ProductName,
                        deliveryDate,
                        newDeliveryQuantity);

                if (!updated)
                {
                    await DisplayAlert(
                        "Delivery",
                        "Unable to update delivery quantity.",
                        "OK");

                    return;
                }

                await ReloadDataCachesAsync();

                LoadDeliveries();
                LoadDates();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"MyOrders Minus Error: {ex}");

                await DisplayAlert(
                    "Error",
                    "Unable to decrease Add Quantity.",
                    "OK");
            }
        };


        plusButton.Clicked += async (sender, e) =>
        {
            try
            {
                DateTime deliveryDate;

                if (!DateTime.TryParse(
                    delivery.DeliveryDate,
                    out deliveryDate))
                {
                    return;
                }

                deliveryDate = deliveryDate.Date;

                // Read the current Add Quantity from SQL.
                int currentAddQuantity =
                    await AddHelper.GetAddQuantityAsync(
                        delivery.ProductName,
                        deliveryDate);

                // Calculate the original subscription quantity.
                int baseQuantity =
                    Math.Max(
                        0,
                        delivery.Quantity - currentAddQuantity);

                int newAddQuantity =
                    currentAddQuantity + 1;

                int newDeliveryQuantity =
                    baseQuantity + newAddQuantity;

                // Save only Add Quantity in Subscription_Additions.
                bool addSaved =
     await AddHelper.SetAddQuantityAsync(
         delivery.ProductName,
         newAddQuantity,
         deliveryDate);

                if (!addSaved)
                {
                    await DisplayAlert(
                        "Add Quantity",
                        "Unable to save Add Quantity in database.",
                        "OK");

                    return;
                }

                // Update the final delivery quantity.
                bool updated =
                    await DeliveryHelper.UpdateDeliveryQuantityAsync(
                        delivery.ProductName,
                        deliveryDate,
                        newDeliveryQuantity);

                if (!updated)
                {
                    await DisplayAlert(
                        "Delivery",
                        "Unable to update delivery quantity.",
                        "OK");

                    return;
                }

                await ReloadDataCachesAsync();

                LoadDeliveries();
                LoadDates();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"MyOrders Plus Error: {ex}");

                await DisplayAlert(
                    "Error",
                    "Unable to increase Add Quantity.",
                    "OK");
            }
        };


        HorizontalStackLayout quantityLayout =
            new HorizontalStackLayout
            {
                HorizontalOptions =
                    LayoutOptions.Start,

                Spacing = 10
            };


        quantityLayout.Children.Add(
            minusButton);

        quantityLayout.Children.Add(
            quantityLabel);

        quantityLayout.Children.Add(
            plusButton);


        VerticalStackLayout productDetails =
            new VerticalStackLayout
            {
                Spacing = 8
            };


        productDetails.Children.Add(
            productName);

        productDetails.Children.Add(
            productUnit);

        productDetails.Children.Add(
            deliveryDate);

        productDetails.Children.Add(
            quantityLayout);


        Grid grid =
            new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition
                    {
                        Width = 100
                    },

                    new ColumnDefinition
                    {
                        Width =
                            GridLength.Star
                    }
                }
            };


        grid.Add(
            productImage,
            0,
            0);


        grid.Add(
            productDetails,
            1,
            0);


        Border card =
            new Border
            {
                Margin =
                    new Thickness(
                        20,
                        20,
                        20,
                        0),

                Padding = 15,

                BackgroundColor =
                    Colors.White,

                Stroke =
                    Color.FromArgb("#E0E0E0"),

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(15)
                    },

                Content =
                    grid
            };


        return card;
    }


    // =========================================================
    // GET PRODUCT IMAGE
    // =========================================================


    // =========================================================
    // GET PRODUCT FROM SQL CACHE
    // =========================================================

    private OrderProductRow? GetOrderProduct(string productName)
    {
        return _cachedOrderProducts.FirstOrDefault(
            p => string.Equals(
                p.ProductName,
                productName,
                StringComparison.OrdinalIgnoreCase));
    }


    // =========================================================
    // GET PRODUCT IMAGE FROM SQL IMAGE BYTES
    // =========================================================

    // =========================================================
    // GET PRODUCT IMAGE FROM SQL DATABASE
    // =========================================================

    private ImageSource? GetProductImageSource(string productName)
    {
        try
        {
            OrderProductRow? product =
                GetOrderProduct(productName);

            if (product?.ImageData == null ||
                product.ImageData.Length == 0)
            {
                return null;
            }

            byte[] imageBytes = product.ImageData;

            return ImageSource.FromStream(
                () => new MemoryStream(imageBytes));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetProductImageSource Error: {ex}");

            return null;
        }
    }


    // =========================================================
    // GET PRODUCT UNIT FROM SQL CACHE
    // =========================================================

    private string GetProductUnit(string productName)
    {
        try
        {
            OrderProductRow? product =
                GetOrderProduct(productName);

            if (product == null)
                return "";

            // Display only UnitSymbol, for example: 500 ML
            return product.UnitSymbol?.Trim() ?? "";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetProductUnit Error: {ex}");

            return "";
        }
    }
    private string GetProductImage(
        string productName)
    {
        if (string.Equals(
            productName,
            "Full Cream Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "milktoned.png";
        }


        if (string.Equals(
            productName,
            "Toned Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "tonedmilk.png";
        }


        if (string.Equals(
            productName,
            "Double Toned Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "doubletone.png";
        }


        if (string.Equals(
            productName,
            "Standardised Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "standardisedm.png";
        }


        if (string.Equals(
            productName,
            "Skimmed Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "skimmedmilk.png";
        }


        if (string.Equals(
            productName,
            "Buffalo Milk",
            StringComparison.OrdinalIgnoreCase))
        {
            return "buffalomilk.png";
        }


        return "milktoned.png";
    }


    // =========================================================
    // GET PRODUCT UNIT
    // =========================================================

  

    // =========================================================
    // FORMAT DELIVERY DATE
    // =========================================================

    private string FormatDeliveryDate(
        string deliveryDate)
    {
        if (DateTime.TryParse(
            deliveryDate,
            out DateTime date))
        {
            return date.ToString("dd MMM");
        }


        return deliveryDate;
    }
}

