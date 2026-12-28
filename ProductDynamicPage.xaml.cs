
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Helper;
using MauiAppMVVMDEMO.Pages.CalendarPages;
using MauiAppMVVMDEMO.Pages.ProductPages;
using MauiAppMVVMDEMO.Pages.QRScanner;

using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ZXing.Net.Maui;


namespace MauiAppMVVMDEMO.Pages.ProductPages
{
    public class Product
    {
        public string ProductId { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public string CategoryId { get; set; } = string.Empty;

        public string UnitId { get; set; } = string.Empty;

        public string PriceListId { get; set; } = string.Empty;

        public string ImageId { get; set; } = string.Empty;

        public string CategoryName { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Unit { get; set; } = string.Empty;

        public string ShelfLife { get; set; } = string.Empty;

        public string Caption1 { get; set; } = string.Empty;

        public string Caption2 { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;



        public decimal Rate { get; set; }

        public decimal MRP { get; set; }

        public decimal Disc { get; set; }

        public decimal Disc_Pct { get; set; }

        public byte[]? ImageData { get; set; }

        [JsonPropertyName("image")]
        public string Image { get; set; } = string.Empty;

        public ImageSource? ProductImage
        {
            get
            {
                if (ImageData == null || ImageData.Length == 0)
                    return null;

                byte[] imageBytes = ImageData;

                return ImageSource.FromStream(
                    () => new MemoryStream(imageBytes));
            }
        }
    }
}


namespace MauiAppMVVMDEMO.Pages
{
    using FreshFarm.Database;
    using MauiAppMVVMDEMO.Common;
    using MauiAppMVVMDEMO.Helper;
    using Microsoft.Maui.Layouts;
    using ZXing.Net.Maui.Controls;

    public partial class ProductDynamicPage : ContentPage
    {
        private readonly Login_Helper _loginHelper;

        private readonly Conn_Helper _connHelper = new();

        private HashSet<string> _subscribedProductIds =
    new(StringComparer.OrdinalIgnoreCase);

        private CancellationTokenSource? _loadingCancellation;


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public ProductDynamicPage()

        {
            InitializeComponent();

            _loginHelper =
                new Login_Helper();
        }


        public class AdminCancellationNotice
        {
            public string ProductName { get; set; } = string.Empty;

            public DateTime SubscriptionStartDate { get; set; }

            public DateTime AdminCancelledDate { get; set; }
        }

        // =========================================================
        // ADMIN CANCELLATION NOTIFICATIONS
        // =========================================================

        private async Task LoadAdminCancellationNotificationsAsync()
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty);

                if (string.IsNullOrWhiteSpace(credentialId))
                    return;

                const string sql = @"
            SELECT
                ISNULL(p.ProductName, 'Unknown Product') AS ProductName,
                h.SubscriptionStartDate,
                h.AdminCancelledDate
            FROM dbo.Subscription_Admin_Cancellation_History h
            LEFT JOIN dbo.Products p
                ON p.ProductId = h.ProductId
            WHERE h.CredentialId = @CredentialId
              AND h.IsNoticeActive = 1
            ORDER BY h.AdminCancelledDate DESC;
        ";

                List<AdminCancellationNotice> notices =
                    (await _connHelper.QueryAsync<AdminCancellationNotice>(
                        sql,
                        new
                        {
                            CredentialId = credentialId
                        })).ToList();

                if (notices.Count == 0)
                    return;

                string message = string.Join(
                    "\n\n",
                    notices.Select(notice =>
                        $"Your {notice.ProductName} subscription starting on " +
                        $"{notice.SubscriptionStartDate:dd-MM-yyyy} was cancelled " +
                        $"by the Admin on {notice.AdminCancelledDate:dd-MM-yyyy}. " +
                        "Please contact the Administrator."));

                await DisplayAlert(
                    "Subscription Cancellation",
                    message,
                    "OK");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Admin Cancellation Notification Error: {ex.Message}");
            }
        }

        // =========================================================
        // PAGE APPEARING
        // =========================================================

        protected override async void OnAppearing()
        {
            base.OnAppearing();

            if (!_loginHelper.IsUserLoggedIn())
            {
                Application.Current!.MainPage =
                    new NavigationPage(new LoginPage());

                return;
            }

            await ProductLoading();

            await LoadAdminCancellationNotificationsAsync();
        }


        // =========================================================
        // PRODUCT LOADING
        // =========================================================

        private async Task ProductLoading()
        {
            if (!IsInternetAvailable())
            {
                StopProductLoadingAnimation();

                await DisplayAlert(
                    "Internet Connection Required",
                    "Products can be loaded only when you are online. Please connect to Wi-Fi or mobile data and try again.",
                    "OK");

                return;
            }

            loadingLayout.IsVisible = true;

            _ = StartProductLoadingAnimation();

            try
            {
                const string sql = """
                    SELECT
                        CONVERT(nvarchar(50), P.ProductId) AS ProductId,
                        CONVERT(nvarchar(50), P.CategoryId) AS CategoryId,
                        CONVERT(nvarchar(50), P.UnitId) AS UnitId,
                        C.CategoryName AS CategoryName,
                        P.ProductName AS Name,
                    P.IsActive AS IsActive,
                        COALESCE(
                            NULLIF(U.UnitSymbol, ''),
                            U.UnitName,
                            '') AS Unit,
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
                        COALESCE(CONVERT(nvarchar(50), ProductImage.ImageId), '') AS ImageId,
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
                    ) AS ProductImage
                    LEFT JOIN dbo.APP_ImageData AS IMG
                        ON IMG.ImageId =
                           TRY_CONVERT(uniqueidentifier, ProductImage.ImageId)
                    LEFT JOIN dbo.APP_ImageDetails AS ID
                        ON TRY_CONVERT(uniqueidentifier, ID.ImageId) =
                           TRY_CONVERT(uniqueidentifier, ProductImage.ImageId)
                    
                    ORDER BY P.I_Id ASC;
                    """;

                List<Product> products =
                    (await _connHelper.QueryAsync<Product>(sql)).ToList();

                App_Dummy_Prop.product_json =
                    JsonSerializer.Serialize(
                        products.Select(product => new Product
                        {
                            ProductId = product.ProductId,
                            IsActive = product.IsActive,
                            CategoryId = product.CategoryId,
                            UnitId = product.UnitId,
                            PriceListId = product.PriceListId,
                            ImageId = product.ImageId,
                            CategoryName = product.CategoryName,
                            Name = product.Name,
                            Unit = product.Unit,
                            ShelfLife = product.ShelfLife,
                            Caption1 = product.Caption1,
                            Caption2 = product.Caption2,
                            Rate = product.Rate,
                            MRP = product.MRP,
                            Disc = product.Disc,
                            Disc_Pct = product.Disc_Pct,
                            Image = product.Image,
                            ImageData = product.ImageData
                        }));

                productsPanel.Children.Clear();

                await LoadSubscribedProductIdsAsync();

                productCountLabel.Text =
                    $"{products.Count} Products Available";

                foreach (Product product in products)
                {
                    View? productCard =
                        await CreateProductCard(product);

                    if (productCard != null)
                    {
                        productsPanel.Children.Add(productCard);
                    }
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert(
                    "ProductLoading Error",
                    ex.Message,
                    "OK");
            }
            finally
            {
                StopProductLoadingAnimation();
            }
        }


        private async Task LoadSubscribedProductIdsAsync()
        {
            try
            {
                _subscribedProductIds.Clear();

                string credentialId =
                    Preferences.Get("CredentialId", string.Empty);

                if (string.IsNullOrWhiteSpace(credentialId))
                {
                    System.Diagnostics.Debug.WriteLine(
                        "Subscription check: CredentialId is missing.");

                    return;
                }

                const string sql = """
            SELECT
                CONVERT(nvarchar(50), ProductId) AS ProductId
            FROM dbo.Subscriptions
            WHERE CredentialId = @CredentialId
              AND COALESCE(Status, 'Active') <> 'Cancelled';
            """;

                List<Product> subscriptions =
                    (await _connHelper.QueryAsync<Product>(
                        sql,
                        new
                        {
                            CredentialId = credentialId
                        })).ToList();

                foreach (Product subscription in subscriptions)
                {
                    if (!string.IsNullOrWhiteSpace(subscription.ProductId))
                    {
                        _subscribedProductIds.Add(
                            subscription.ProductId);
                    }
                }

                System.Diagnostics.Debug.WriteLine(
                    $"Active subscriptions loaded: {_subscribedProductIds.Count}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"LoadSubscribedProductIds Error: {ex}");
            }
        }


        // STOP LOADING
        // =========================================================

        private void StopProductLoadingAnimation()
        {
            try
            {
                _loadingCancellation?.Cancel();
                _loadingCancellation?.Dispose();
                _loadingCancellation = null;

                if (rippleContainer != null)
                {
                    rippleContainer.Children.Clear();
                }

                if (loadingLayout != null)
                {
                    loadingLayout.IsVisible = false;
                }
            }
            catch
            {
            }
        }


        // =========================================================
        // START LOADING ANIMATION
        // =========================================================

        private async Task StartProductLoadingAnimation()
        {
            _loadingCancellation =
                new CancellationTokenSource();

            CancellationToken token =
                _loadingCancellation.Token;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    CreateRippleCircle(0);
                    CreateRippleCircle(400);
                    CreateRippleCircle(800);

                    await Task.Delay(
                        1200,
                        token);
                }
            }
            catch (TaskCanceledException)
            {
            }
        }


        // =========================================================
        // INTERNET
        // =========================================================

        private bool IsInternetAvailable()
        {
            return Connectivity.Current.NetworkAccess
                   == NetworkAccess.Internet;
        }


        // =========================================================
        // RIPPLE
        // =========================================================

        private void CreateRippleCircle(int delay)
        {
            var circle = new Border
            {
                WidthRequest = 45,
                HeightRequest = 45,

                BackgroundColor =
                    Colors.Transparent,

                Stroke =
                    Color.FromArgb("#B8B8B8"),

                StrokeThickness = 2,

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(100)
                    },

                HorizontalOptions =
                    LayoutOptions.Center,

                VerticalOptions =
                    LayoutOptions.Center,

                Scale = 0.5,
                Opacity = 0.8,

                ZIndex = 1
            };

            rippleContainer.Children.Add(circle);

            _ = AnimateRippleCircle(
                circle,
                delay);
        }


        private async Task AnimateRippleCircle(
            Border circle,
            int delay)
        {
            try
            {
                await Task.Delay(delay);

                circle.Scale = 0.5;
                circle.Opacity = 0.8;

                await Task.WhenAll(

                    circle.ScaleTo(
                        3.8,
                        1200u,
                        Easing.CubicOut),

                    circle.FadeTo(
                        0,
                        1200u,
                        Easing.CubicOut)
                );

                if (rippleContainer.Children.Contains(circle))
                {
                    rippleContainer.Children.Remove(circle);
                }
            }
            catch
            {
            }
        }


        // =========================================================
        // CREATE PRODUCT CARD
        // =========================================================

        private async Task <View> CreateProductCard(Product product)
        {
            try
            {
                bool isSubscribed =
     IsProductSubscribed(
         product.ProductId);

                

                DateTime deliveryDate =
       DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

                int quantity = 1;

                bool isAdded = false;
                int savedAddQuantity = product.IsActive
    ? await AddHelper.GetAddQuantityAsync(
        product.Name,
        deliveryDate)
    : 0;


                if (savedAddQuantity > 0)
                {
                    quantity = savedAddQuantity;
                    isAdded = true;
                }
                const double ActionHeight = 48;


                // =================================================
                // ADD BUTTON
                // =================================================

                var addButton = new Button
                {
                    Text = "Add",

                    BackgroundColor =
                        Colors.Black,

                    TextColor =
                        Colors.White,

                    CornerRadius = 12,

                    FontSize = 16,

                    FontAttributes =
                        FontAttributes.Bold,

                    Padding =
                        new Thickness(8, 0),

                    HeightRequest =
                        ActionHeight,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Center
                };


                // =================================================
                // QUANTITY LABEL
                // =================================================

                var quantityLabel = new Label
                {
                    Text = quantity.ToString(),

                    FontSize = 16,

                    FontAttributes =
                        FontAttributes.Bold,

                    HorizontalTextAlignment =
                        TextAlignment.Center,

                    VerticalTextAlignment =
                        TextAlignment.Center,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Fill,

                    IsVisible = true,

                    LineBreakMode =
                        LineBreakMode.NoWrap
                };


                // =================================================
                // QUANTITY ENTRY
                // =================================================

                var quantityEntry = new Entry
                {
                    Text = quantity.ToString(),

                    FontSize = 16,

                    FontAttributes =
                        FontAttributes.Bold,

                    HorizontalTextAlignment =
                        TextAlignment.Center,

                    VerticalTextAlignment =
                        TextAlignment.Center,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Fill,

                    HeightRequest =
                        ActionHeight,

                    Keyboard =
                        Keyboard.Numeric,

                    BackgroundColor =
                        Colors.Transparent,

                    ClearButtonVisibility =
                        ClearButtonVisibility.Never,

                    IsVisible = false
                };


                quantityEntry.HandlerChanged +=
                    (_, _) =>
                    {
#if ANDROID

                        var editText =
                            quantityEntry.Handler?.PlatformView
                            as Android.Widget.EditText;

                        if (editText != null)
                        {
                            editText.KeyListener =
                                Android.Text.Method
                                    .DigitsKeyListener
                                    .GetInstance(
                                        "0123456789");
                        }

#endif

#if WINDOWS

                        var textBox =
                            quantityEntry.Handler?.PlatformView
                            as Microsoft.UI.Xaml.Controls.TextBox;

                        if (textBox != null)
                        {
                            textBox.BeforeTextChanging +=
                                (_, args) =>
                                {
                                    string text =
                                        args.NewText ??
                                        string.Empty;

                                    bool onlyNumbers =
                                        text.All(
                                            c =>
                                                c >= '0' &&
                                                c <= '9');

                                    if (!onlyNumbers)
                                    {
                                        args.Cancel = true;
                                    }
                                };
                        }

#endif
                    };


                var quantityContainer =
                    new Grid
                    {
                        WidthRequest = 40,

                        HeightRequest =
                            ActionHeight,

                        HorizontalOptions =
                            LayoutOptions.Center,

                        VerticalOptions =
                            LayoutOptions.Center
                    };


                quantityContainer.Add(
                    quantityLabel);

                quantityContainer.Add(
                    quantityEntry);




                quantityEntry.TextChanged += (_, e) =>
                {
                    string text = e.NewTextValue ?? string.Empty;

                    if (string.IsNullOrWhiteSpace(text))
                        return;

                    if (int.TryParse(text, out int newQuantity) &&
                        newQuantity > 0)
                    {
                        quantity = newQuantity;
                        isAdded = true;
                    }
                };


                quantityEntry.Completed += async (_, _) =>
                {
                    if (!int.TryParse(
                        quantityEntry.Text,
                        out int newQuantity) ||
                        newQuantity <= 0)
                    {
                        quantityEntry.Text = quantity.ToString();
                        return;
                    }

                    DateTime deliveryDate =
                        DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

                    bool saved =
                        await AddHelper.SetAddQuantityAsync(
                            product.Name,
                            newQuantity,
                            deliveryDate);

                    if (!saved)
                    {
                        await DisplayAlert(
                            "Add",
                            "Unable to save quantity.",
                            "OK");

                        quantityEntry.Text = quantity.ToString();
                        return;
                    }

                    bool updated =
                        await DeliveryHelper.UpdateDeliveryQuantityAsync(
                            product.Name,
                            deliveryDate,
                            newQuantity);

                    if (!updated)
                    {
                        await DisplayAlert(
                            "Delivery",
                            "Unable to refresh delivery.",
                            "OK");

                        return;
                    }

                    quantity = newQuantity;
                    isAdded = true;

                    quantityLabel.Text = quantity.ToString();
                    quantityEntry.Text = quantity.ToString();

                    ShowQuantityLabel();
                };


                bool isEditingQuantity = false;


                void ShowQuantityLabel()
                {
                    quantityLabel.Text =
                        quantity.ToString();

                    quantityEntry.Text =
                        quantity.ToString();

                    quantityEntry.IsVisible =
                        false;

                    quantityLabel.IsVisible =
                        true;

                    isEditingQuantity =
                        false;
                }


                void ShowQuantityEntry()
                {
                    quantityEntry.Text =
                        quantity.ToString();

                    quantityLabel.IsVisible =
                        false;

                    quantityEntry.IsVisible =
                        true;

                    isEditingQuantity =
                        true;

                    Dispatcher.StartTimer(
                        TimeSpan.FromMilliseconds(50),
                        () =>
                        {
                            quantityEntry.Focus();

                            quantityEntry.CursorPosition =
                                quantityEntry.Text?.Length ?? 0;

                            return false;
                        });
                }


                // =================================================
                // MINUS
                // =================================================

                var minusButton = new Button
                {
                    Text = "−",

                    BackgroundColor =
                        Colors.Black,

                    TextColor =
                        Colors.White,

                    CornerRadius = 12,

                    FontSize = 20,

                    FontAttributes =
                        FontAttributes.Bold,

                    Padding = 0,

                    HeightRequest =
                        ActionHeight,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Center
                };


                // =================================================
                // PLUS
                // =================================================

                var plusButton = new Button
                {
                    Text = "+",

                    BackgroundColor =
                        Colors.Black,

                    TextColor =
                        Colors.White,

                    CornerRadius = 12,

                    FontSize = 20,

                    FontAttributes =
                        FontAttributes.Bold,

                    Padding = 0,

                    HeightRequest =
                        ActionHeight,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Center
                };


                // =================================================
                // QUANTITY LAYOUT
                // =================================================

                var quantityLayout =
                    new Grid
                    {
                        IsVisible =
                            isAdded,

                        ColumnSpacing = 4,

                        HorizontalOptions =
                            LayoutOptions.End,

                        VerticalOptions =
                            LayoutOptions.Center,

                        ColumnDefinitions =
                        {
                            new ColumnDefinition
                            {
                                Width =
                                    GridLength.Auto
                            },

                            new ColumnDefinition
                            {
                                Width =
                                    GridLength.Auto
                            },

                            new ColumnDefinition
                            {
                                Width =
                                    GridLength.Auto
                            }
                        }
                    };


                var quantityTap =
                    new TapGestureRecognizer();

                quantityTap.Tapped +=
                    (_, _) =>
                    {
                        ShowQuantityEntry();
                    };

                quantityLabel
                    .GestureRecognizers
                    .Add(quantityTap);


                quantityLayout.Add(
                    minusButton,
                    0,
                    0);

                quantityLayout.Add(
                    quantityContainer,
                    1,
                    0);

                quantityLayout.Add(
                    plusButton,
                    2,
                    0);


                // =================================================
                // ADD CLICK
                // =================================================

                addButton.Clicked += async (_, _) =>
                {
                    DateTime deliveryDate =
                        DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

                    int newQuantity = 1;

                    bool saved =
                        await AddHelper.SetAddQuantityAsync(
                            product.Name,
                            newQuantity,
                            deliveryDate);

                    if (!saved)
                    {
                        await DisplayAlert(
                            "Add",
                            "Unable to save Add Quantity.",
                            "OK");

                        return;
                    }

                    bool updated =
                        await DeliveryHelper.UpdateDeliveryQuantityAsync(
                            product.Name,
                            deliveryDate,
                            newQuantity);

                    if (!updated)
                    {
                        await DisplayAlert(
                            "Delivery",
                            "Unable to refresh delivery from database.",
                            "OK");

                        return;
                    }

                    quantity = newQuantity;
                    isAdded = true;

                    quantityEntry.Text = quantity.ToString();
                    quantityLabel.Text = quantity.ToString();

                    addButton.IsVisible = false;
                    quantityLayout.IsVisible = true;
                };


                // =================================================
                // PLUS CLICK
                // =================================================

                plusButton.Clicked += async (_, _) =>
                {
                    DateTime deliveryDate =
                        DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

                    int newQuantity = quantity + 1;

                    bool saved =
                        await AddHelper.SetAddQuantityAsync(
                            product.Name,
                            newQuantity,
                            deliveryDate);

                    if (!saved)
                    {
                        await DisplayAlert(
                            "Add",
                            "Unable to update Add Quantity.",
                            "OK");

                        return;
                    }

                    bool updated =
                        await DeliveryHelper.UpdateDeliveryQuantityAsync(
                            product.Name,
                            deliveryDate,
                            newQuantity);

                    if (!updated)
                    {
                        await DisplayAlert(
                            "Delivery",
                            "Unable to refresh delivery from database.",
                            "OK");

                        return;
                    }

                    quantity = newQuantity;

                    quantityEntry.Text = quantity.ToString();
                    quantityLabel.Text = quantity.ToString();

                    ShowQuantityLabel();
                };



                // =================================================
                // MINUS CLICK
                // =================================================

                minusButton.Clicked += async (_, _) =>
                {
                    DateTime deliveryDate =
                        DeliveryHelper.GetMinimumEditableDeliveryDate().Date;

                    if (quantity > 1)
                    {
                        int newQuantity = quantity - 1;

                        bool saved =
                            await AddHelper.SetAddQuantityAsync(
                                product.Name,
                                newQuantity,
                                deliveryDate);

                        if (!saved)
                        {
                            await DisplayAlert(
                                "Add",
                                "Unable to update Add Quantity.",
                                "OK");

                            return;
                        }

                        bool updated =
                            await DeliveryHelper.UpdateDeliveryQuantityAsync(
                                product.Name,
                                deliveryDate,
                                newQuantity);

                        if (!updated)
                        {
                            await DisplayAlert(
                                "Delivery",
                                "Unable to refresh delivery from database.",
                                "OK");

                            return;
                        }

                        quantity = newQuantity;

                        quantityLabel.Text = quantity.ToString();
                        quantityEntry.Text = quantity.ToString();

                        ShowQuantityLabel();

                        return;
                    }

                    bool removed =
                        await AddHelper.RemoveAddAsync(
                            product.Name,
                            deliveryDate);

                    if (!removed)
                    {
                        await DisplayAlert(
                            "Add",
                            "Unable to remove Add Quantity.",
                            "OK");

                        return;
                    }

                    bool deliveryUpdated =
                        await DeliveryHelper.UpdateDeliveryQuantityAsync(
                            product.Name,
                            deliveryDate,
                            0);

                    if (!deliveryUpdated)
                    {
                        await DisplayAlert(
                            "Delivery",
                            "Unable to refresh delivery from database.",
                            "OK");

                        return;
                    }

                    quantity = 1;
                    isAdded = false;

                    quantityEntry.Text = "1";
                    quantityLabel.Text = "1";

                    quantityLayout.IsVisible = false;
                    addButton.IsVisible = true;

                    isEditingQuantity = false;
                    quantityEntry.IsVisible = false;
                    quantityLabel.IsVisible = true;
                };

                // =================================================
                // PRODUCT IMAGE
                // =================================================

                var image = new Image
                {
                    Source =
                        product.ImageData != null &&
                        product.ImageData.Length > 0
                            ? ImageSource.FromStream(
                                () => new MemoryStream(product.ImageData))
                            : product.Image,

                    WidthRequest = 72,
                    HeightRequest = 72,

                    Aspect =
                        Aspect.AspectFit,

                    HorizontalOptions =
                        LayoutOptions.Start,

                    VerticalOptions =
                        LayoutOptions.Start
                };


                // =================================================
                // PRODUCT TITLE
                // =================================================

                var title = new Label
                {
                    Text = product.Name,

                    FontSize = 18,

                    FontAttributes =
                        FontAttributes.Bold,

                    LineBreakMode =
                        LineBreakMode.TailTruncation,

                    MaxLines = 2,

                    HorizontalOptions =
                        LayoutOptions.Fill
                };


                // =================================================
                // SUBTITLE
                // =================================================

                var subtitle = new Label
                {
                    Text =
                        $"{product.Unit} | {product.ShelfLife}",

                    FontSize = 14,

                    TextColor =
                        Colors.Gray
                };


                // =================================================
                // CAPTIONS
                // =================================================

                var firstCaption =
                    CreateCaption(
                        product.Caption1,
                        "#EAF8FF");

                var secondCaption =
                    CreateCaption(
                        product.Caption2,
                        "#FFF8E5");


                var captionLayout =
                    new FlexLayout
                    {
                        Direction =
                            FlexDirection.Row,

                        Wrap =
                            FlexWrap.Wrap,

                        JustifyContent =
                            FlexJustify.Start,

                        AlignItems =
                            FlexAlignItems.Center
                    };


                captionLayout.Children.Add(
                    firstCaption);

                captionLayout.Children.Add(
                    secondCaption);


                // =================================================
                // PRODUCT DETAILS
                // =================================================

                var productDetails =
                    new VerticalStackLayout
                    {
                        Spacing = 5,

                        Children =
                        {
                            title,
                            subtitle,
                            captionLayout
                        }
                    };


                // =================================================
                // TOP GRID
                // =================================================

                var topGrid =
                    new Grid
                    {
                        ColumnSpacing = 10,

                        ColumnDefinitions =
                        {
                            new ColumnDefinition(
                                GridLength.Auto),

                            new ColumnDefinition(
                                GridLength.Star)
                        },

                        RowDefinitions =
                        {
                            new RowDefinition(
                                GridLength.Auto)
                        },

                        HorizontalOptions =
                            LayoutOptions.Fill
                    };


                topGrid.Add(
                    image,
                    0,
                    0);

                topGrid.Add(
                    productDetails,
                    1,
                    0);




                // =================================================
                // PRICE
                // =================================================

                var price = new Label
                {
                    Text =
                        $"₹{product.MRP:0}",

                    FontSize = 22,

                    FontAttributes =
                        FontAttributes.Bold,

                    VerticalOptions =
                        LayoutOptions.Center
                };


                // =================================================
                // CALENDAR
                // =================================================

                var calendar = new Image
                {
                    Source =
                        "calendar.png",

                    WidthRequest = 24,
                    HeightRequest = 24,

                    HorizontalOptions =
                        LayoutOptions.End,

                    VerticalOptions =   
                        LayoutOptions.Center,

                    IsVisible = product.IsActive
                };


                var priceGrid =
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
                        }
                    };


                priceGrid.Add(
                    price,
                    0,
                    0);

                priceGrid.Add(
                    calendar,
                    2,
                    0);


                // =================================================
                // SUBSCRIBE
                // =================================================

                var subscribeButton =
                    new Button
                    {
                        Text =
                            isSubscribed
                                ? "✓  Subscribed"
                                : "Subscribe",

                        BackgroundColor =
                            isSubscribed
                                ? Color.FromArgb(
                                    "#EAF5EE")
                                : Colors.White,

                        BorderColor =
                            isSubscribed
                                ? Color.FromArgb(
                                    "#476F5F")
                                : Colors.Black,

                        BorderWidth = 1,

                        TextColor =
                            isSubscribed
                                ? Color.FromArgb(
                                    "#476F5F")
                                : Colors.Black,

                        CornerRadius = 12,

                        FontSize = 16,

                        FontAttributes =
                            FontAttributes.Bold,

                        Padding =
                            new Thickness(8, 0),

                        HeightRequest =
                            ActionHeight,

                        HorizontalOptions =
                            LayoutOptions.Fill,

                        VerticalOptions =
                            LayoutOptions.Center
                    };


                // =================================================
                // ADD / QUANTITY
                // =================================================

                var addOrQuantity =
                    new Grid();

                addOrQuantity.Add(
                    addButton);

                addOrQuantity.Add(
                    quantityLayout);

                addButton.IsVisible =
                    !isAdded;

                quantityLayout.IsVisible =
                    isAdded;


                // =================================================
                // ACTION GRID
                // =================================================

                var actionGrid =
                    new Grid
                    {
                        ColumnSpacing = 10,

                        HeightRequest =
                            ActionHeight,

                        HorizontalOptions =
                            LayoutOptions.Fill,

                        VerticalOptions =
                            LayoutOptions.Center,

                        ColumnDefinitions =
                        {
                            new ColumnDefinition
                            {
                                Width =
                                    GridLength.Star
                            },

                            new ColumnDefinition
                            {
                                Width =
                                    GridLength.Star
                            }
                        }
                    };


                actionGrid.Add(
                    subscribeButton,
                    0,
                    0);

                actionGrid.Add(
                    addOrQuantity,
                    1,
                    0);


                // =================================================
                // DELIVERY
                // =================================================

                DateTime defaultDeliveryDate =
                    DeliveryHelper
                        .GetMinimumEditableDeliveryDate();

                int? overrideQuantity =
                    GetOverrideQuantity(
                        product.Name,
                        defaultDeliveryDate);

                string deliveryText;

                if (overrideQuantity.HasValue &&
                    overrideQuantity.Value == 0)
                {
                    deliveryText =
                        $"Delivery skipped for {GetOrdinalDate(defaultDeliveryDate)}";
                }
                else
                {
                    deliveryText =
                        $"Delivery for {GetOrdinalDate(defaultDeliveryDate)}";
                }


                var deliveryLabel =
                    new Label
                    {
                        Text = deliveryText,

                        HorizontalOptions =
                            LayoutOptions.End,

                        TextColor =
                            Colors.Gray,

                        FontSize = 12
                    };


                // =========================================
                // PRODUCT CARD CONTENT
                // =========================================

                var cardContent = new VerticalStackLayout
                {
                    Spacing = 12
                };

                // Product image and details
                cardContent.Children.Add(topGrid);

                // Product price and calendar
                cardContent.Children.Add(priceGrid);


                // =========================================
                // ACTIVE PRODUCT
                // =========================================

                if (product.IsActive)
                {
                    // Show Subscribe and Add buttons
                    cardContent.Children.Add(actionGrid);

                    // Show delivery information
                    cardContent.Children.Add(deliveryLabel);
                }


                // =========================================
                // INACTIVE PRODUCT
                // =========================================

                else
                {
                    Label unavailableText = new Label
                    {
                        Text = "Product is Currently Unavailable",

                        FontSize = 14,

                        FontAttributes = FontAttributes.Bold,

                        TextColor = Color.FromArgb("#D9534F"),

                        HorizontalTextAlignment = TextAlignment.Center,

                        VerticalTextAlignment = TextAlignment.Center
                    };

                    Border unavailableBorder = new Border
                    {
                        BackgroundColor = Color.FromArgb("#FDECEC"),

                        StrokeThickness = 0,

                        StrokeShape = new RoundRectangle
                        {
                            CornerRadius = 10
                        },

                        Padding = new Thickness(12, 10),

                        Content = unavailableText
                    };

                    cardContent.Children.Add(unavailableBorder);
                }



                // =================================================
                // PRODUCT CARD
                // =================================================

                var card =
                    new Border
                    {
                        Margin =
                            new Thickness(0, 6),

                        Padding =
                            new Thickness(12),

                        HorizontalOptions =
                            LayoutOptions.Fill,

                        BackgroundColor =
                            Colors.White,

                        Stroke =
                            Color.FromArgb("#E5E5E5"),

                        StrokeShape =
                            new RoundRectangle
                            {
                                CornerRadius =
                                    new CornerRadius(20)
                            },

                        Content =
                            cardContent
                    };


                // =================================================
                // QR ICON ON CARD
                // =================================================

                var qrProductButton =
                    new Image
                    {
                        Source =
                            "qr.png",

                        WidthRequest = 24,

                        HeightRequest = 24,

                        Aspect =
                            Aspect.AspectFit,

                        HorizontalOptions =
                            LayoutOptions.End,

                        VerticalOptions =
                            LayoutOptions.Start,

                        Margin = new Thickness(0, 20, 20, 0),


                    };


                var qrProductTap =
                    new TapGestureRecognizer();


                qrProductTap.Tapped +=
                    async (_, _) =>
                    {
                        ShowProductQrPopup(product);
                    };


                qrProductButton
                    .GestureRecognizers
                    .Add(qrProductTap);


                // =================================================
                // PUT QR ICON ON TOP-RIGHT
                // =================================================

                var cardWithQr =
                    new Grid();

                cardWithQr.Add(
                    card);

                cardWithQr.Add(
                    qrProductButton);


                // =================================================
                // OPEN PRODUCT DETAILS
                // =================================================

                var topGridTap =
                    new TapGestureRecognizer();


                topGridTap.Tapped +=
                    async (_, _) =>
                    {
                        await Navigation.PushAsync(
               new ProductDetailsPage(
                   product.ProductId,
                        product.Name,
                            quantity,
                            isAdded));
                    };


                topGrid
                    .GestureRecognizers
                    .Add(topGridTap);


                // =================================================
                // SUBSCRIBE
                // =================================================

                subscribeButton.Clicked +=
                    async (_, _) =>
                    {
                        await Navigation.PushAsync(
                            new SubscriptionPage(
                                product.ProductId,
                                product.Name,
                                product.Unit,
                                product.ProductImage,
                                product.MRP));
                    };


                // =================================================
                // CALENDAR
                // =================================================

                var calendarTap =
                    new TapGestureRecognizer();


                calendarTap.Tapped +=
                    async (_, _) =>
                    {
                        await Navigation.PushAsync(
                            new CalendarPage(
                                product.Name,
                                product.Unit,
                                product.ProductImage,
                                product.MRP,

                                selectedDate =>
                                {
                                    int? overrideQuantity =
                                        GetOverrideQuantity(
                                            product.Name,
                                            selectedDate);

                                    if (overrideQuantity.HasValue)
                                    {
                                        if (overrideQuantity.Value == 0)
                                        {
                                            deliveryLabel.Text =
                                                $"Delivery skipped for {GetOrdinalDate(selectedDate)}";
                                        }
                                        else
                                        {
                                            deliveryLabel.Text =
                                                $"Delivery for {GetOrdinalDate(selectedDate)}";
                                        }
                                    }
                                    else
                                    {
                                        deliveryLabel.Text =
                                            $"Delivery for {GetOrdinalDate(selectedDate)}";
                                    }
                                }));
                    };


                calendar
                    .GestureRecognizers
                    .Add(calendarTap);


                return cardWithQr;
            }
            catch (Exception ex)
            {
                _ = DisplayAlert(
                    "CreateProductCard Error",
                    ex.ToString(),
                    "OK");

                return null;
            }
        }


        // =========================================================
        // PRODUCT QR POPUP
        // =========================================================

        private void OnQrCloseClicked(
            object? sender,
            EventArgs e)
        {
            qrPopupOverlay.IsVisible = false;

            // Clear only the QR visual.
            // Product cards and their scroll position are untouched.
            qrCodeContainer.Children.Clear();
        }



        private void ShowProductQrPopup(Product product)
        {
            string qrData =
                $"PRODUCT NAME: {product.Name}\n" +
                $"SHELF LIFE: {product.ShelfLife}\n" +
                $"UNIT: {product.Unit}\n" +
                $"MRP: \u20B9{product.MRP:0.00}";

            // STEP 1: Print the complete QR data.
            System.Diagnostics.Debug.WriteLine(
                $"Complete QR data:\n{qrData}");

            // STEP 2: Check the rupee symbol.
            int mrpIndex = qrData.IndexOf("MRP: ", StringComparison.Ordinal) + 5;

            System.Diagnostics.Debug.WriteLine(
                $"Rupee character code: {(int)qrData[mrpIndex]}");

            // STEP 3: Generate the QR code.
            var barcode = new BarcodeGeneratorView
            {
                Format = BarcodeFormat.QrCode,
                Value = qrData,
                CharacterSet = "UTF-8",
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                WidthRequest = 220,
                HeightRequest = 220
            };

            qrCodeContainer.Children.Clear();
            qrCodeContainer.Children.Add(barcode);

            qrPopupOverlay.IsVisible = true;
        }
        // =========================================================
        // QR SCANNER PAGE
        // =========================================================

        private async void OnScanQrTapped(
            object? sender,
            TappedEventArgs e)
        {
            try
            {
                await Navigation.PushAsync(
                    new QRScannerPage());
            }
            catch (Exception ex)
            {
                await DisplayAlert(
                    "QR Scanner",
                    ex.Message,
                    "OK");
            }
        }


        // =========================================================
        // CAPTION
        // =========================================================

        private static Border CreateCaption(
            string text,
            string backgroundColor)
        {
            var label =
                new Label
                {
                    Text = text,

                    FontSize = 13,

                    TextColor =
                        Colors.Gray,

                    HorizontalTextAlignment =
                        TextAlignment.Center,

                    VerticalTextAlignment =
                        TextAlignment.Center,

                    HorizontalOptions =
                        LayoutOptions.Fill,

                    VerticalOptions =
                        LayoutOptions.Center,

                    LineBreakMode =
                        LineBreakMode.TailTruncation,

                    MaxLines = 1
                };


            return new Border
            {
                BackgroundColor =
                    Color.FromArgb(
                        backgroundColor),

                StrokeThickness = 0,

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(12)
                    },

                Padding =
                    new Thickness(8, 7),

                HorizontalOptions =
                    LayoutOptions.Fill,

                Content = label
            };
        }


        // =========================================================
        // CHECK SUBSCRIPTION
        // =========================================================


        private bool IsProductSubscribed(string productId)
        {
            return _subscribedProductIds.Contains(productId);
        }

        // =========================================================
        // SUBSCRIBED QUANTITY
        // =========================================================

        private int GetSubscribedQuantity(
            string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return 1;
                }

                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<
                        List<SubscriptionData>>(
                            App_Dummy_Prop.subscribe_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive =
                                    true
                            });

                if (subscriptions == null)
                {
                    return 1;
                }

                SubscriptionData? subscription =
                    subscriptions.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison
                                    .OrdinalIgnoreCase));

                if (subscription == null)
                {
                    return 1;
                }

                return subscription.subscribe;
            }
            catch
            {
                return 1;
            }
        }


        // =========================================================
        // OVERRIDE QUANTITY
        // =========================================================

        private int? GetOverrideQuantity(
            string productName,
            DateTime date)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.override_json))
                {
                    return null;
                }

                List<SubscriptionOverride>? overrides =
                    JsonSerializer.Deserialize<
                        List<SubscriptionOverride>>(
                            App_Dummy_Prop.override_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive =
                                    true
                            });

                if (overrides == null)
                {
                    return null;
                }

                string selectedDate =
                    date.ToString("yyyy-MM-dd");

                SubscriptionOverride? existing =
                    overrides.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison
                                    .OrdinalIgnoreCase)
                            &&
                            x.Date == selectedDate);

                if (existing == null)
                {
                    return null;
                }

                return existing.TotalQty;
            }
            catch
            {
                return null;
            }
        }


        // =========================================================
        // REFRESH
        // =========================================================

        private async void ProductsRefreshView_Refreshing(
            object? sender,
            EventArgs e)
        {
            try
            {
                await ProductLoading();
            }
            finally
            {
                productsRefreshView.IsRefreshing =
                    false;
            }
        }


        // =========================================================
        // ORDINAL DATE
        // =========================================================

        private string GetOrdinalDate(
            DateTime date)
        {
            int day = date.Day;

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
                $"{day}{suffix} {date:MMM}";
        }
    }
}