using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Helper;
using MauiAppMVVMDEMO.Pages.ProductPages;
using Microsoft.Maui.Controls.Shapes;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MauiAppMVVMDEMO.Pages;

public partial class OrderHistoryPage : ContentPage
{
    // ============================================================
    // CONSTRUCTOR
    // ============================================================

    public OrderHistoryPage()
    {
        InitializeComponent();

        
    }


    // ============================================================
    // PAGE APPEARING
    // ============================================================

    protected  override async  void OnAppearing()
   
    {
        base.OnAppearing();

        await LoadOrdersAsync();


    }


    // ============================================================
    // LOAD ORDERS
    //
    // SOURCE:
    //
    // 1. delivered_json
    // 2. Products_Page
    //
    // delivered_json gives:
    // ProductName
    // DeliveryDate
    // Quantity
    // Status
    // OrderId
    //
    // Products_Page gives:
    // Unit
    // MRP
    // Image
    // ============================================================

    private async Task LoadOrdersAsync()
    {
        try
        {
            // ================================================
            // STEP 1: UPDATE COMPLETED DELIVERIES IN SQL
            // ================================================

            await DeliveredHelper.MoveCompletedDeliveriesAsync();


            // ================================================
            // STEP 2: GET DELIVERED ORDERS FROM SQL
            // ================================================

            List<DeliveryData> deliveredOrders =
                await DeliveredHelper.GetDeliveredOrdersAsync();


            // ================================================
            // STEP 3: FILTER DELIVERED PRODUCTS
            // ================================================

            deliveredOrders =
                deliveredOrders
                    .Where(x =>
                        x != null &&
                        x.Quantity > 0 &&
                        string.Equals(
                            x.Status,
                            "Delivered",
                            StringComparison.OrdinalIgnoreCase))
                    .ToList();


            // ================================================
            // STEP 4: GET PRODUCT INFORMATION
            // ================================================

            string productJson =
                await Aws_File_Helper.Get_Json_Str(
                    "Products_Page");

            if (string.IsNullOrWhiteSpace(productJson))
            {
                throw new Exception(
                    "No product data was received from Products_Page.");
            }


            // ================================================
            // STEP 5: DESERIALIZE PRODUCT INFORMATION
            // ================================================

            List<Product> products =
                JsonSerializer.Deserialize<List<Product>>(
                    productJson,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    })
                ?? new List<Product>();


            // ================================================
            // STEP 6: BUILD ORDER HISTORY
            // ================================================

            List<OrderHistory> orders =
                BuildOrderHistory(
                    deliveredOrders,
                    products);


            // ================================================
            // STEP 7: DISPLAY ORDER HISTORY
            // ================================================

            BuildOrders(orders);
        }
        catch (JsonException)
        {
            await DisplayAlert(
                "Order History Error",
                "The product data has an invalid format.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlert(
                "Internet Connection Required",
                "Product information could not be loaded. Please connect to Wi-Fi or mobile data and try again.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Order History Error",
                ex.Message,
                "OK");
        }
    }


    // ============================================================
    // BUILD ORDER HISTORY
    //
    // delivered_json contains individual delivered products.
    //
    // We convert those records into OrderHistory records.
    //
    // Products with the SAME OrderId are grouped together.
    // ============================================================


    private List<OrderHistory> BuildOrderHistory(
    List<DeliveryData> deliveredOrders,
    List<Product> products)
    {
        var result = new List<OrderHistory>();


        // ========================================================
        // PRODUCT LOOKUP
        // ========================================================

        Dictionary<string, Product> productLookup =
            products
                .Where(x =>
                    x != null &&
                    !string.IsNullOrWhiteSpace(x.Name))
                .GroupBy(
                    x => x.Name.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    x => x.Key,
                    x => x.First(),
                    StringComparer.OrdinalIgnoreCase);


        // ========================================================
        // VALID DELIVERED RECORDS
        // ========================================================

        var validDeliveredOrders =
            deliveredOrders
                .Where(x =>
                    x != null &&
                    x.Quantity > 0 &&
                    string.Equals(
                        x.Status,
                        "Delivered",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();


        // ========================================================
        // ORDERS THAT ALREADY HAVE ORDER ID
        //
        // IMPORTANT:
        //
        // Existing OrderId is ALWAYS preserved.
        // ========================================================

        var orderGroups =
            validDeliveredOrders
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.OrderId))
                .GroupBy(
                    x => x.OrderId.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .ToList();


        // ========================================================
        // PROCESS RECORDS WITH EXISTING ORDER ID
        // ========================================================

        foreach (var group in orderGroups)
        {
            string orderId =
                group.Key;


            foreach (DeliveryData delivery in group)
            {
                string productName =
                    delivery.ProductName?.Trim()
                    ?? string.Empty;


                if (string.IsNullOrWhiteSpace(productName))
                {
                    continue;
                }


                // =================================================
                // FIND PRODUCT
                // =================================================

                if (!productLookup.TryGetValue(
                        productName,
                        out Product? product))
                {
                    continue;
                }


                // =================================================
                // SAFE DATE
                // =================================================

                string orderDate;

                if (DateTime.TryParse(
                        delivery.DeliveryDate,
                        out DateTime parsedDate))
                {
                    orderDate =
                        FormatOrderDate(
                            parsedDate.ToString("yyyy-MM-dd"));
                }
                else
                {
                    orderDate =
                        "Date unavailable";
                }


                // =================================================
                // PRODUCT TOTAL
                // =================================================

                decimal productTotal =
                    product.MRP * delivery.Quantity;


                // =================================================
                // ADD ORDER HISTORY
                // =================================================

                result.Add(
                    new OrderHistory
                    {
                        OrderDate =
                            orderDate,

                        ActualOrderDate =
            parsedDate.Date,

                        // IMPORTANT:
                        // Keep the original valid OrderId.
                        OrderId =
                            orderId,

                        ProductName =
                            product.Name,

                        Quantity =
                            delivery.Quantity.ToString(),

                        Unit =
                            product.Unit,

                        Price =
                            $"₹{productTotal:0.00}",

                        ProductTotal =
                            productTotal,

                        Image =
                            product.Image
                    });
            }
        }


        // ========================================================
        // OLD RECORDS WITHOUT ORDER ID
        // ========================================================

        var oldRecords =
            validDeliveredOrders
                .Where(x =>
                    string.IsNullOrWhiteSpace(x.OrderId))
                .ToList();


        // ========================================================
        // OLD RECORDS WITH VALID DATE
        //
        // SAME DATE
        //     ↓
        // SAME FALLBACK ORDER ID
        //
        // Example:
        //
        // 2026-09-06
        //     Full Cream Milk
        //     Toned Milk
        //
        // becomes:
        //
        // #OLD20260906
        // ========================================================

        var oldDateGroups =
            oldRecords
                .Where(x =>
                    DateTime.TryParse(
                        x.DeliveryDate,
                        out _))
                .GroupBy(x =>
                    DateTime.Parse(
                        x.DeliveryDate).Date)
                .ToList();


        foreach (var dateGroup in oldDateGroups)
        {
            string fallbackOrderId =
                $"#OLD{dateGroup.Key:yyyyMMdd}";


            foreach (DeliveryData delivery in dateGroup)
            {
                string productName =
                    delivery.ProductName?.Trim()
                    ?? string.Empty;


                if (string.IsNullOrWhiteSpace(productName))
                {
                    continue;
                }


                // =================================================
                // FIND PRODUCT
                // =================================================

                if (!productLookup.TryGetValue(
                        productName,
                        out Product? product))
                {
                    continue;
                }


                // =================================================
                // PRODUCT TOTAL
                // =================================================

                decimal productTotal =
                    product.MRP * delivery.Quantity;


                // =================================================
                // ADD OLD ORDER
                // =================================================

                result.Add(
                    new OrderHistory
                    {
                        OrderDate =
                            FormatOrderDate(
                                dateGroup.Key.ToString(
                                    "yyyy-MM-dd")),

                        OrderId =
                            fallbackOrderId,

                        ProductName =
                            product.Name,

                        Quantity =
                            delivery.Quantity.ToString(),

                        Unit =
                            product.Unit,

                        Price =
                            $"₹{productTotal:0.00}",

                        ProductTotal =
                            productTotal,

                        Image =
                            product.Image
                    });
            }
        }


        // ========================================================
        // OLD RECORDS WITH INVALID / MISSING DELIVERY DATE
        //
        // We cannot safely create #OLDyyyyMMdd because there is
        // no valid date.
        //
        // Therefore create a deterministic fallback based on
        // the product name.
        //
        // IMPORTANT:
        // This is ONLY for display.
        // It does NOT overwrite delivered_json.
        // ========================================================

        var unknownDateRecords =
            oldRecords
                .Where(x =>
                    !DateTime.TryParse(
                        x.DeliveryDate,
                        out _))
                .ToList();


        foreach (DeliveryData delivery in unknownDateRecords)
        {
            string productName =
                delivery.ProductName?.Trim()
                ?? string.Empty;


            if (string.IsNullOrWhiteSpace(productName))
            {
                continue;
            }


            // =================================================
            // FIND PRODUCT
            // =================================================

            if (!productLookup.TryGetValue(
                    productName,
                    out Product? product))
            {
                continue;
            }


            // =================================================
            // STABLE FALLBACK ORDER ID
            //
            // Do NOT use Random here.
            // Otherwise the ID would change every time the
            // OrderHistory page loads.
            // =================================================

            string normalizedProduct =
                productName.ToUpperInvariant();


            int productHash =
                StringComparer.OrdinalIgnoreCase
                    .GetHashCode(normalizedProduct);


            productHash =
                Math.Abs(productHash);


            string fallbackOrderId =
                $"#OLDUNKNOWN{productHash}";


            // =================================================
            // PRODUCT TOTAL
            // =================================================

            decimal productTotal =
                product.MRP * delivery.Quantity;


            // =================================================
            // ADD UNKNOWN DATE ORDER
            // =================================================

            result.Add(
                new OrderHistory
                {
                    OrderDate =
                        "Date unavailable",

                    OrderId =
                        fallbackOrderId,

                    ProductName =
                        product.Name,

                    Quantity =
                        delivery.Quantity.ToString(),

                    Unit =
                        product.Unit,

                    Price =
                        $"₹{productTotal:0.00}",

                    ProductTotal =
                        productTotal,

                    Image =
                        product.Image
                });
        }


        // ========================================================
        // SORT ORDERS
        //
        // Valid dates first, newest first.
        //
        // "Date unavailable" naturally goes to the bottom because
        // ParseOrderDate() returns DateTime.MinValue.
        // ========================================================

        return result
    .OrderByDescending(x => x.ActualOrderDate)
    .ThenBy(x => x.ProductName)
    .ToList();
    }




    // ============================================================
    // PULL TO REFRESH
    // ============================================================

    private async void OnOrderHistoryRefreshing(
    object? sender,
    EventArgs e)
    {
        try
        {
            await LoadOrdersAsync();
        }
        finally
        {
            OrderHistoryRefreshView.IsRefreshing = false;
        }
    }

    // ============================================================
    // BUILD ALL ORDER CARDS
    // ============================================================

    private void BuildOrders(List<OrderHistory> orders)
    {
        OrderContainer.Children.Clear();


        if (orders.Count == 0)
        {
            BuildEmptyState();

            return;
        }


        // ========================================================
        // GROUP BY:
        //
        // 1. ORDER ID
        // 2. ORDER DATE
        //
        // IMPORTANT:
        //
        // Even if old delivered_json accidentally contains the
        // same OrderId for different dates, those dates must NEVER
        // be merged into one history card.
        // ========================================================

        var groupedOrders =
    orders
        .GroupBy(x => x.OrderId)
        .OrderByDescending(
            x => x.Max(y => y.ActualOrderDate))
        .ToList();


        foreach (var orderGroup in groupedOrders)
        {
            OrderHistory firstOrder =
                orderGroup.First();


            // ====================================================
            // CALCULATE TOTAL PRICE
            // ====================================================

            decimal totalPrice =
                orderGroup.Sum(
                    x => x.ProductTotal);


            OrderContainer.Children.Add(
                CreateOrderCard(
                    firstOrder,
                    orderGroup.ToList(),
                    totalPrice));
        }
    }


    // ============================================================
    // EMPTY STATE
    // ============================================================

    private void BuildEmptyState()
    {
        var emptyLayout =
            new VerticalStackLayout
            {
                Spacing = 10,

                HorizontalOptions =
                    LayoutOptions.Center,

                VerticalOptions =
                    LayoutOptions.Center,

                Margin =
                    new Thickness(0, 100, 0, 0)
            };


        emptyLayout.Children.Add(
            new Label
            {
                Text = "No Order History",

                FontSize = 20,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Colors.Black,

                HorizontalTextAlignment =
                    TextAlignment.Center
            });


        emptyLayout.Children.Add(
            new Label
            {
                Text =
                    "Your delivered products will appear here.",

                FontSize = 14,

                TextColor =
                    Colors.Gray,

                HorizontalTextAlignment =
                    TextAlignment.Center
            });


        OrderContainer.Children.Add(
            emptyLayout);
    }


    // ============================================================
    // CREATE ORDER CARD
    // ============================================================

    private View CreateOrderCard(
        OrderHistory firstOrder,
        List<OrderHistory> products,
        decimal totalPrice)
    {
        // ========================================================
        // ORDER INFORMATION
        // ========================================================

        var orderInfoLayout =
            new VerticalStackLayout
            {
                Spacing = 4
            };


        var dateLabel =
            new Label
            {
                Text =
                    firstOrder.OrderDate,

                FontSize = 14,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Colors.Black
            };


        var orderDetailsLabel =
            new Label
            {
                Text =
                    $"Total ₹{totalPrice:0.00}  ·  Order Id - {firstOrder.OrderId}",

                FontSize = 13,

                TextColor =
                    Colors.Gray
            };


        orderInfoLayout.Children.Add(
            dateLabel);

        orderInfoLayout.Children.Add(
            orderDetailsLabel);


        // ========================================================
        // THREE DOT MENU
        // ========================================================

        var orderMenu =
            new Image
            {
                Source =
                    "threedot.png",

                WidthRequest = 20,

                HeightRequest = 20,

                HorizontalOptions =
                    LayoutOptions.End,

                VerticalOptions =
                    LayoutOptions.Start
            };


        // ========================================================
        // TOP ROW
        // ========================================================

        var topRow =
            new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(
                        GridLength.Star),

                    new ColumnDefinition(
                        GridLength.Auto)
                }
            };


        topRow.Add(
            orderInfoLayout,
            0,
            0);


        topRow.Add(
            orderMenu,
            1,
            0);


        // ========================================================
        // DIVIDER
        // ========================================================

        var divider =
            new BoxView
            {
                HeightRequest = 1,

                BackgroundColor =
                    Color.FromArgb("#DDDDDD"),

                HorizontalOptions =
                    LayoutOptions.Fill
            };


        // ========================================================
        // CARD CONTENT
        // ========================================================

        var cardContent =
            new VerticalStackLayout
            {
                Spacing = 14
            };


        cardContent.Children.Add(
            topRow);


        cardContent.Children.Add(
            divider);


        // ========================================================
        // ADD ALL PRODUCTS
        // ========================================================

        for (int i = 0;
             i < products.Count;
             i++)
        {
            OrderHistory product =
                products[i];


            cardContent.Children.Add(
                CreateProductRow(product));


            // ----------------------------------------------------
            // DOTTED SEPARATOR
            // ----------------------------------------------------

            if (i < products.Count - 1)
            {
                cardContent.Children.Add(
                    CreateDottedSeparator());
            }
        }


        // ========================================================
        // ORDER CARD
        // ========================================================

        return new Border
        {
            BackgroundColor =
                Color.FromArgb("#F7F7F7"),

            Stroke =
                Color.FromArgb("#E2E2E2"),

            StrokeThickness =
                0.7,

            StrokeShape =
                new RoundRectangle
                {
                    CornerRadius =
                        new CornerRadius(16)
                },

            Padding =
                new Thickness(15),

            Margin =
                new Thickness(20, 5),

            Content =
                cardContent
        };
    }


    // ============================================================
    // CREATE PRODUCT ROW
    // ============================================================

    private View CreateProductRow(
        OrderHistory order)
    {
        // ========================================================
        // PRODUCT IMAGE
        // ========================================================

        var productImage =
            new Image
            {
                Source =
                    order.Image,

                WidthRequest = 48,

                HeightRequest = 48,

                Aspect =
                    Aspect.AspectFit,

                HorizontalOptions =
                    LayoutOptions.Start,

                VerticalOptions =
                    LayoutOptions.Center
            };


        // ========================================================
        // PRODUCT INFORMATION
        // ========================================================

        var productInfo =
            new VerticalStackLayout
            {
                Spacing = 2,

                VerticalOptions =
                    LayoutOptions.Center
            };


        var productNameLabel =
            new Label
            {
                Text =
                    order.ProductName,

                FontSize = 14,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Colors.Black,

                LineBreakMode =
                    LineBreakMode.TailTruncation,

                MaxLines = 2
            };


        var quantityLabel =
            new Label
            {
                Text =
                    $"Qty: {order.Quantity}",

                FontSize = 12,

                TextColor =
                    Colors.Gray
            };


        var unitLabel =
            new Label
            {
                Text =
                    order.Unit,

                FontSize = 12,

                TextColor =
                    Colors.Gray
            };


        productInfo.Children.Add(
            productNameLabel);

        productInfo.Children.Add(
            quantityLabel);

        productInfo.Children.Add(
            unitLabel);


        // ========================================================
        // PRODUCT PRICE
        // ========================================================

        var priceLabel =
            new Label
            {
                Text =
                    order.Price,

                FontSize = 14,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Colors.Black,

                HorizontalTextAlignment =
                    TextAlignment.End,

                VerticalTextAlignment =
                    TextAlignment.Center
            };


        // ========================================================
        // PRODUCT ROW
        // ========================================================

        var productRow =
            new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(
                        GridLength.Auto),

                    new ColumnDefinition(
                        GridLength.Star),

                    new ColumnDefinition(
                        GridLength.Auto)
                },

                ColumnSpacing = 14,

                VerticalOptions =
                    LayoutOptions.Center
            };


        productRow.Add(
            productImage,
            0,
            0);


        productRow.Add(
            productInfo,
            1,
            0);


        productRow.Add(
            priceLabel,
            2,
            0);


        return productRow;
    }


    // ============================================================
    // DOTTED SEPARATOR
    // ============================================================

    private View CreateDottedSeparator()
    {
        var layout =
            new HorizontalStackLayout
            {
                Spacing = 5,

                HorizontalOptions =
                    LayoutOptions.Fill,

                HeightRequest = 1
            };


        // Create small dots across the available area.
        for (int i = 0; i < 35; i++)
        {
            layout.Children.Add(
                new BoxView
                {
                    WidthRequest = 3,

                    HeightRequest = 1,

                    BackgroundColor =
                        Color.FromArgb("#CCCCCC"),

                    HorizontalOptions =
                        LayoutOptions.Fill
                });
        }


        return layout;
    }


    // ============================================================
    // FORMAT DATE
    // ============================================================

    private string FormatOrderDate(
        string date)
    {
        if (!DateTime.TryParse(
                date,
                out DateTime parsedDate))
        {
            return date;
        }


        int day =
            parsedDate.Day;


        string suffix;


        if (day % 100 >= 11 &&
            day % 100 <= 13)
        {
            suffix = "th";
        }
        else
        {
            suffix =
                (day % 10) switch
                {
                    1 => "st",
                    2 => "nd",
                    3 => "rd",
                    _ => "th"
                };
        }


        return
            $"{day}{suffix} {parsedDate:MMMM}, {parsedDate:yyyy}";
    }


    // ============================================================
    // PARSE ORDER DATE
    // ============================================================

    private DateTime ParseOrderDate(
        string date)
    {
        if (DateTime.TryParse(
                date,
                out DateTime parsedDate))
        {
            return parsedDate;
        }


        return DateTime.MinValue;
    }


    // ============================================================
    // DISPLAY ID FOR OLD DATA
    //
    // This is ONLY a fallback for old delivered records that
    // were created before OrderId was added to DeliveryData.
    //
    // New records should already have OrderId.
    // ============================================================

    private string GenerateDisplayOrderId()
    {
        Random random =
            Random.Shared;


        return
            $"#{random.Next(
                10000000,
                99999999)}";
    }


   

   
}


// ================================================================
// ORDER HISTORY MODEL
// ================================================================

public class OrderHistory
{
    public string OrderDate { get; set; } =
        string.Empty;


    public DateTime ActualOrderDate { get; set; }


    public string OrderId { get; set; } =
        string.Empty;


    public string ProductName { get; set; } =
        string.Empty;


    public string Quantity { get; set; } =
        string.Empty;


    public string Unit { get; set; } =
        string.Empty;


    public string Price { get; set; } =
        string.Empty;


    public decimal ProductTotal { get; set; }


    public string Image { get; set; } =
        string.Empty;
}