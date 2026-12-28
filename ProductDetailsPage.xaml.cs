using FreshFarm.Database;
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Pages.Common.Controls;
using MauiAppMVVMDEMO.Pages.Common.Controls;
using MauiAppMVVMDEMO.Pages.ProductPages;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using System.Text.Json;
using System.Text.Json.Serialization;



namespace MauiAppMVVMDEMO.Pages;

public partial class ProductDetailsPage : ContentPage
{
   


    // =========================================================
    // VARIABLES
    // =========================================================

    private readonly string _productName;

    private readonly string _ProductId;


    private bool _isSubscribed = false;
    private bool _isSubscriptionPaused = false;

    private readonly Action<bool>? _subscriptionChanged;

    private Product? _product;

    private readonly Conn_Helper _connHelper = new();

    private Entry? _quantityEntry;

    private Label? _quantityLabel;

    private Grid? _actionButtons;

    private Button? _subscribeButton;

    private Button? _addButton;

    private Grid? _quantityControl;

    private int _quantity = 1;

    private bool _isAdded = false;


    // =========================================================
    // UI CONSTANTS
    // =========================================================

    private const double ActionHeight = 48;

    private const int ActionCornerRadius = 12;

    private const double ActionSpacing = 10;

    private const double CardHorizontalPadding = 22;

    private const double CardVerticalPadding = 24;


    // =========================================================
    // 4-ARGUMENT CONSTRUCTOR
    // =========================================================

    public ProductDetailsPage(
     string ProductId,
     string productName,
     int qty,
     bool isAdded,
     Action<bool>? subscriptionChanged = null)
    {
        InitializeComponent();

        _productName = productName;
        _ProductId = ProductId;

        _quantity = Math.Max(0, qty);
        _isAdded = isAdded;

        _subscriptionChanged = subscriptionChanged;

        BuildPage();

        _ = LoadProductAsync();
    }

    // =========================================================
    // APPEARING
    // =========================================================

    protected override void OnAppearing()
    {
        base.OnAppearing();

        UpdateSubscribeButton();
    }


    // =========================================================
    // 2-ARGUMENT CONSTRUCTOR
    // =========================================================

    public ProductDetailsPage(
     string productId,
     string productName,
     int qty)
     : this(
         productId,
         productName,
         qty,
         qty > 0,
         null)
    {
    }

    // =========================================================
    // BUILD PAGE
    // =========================================================

    private void BuildPage()
    {
        slMain.Children.Clear();

        slMain.Children.Add(
            CreateLoadingView());
    }


    // =========================================================
    // LOAD PRODUCT
    // =========================================================


    private async Task LoadProductAsync()
    {
        try
        {
            const string sql = """
        SELECT TOP (1)
            CONVERT(nvarchar(50), P.ProductId) AS ProductId,
            CONVERT(nvarchar(50), P.CategoryId) AS CategoryId,
            CONVERT(nvarchar(50), P.UnitId) AS UnitId,

            C.CategoryName AS CategoryName,
            P.ProductName AS Name,
            P.IsActive AS IsActive,

            COALESCE(NULLIF(U.UnitSymbol, ''), U.UnitName, '') AS Unit,

            CASE
                WHEN P.ShelfLifeDays IS NULL THEN ''
                ELSE CONCAT(P.ShelfLifeDays, ' Days Shelf Life')
            END AS ShelfLife,

            COALESCE(P.Caption1, '') AS Caption1,
            COALESCE(P.Caption2, '') AS Caption2,
            COALESCE(P.Description, '') AS Description,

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
            ON IMG.ImageId =
               TRY_CONVERT(uniqueidentifier, PI.ImageId)

        LEFT JOIN dbo.APP_ImageDetails AS ID
            ON TRY_CONVERT(uniqueidentifier, ID.ImageId) =
               TRY_CONVERT(uniqueidentifier, PI.ImageId)

        WHERE P.ProductId = @ProductId

        ORDER BY P.I_Id ASC;
        """;


            // =====================================================
            // LOAD PRODUCT FROM SQL
            // =====================================================

            _product =
  await _connHelper.QuerySingleOrDefaultAsync<Product>(
      sql,
      new { ProductId = _ProductId });

            // =====================================================
            // CHECK PRODUCT
            // =====================================================

            if (_product == null)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    slMain.Children.Clear();
                    slMain.Children.Add(CreateNotFoundView());
                });

                return;
            }

            
            // =========================================
            // LOAD SUBSCRIPTION AND ADD QUANTITY
            // =========================================

            if (_product.IsActive)
            {
                await LoadSubscriptionStatusAsync();

                int activeProductAddQuantity =
                    await AddHelper.GetAddQuantityAsync(_productName);

                if (activeProductAddQuantity > 0)
                {
                    _quantity = activeProductAddQuantity;
                    _isAdded = true;
                }
                else
                {
                    _quantity = 1;
                    _isAdded = false;
                }
            }
            else
            {
                _isSubscribed = false;
                _isSubscriptionPaused = false;

                _quantity = 0;
                _isAdded = false;
            }

            // =====================================================
            // LOAD ADD QUANTITY FROM SQL
            // =====================================================

            int savedAddQuantity =
                await AddHelper.GetAddQuantityAsync(_productName);


            if (savedAddQuantity > 0)
            {
                _quantity = savedAddQuantity;
                _isAdded = true;
            }
            else
            {
                _quantity = 1;
                _isAdded = false;
            }


            // =====================================================
            // BUILD PRODUCT DETAILS UI
            // =====================================================

            MainThread.BeginInvokeOnMainThread(() =>
            {
                slMain.Children.Clear();

                slMain.Children.Add(CreateRootGrid());

                UpdateSubscribeButton();
            });
        }
        catch (Exception ex)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                slMain.Children.Clear();

                slMain.Children.Add(CreateErrorView(ex.Message));
            });
        }
    }



    // =========================================================
    // LOADING VIEW
    // =========================================================

    private View CreateLoadingView()
    {
        return new VerticalStackLayout
        {
            Padding =
                new Thickness(24, 80),

            Spacing = 16,

            HorizontalOptions =
                LayoutOptions.Center,

            Children =
            {
                new ActivityIndicator
                {
                    IsRunning = true,

                    Color =
                        Color.FromArgb("#2D7D46")
                },

                new Label
                {
                    Text =
                        "Loading product details...",

                    TextColor =
                        Colors.Gray
                }
            }
        };
    }


    // =========================================================
    // NOT FOUND VIEW
    // =========================================================

    private View CreateNotFoundView()
    {
        return new VerticalStackLayout
        {
            Padding =
                new Thickness(24, 80),

            Spacing = 12,

            HorizontalOptions =
                LayoutOptions.Center,

            Children =
            {
                new Label
                {
                    Text =
                        "Product not found",

                    FontSize = 20,

                    FontAttributes =
                        FontAttributes.Bold
                },

                new Label
                {
                    Text =
                        "Please return to the product list and select a product again.",

                    HorizontalTextAlignment =
                        TextAlignment.Center
                },

                CreateOutlineButton(
                    "Go back",
                    async (_, _) =>
                        await GoBackAsync())
            }
        };
    }


    // =========================================================
    // ERROR VIEW
    // =========================================================

    private View CreateErrorView(
        string message)
    {
        return new VerticalStackLayout
        {
            Padding =
                new Thickness(24, 80),

            Spacing = 12,

            HorizontalOptions =
                LayoutOptions.Center,

            Children =
            {
                new Label
                {
                    Text =
                        "Unable to load product details",

                    FontSize = 20,

                    FontAttributes =
                        FontAttributes.Bold
                },

                new Label
                {
                    Text = message,

                    TextColor =
                        Colors.Gray,

                    HorizontalTextAlignment =
                        TextAlignment.Center
                },

                CreateOutlineButton(
                    "Try again",
                    async (_, _) =>
                        await LoadProductAsync())
            }
        };
    }


    // =========================================================
    // ROOT GRID
    // =========================================================

    private Grid CreateRootGrid()
    {
        Grid root = new()
        {
            RowDefinitions =
            {
                new RowDefinition
                {
                    Height =
                        new GridLength(310)
                },

                new RowDefinition
                {
                    Height =
                        GridLength.Auto
                }
            },

            BackgroundColor =
                Colors.White
        };


        root.Add(
            CreateTopGrid(),
            0,
            0);


        root.Add(
            CreateBottomGrid(),
            0,
            1);


        return root;
    }


    private async Task LoadSubscriptionStatusAsync()
    {
        string credentialId =
            Preferences.Get("CredentialId", string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(credentialId) ||
            _product == null)
        {
            _isSubscribed = false;
            _isSubscriptionPaused = false;
            return;
        }

        string sql = @"
        SELECT TOP (1)
            IsPaused
        FROM dbo.Subscriptions
        WHERE CredentialId = @CredentialId
          AND ProductId = @ProductId
          AND Status = 'Active'
        ORDER BY CreatedDate DESC;
    ";

        var subscription =
            await _connHelper.QuerySingleOrDefaultAsync<dynamic>(
                sql,
                new
                {
                    CredentialId = credentialId,
                    ProductId = _product.ProductId
                });

        _isSubscribed = subscription != null;

        _isSubscriptionPaused =
            subscription != null &&
            Convert.ToBoolean(subscription.IsPaused);
    }



    // =========================================================
    // TOP GRID
    // =========================================================

    private Grid CreateTopGrid()
    {
        Grid top = new()
        {
            BackgroundColor =
                Color.FromArgb("#F3F8F3")
        };


        Image image = new()
        {
            Source = _product!.ProductImage ??
        (!string.IsNullOrWhiteSpace(_product.Image)
            ? ImageSource.FromFile(_product.Image)
            : null),

            Aspect = Aspect.AspectFit,

            Margin = new Thickness(50, 45, 50, 20)
        };


        top.Children.Add(image);


        UniversalBackButton backButton = new()
        {
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12, 12, 0, 0)
        };


        top.Children.Add(
            backButton);


        return top;
    }


    // =========================================================
    // BOTTOM CONTENT
    // =========================================================

    private View CreateBottomGrid()
    {
        Color green =
            Color.FromArgb("#2D7D46");


        VerticalStackLayout content =
            new()
            {
                Padding =
                    new Thickness(
                        CardHorizontalPadding,
                        CardVerticalPadding,
                        CardHorizontalPadding,
                        30),

                Spacing = 15
            };


        // =====================================================
        // PRODUCT NAME
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    _product!.Name,

                FontSize = 25,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Color.FromArgb("#202020")
            });


        // =====================================================
        // UNIT / SHELF LIFE
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    $"{_product.Unit}  •  {_product.ShelfLife}",

                FontSize = 14,

                TextColor =
                    Colors.Gray
            });


        // =====================================================
        // BADGES
        // =====================================================

        FlexLayout badges =
            new()
            {
                Direction =
                    FlexDirection.Row,

                Wrap =
                    FlexWrap.Wrap
            };


        badges.Children.Add(
            CreateBadge(
                _product.Caption1,
                green));


        badges.Children.Add(
            CreateBadge(
                _product.Caption2,
                green));


        content.Children.Add(
            badges);


        // =====================================================
        // DIVIDER
        // =====================================================

        content.Children.Add(
            new BoxView
            {
                HeightRequest = 1,

                BackgroundColor =
                    Color.FromArgb("#E5E5E5"),

                Margin =
                    new Thickness(0, 4)
            });


        // =====================================================
        // ABOUT
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    "About this product",

                FontSize = 17,

                FontAttributes =
                    FontAttributes.Bold
            });


        // =====================================================
        // DESCRIPTION
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    _product.Description,

                FontSize = 14,

                TextColor =
                    Color.FromArgb("#606060"),

                LineHeight = 1.35
            });


        // =====================================================
        // STATIC MRP
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    $"₹{_product.MRP:0}",

                FontSize = 22,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Color.FromArgb("#202020")
            });


        // =====================================================
        // DELIVERY TEXT
        // =====================================================

        content.Children.Add(
            new Label
            {
                Text =
                    "Delivery starts from tomorrow. You can manage or pause your subscription anytime.",

                FontSize = 13,

                TextColor =
                    Colors.Gray
            });


        // =========================================
        // ACTIVE PRODUCT ACTIONS
        // =========================================

        if (_product.IsActive)
        {
            content.Children.Add(
                new Label
                {
                    Text = "Delivery starts from tomorrow. You can manage or pause your subscription anytime.",

                    FontSize = 13,

                    TextColor = Colors.Gray
                });

            content.Children.Add(
                CreateActionButtons());
        }


        // =========================================
        // INACTIVE PRODUCT MESSAGE
        // =========================================

        else
        {
            content.Children.Add(
                new Border
                {
                    BackgroundColor = Color.FromArgb("#FDECEC"),

                    StrokeThickness = 0,

                    StrokeShape = new RoundRectangle
                    {
                        CornerRadius = 10
                    },

                    Padding = new Thickness(12, 10),

                    Content = new Label
                    {
                        Text = "Product is Currently Unavailable",

                        FontSize = 15,

                        FontAttributes = FontAttributes.Bold,

                        TextColor = Color.FromArgb("#D9534F"),

                        HorizontalTextAlignment = TextAlignment.Center
                    }
                });
        }



        return new ScrollView
        {
            Content = content
        };
    }


    // =========================================================
    // ACTION BUTTONS
    // =========================================================

    private View CreateActionButtons()
    {
        _actionButtons = new Grid
        {
            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Center,

            ColumnSpacing =
                ActionSpacing,

            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),

                new ColumnDefinition(GridLength.Star)
            }
        };


        // =====================================================
        // SUBSCRIBE
        // =====================================================

        _subscribeButton = new Button
        {
            Text = "Subscribe",

            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Fill,

            TextColor =
                Colors.Black,

            FontAttributes =
                FontAttributes.Bold,

            FontSize = 15,

            BackgroundColor =
                Colors.White,

            BorderColor =
                Colors.Black,

            BorderWidth = 1,

            CornerRadius =
                ActionCornerRadius,

            Padding =
                new Thickness(8, 0)
        };


        _subscribeButton.Clicked +=
            SubscribeClicked;


        _actionButtons.Add(
            _subscribeButton,
            0,
            0);


        // =====================================================
        // SECOND ACTION
        // =====================================================

        if (_isAdded)
        {
            _quantityControl =
                CreateQuantityControl();

            _actionButtons.Add(
                _quantityControl,
                1,
                0);
        }
        else
        {
            _addButton =
                CreateAddButton();

            _actionButtons.Add(
                _addButton,
                1,
                0);
        }


        return _actionButtons;
    }


    // =========================================================
    // UPDATE SUBSCRIBE BUTTON
    // =========================================================


    private void UpdateSubscribeButton()
    {
        if (_subscribeButton == null)
            return;

        _subscribeButton.Text = _isSubscribed
            ? " ✓ Subscribed"
            : "Subscribe";

        _subscribeButton.BackgroundColor = Colors.Green;
        _subscribeButton.TextColor = Colors.White;
        _subscribeButton.BorderColor = Colors.Green;
        _subscribeButton.IsEnabled = true;
    }


    // =========================================================
    // CREATE ADD BUTTON
    // =========================================================

    private Button CreateAddButton()
    {
        Button addButton = new()
        {
            Text = "Add",

            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Center,

            TextColor =
                Colors.White,

            FontAttributes =
                FontAttributes.Bold,

            FontSize = 15,

            BackgroundColor =
                Colors.Black,

            CornerRadius =
                ActionCornerRadius,

            Padding =
                new Thickness(8, 0)
        };


        addButton.Clicked +=
            AddClicked;


        return addButton;
    }


    // =========================================================
    // ADD CLICKED
    // =========================================================

    // =========================================================
    // ADD CLICKED
    // =========================================================

    private async void AddClicked(
        object? sender,
        EventArgs e)
    {
        if (_actionButtons == null)
            return;


        // =====================================================
        // SET INITIAL QUANTITY
        // =====================================================

        _quantity = 1;
        _isAdded = true;


        // =====================================================
        // SAVE ADD QUANTITY TO SQL
        // =====================================================

        await AddHelper.SetAddQuantityAsync(
            _productName,
            _quantity,
            DeliveryHelper.GetMinimumEditableDeliveryDate());


        // =====================================================
        // REMOVE ADD BUTTON
        // =====================================================

        if (_addButton != null)
        {
            _actionButtons.Remove(_addButton);
            _addButton = null;
        }


        // =====================================================
        // CREATE QUANTITY CONTROL
        // =====================================================

        _quantityControl = CreateQuantityControl();


        // =====================================================
        // ADD QUANTITY CONTROL
        // =====================================================

        _actionButtons.Add(
            _quantityControl,
            1,
            0);
    }

    // =========================================================
    // QUANTITY CONTROL
    // =========================================================

    private Grid CreateQuantityControl()
    {
        Grid control = new()
        {
            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Center,

            ColumnSpacing =
                6,

            ColumnDefinitions =
            {
               new ColumnDefinition(new GridLength(0.7, GridUnitType.Star)),
        new ColumnDefinition(new GridLength(1.6, GridUnitType.Star)),
        new ColumnDefinition(new GridLength(0.7, GridUnitType.Star))
            } };


        // =====================================================
        // MINUS BUTTON
        // =====================================================

        Button minusButton =
            CreateQuantityButton("−");


        minusButton.Clicked += async (_, _) =>
        {
            CloseQuantityEditor();


            if (_quantity > 1)
            {
                _quantity--;

                _isAdded = true;


                AddHelper.SetAddQuantityAsync(
                    _productName,
                    _quantity,
                    DeliveryHelper.GetMinimumEditableDeliveryDate());


                UpdateQuantityDisplay();
            }
            else
            {
                // =============================================
                // 1 → 0
                // =============================================

                _quantity = 0;

                _isAdded = false;


                AddHelper.RemoveAddAsync(
                    _productName);


                ShowAddButton();
            }
        };


        control.Add(
            minusButton,
            0,
            0);


        // =====================================================
        // QUANTITY CONTAINER
        // =====================================================

        Grid quantityContainer = new()
        {
            WidthRequest = 50,

            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Fill
        };


        // =====================================================
        // QUANTITY LABEL
        // =====================================================

        _quantityLabel = new Label
        {
            Text =
                _quantity.ToString(),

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

            LineBreakMode =
                LineBreakMode.NoWrap
        };


        // =====================================================
        // QUANTITY ENTRY
        // =====================================================

        _quantityEntry = new Entry
        {
            Text =
                _quantity.ToString(),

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

            WidthRequest = 50,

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


        // =====================================================
        // HANDLER CHANGED
        // =====================================================

        _quantityEntry.HandlerChanged += (_, _) =>
        {
#if ANDROID

            var editText =
                _quantityEntry.Handler?.PlatformView
                as Android.Widget.EditText;


            if (editText != null)
            {
                editText.InputType =
                    Android.Text.InputTypes.ClassNumber;

                editText.KeyListener =
                    Android.Text.Method.DigitsKeyListener
                        .GetInstance("0123456789");
            }

#endif


#if WINDOWS

            var textBox =
                _quantityEntry.Handler?.PlatformView
                as Microsoft.UI.Xaml.Controls.TextBox;


            if (textBox != null)
            {
                textBox.SelectionHighlightColor =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(
                        Microsoft.UI.Colors.Transparent);


                textBox.BeforeTextChanging += (_, args) =>
                {
                    string text =
                        args.NewText ?? string.Empty;


                    if (!text.All(c =>
                        c >= '0' &&
                        c <= '9'))
                    {
                        args.Cancel = true;
                    }
                };
            }

#endif
        };


        // =====================================================
        // LABEL TAP → ENTRY
        // =====================================================

        _quantityLabel.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command =
                    new Command(() =>
                    {
                        if (_quantityEntry == null ||
                            _quantityLabel == null)
                            return;


                        _quantityLabel.IsVisible =
                            false;


                        _quantityEntry.IsVisible =
                            true;


                        _quantityEntry.Text =
                            _quantity.ToString();


                        _quantityEntry.Focus();


                        _quantityEntry.CursorPosition =
                            _quantityEntry.Text?.Length ?? 0;
                    })
            });


        // =====================================================
        // ENTRY TEXT CHANGED
        // =====================================================

        _quantityEntry.TextChanged += (_, e) =>
        {
            string text =
                e.NewTextValue ?? string.Empty;


            if (string.IsNullOrEmpty(text))
                return;


            if (text.Any(
                c => c < '0' ||
                     c > '9'))
                return;


            if (int.TryParse(
                text,
                out int newQuantity))
            {
                if (newQuantity > 0)
                {
                    _quantity = newQuantity;

                    _isAdded = true;
                }
            }
        };


        // =====================================================
        // ENTRY COMPLETED
        // =====================================================

        _quantityEntry.Completed += (_, _) =>
        {
            CommitQuantityEdit();
        };


        // =====================================================
        // ENTRY UNFOCUSED
        // =====================================================

        _quantityEntry.Unfocused += (_, _) =>
        {
            CommitQuantityEdit();
        };


        // =====================================================
        // ADD LABEL AND ENTRY
        //
        // IMPORTANT:
        // EACH VIEW IS ADDED ONLY ONCE
        // =====================================================

        quantityContainer.Add(
            _quantityLabel);


        quantityContainer.Add(
            _quantityEntry);


        // =====================================================
        // ADD QUANTITY CONTAINER
        // =====================================================

        control.Add(
            quantityContainer,
            1,
            0);


        // =====================================================
        // PLUS BUTTON
        // =====================================================

        Button plusButton =
            CreateQuantityButton("+");


        plusButton.Clicked += async(_, _) =>
        {
            CloseQuantityEditor();


            _quantity++;


            _isAdded = true;


            AddHelper.SetAddQuantityAsync(
                _productName,
                _quantity,
                DeliveryHelper.GetMinimumEditableDeliveryDate());


            UpdateQuantityDisplay();
        };


        control.Add(
            plusButton,
            2,
            0);


        return control;
    }


    // =========================================================
    // COMMIT QUANTITY EDIT
    // =========================================================

    private void CommitQuantityEdit()
    {
        if (_quantityEntry == null ||
            _quantityLabel == null)
            return;


        string text =
            _quantityEntry.Text?.Trim()
            ?? string.Empty;


        if (string.IsNullOrWhiteSpace(text))
        {
            _quantity = 1;
        }
        else if (int.TryParse(
            text,
            out int value))
        {
            _quantity =
                value <= 0
                    ? 1
                    : value;
        }
        else
        {
            _quantity = 1;
        }


        _isAdded = true;


        AddHelper.SetAddQuantityAsync(
            _productName,
            _quantity,
            DeliveryHelper.GetMinimumEditableDeliveryDate());


        _quantityLabel.Text =
            _quantity.ToString();


        _quantityEntry.Text =
            _quantity.ToString();


        _quantityEntry.IsVisible =
            false;


        _quantityLabel.IsVisible =
            true;
    }


    // =========================================================
    // CLOSE QUANTITY EDITOR
    // =========================================================

    private void CloseQuantityEditor()
    {
        if (_quantityEntry == null ||
            !_quantityEntry.IsVisible)
            return;


        CommitQuantityEdit();
    }


    // =========================================================
    // QUANTITY BUTTON
    // =========================================================

    private static Button CreateQuantityButton(
        string text)
    {
        return new Button
        {
            Text = text,

            FontSize = 18,

            TextColor =
                Colors.White,

            BackgroundColor =
                Colors.Black,

            CornerRadius =
                ActionCornerRadius,

            HeightRequest =
                ActionHeight,

            HorizontalOptions =
                LayoutOptions.Fill,

            VerticalOptions =
                LayoutOptions.Fill,

            Padding =
                new Thickness(0)
        };
    }


    // =========================================================
    // UPDATE QUANTITY DISPLAY
    // =========================================================

    private void UpdateQuantityDisplay()
    {
        if (_quantityLabel != null)
        {
            _quantityLabel.Text =
                _quantity.ToString();
        }


        if (_quantityEntry != null)
        {
            _quantityEntry.Text =
                _quantity.ToString();
        }
    }


    // =========================================================
    // SHOW ADD BUTTON
    // =========================================================

    private void ShowAddButton()
    {
        if (_actionButtons == null)
            return;


        _isAdded = false;


        // =====================================================
        // REMOVE QUANTITY CONTROL
        // =====================================================

        if (_quantityControl != null)
        {
            _actionButtons.Remove(
                _quantityControl);

            _quantityControl = null;
        }


        // =====================================================
        // CREATE ADD BUTTON
        // =====================================================

        _addButton =
            CreateAddButton();


        // =====================================================
        // ADD BUTTON BACK
        // =====================================================

        _actionButtons.Add(
            _addButton,
            1,
            0);
    }


    // =========================================================
    // BACK
    // =========================================================

    private async Task GoBackAsync()
    {
        await Navigation.PopAsync();
    }


    // =========================================================
    // SUBSCRIBE
    // =========================================================



    private async void SubscribeClicked(object sender, EventArgs e)
    {
        try
        {
            if (_product == null)
                return;

            await Navigation.PushAsync(
                new SubscriptionPage(
                    _product.ProductId,
                    _product.Name,
                    _product.Unit,
                    _product.ProductImage,
                    _product.MRP
                )
            );
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Subscription Error",
                ex.Message,
                "OK"
            );
        }
    }
    // =========================================================
    // BADGE
    // =========================================================

    private View CreateBadge(
        string text,
        Color color)
    {
        return new Frame
        {
            Padding =
                new Thickness(
                    10,
                    5),

            Margin =
                new Thickness(
                    0,
                    0,
                    8,
                    4),

            BackgroundColor =
                Color.FromArgb("#E8F4EA"),

            BorderColor =
                Colors.Transparent,

            CornerRadius = 14,

            Content =
                new Label
                {
                    Text = text,

                    FontSize = 12,

                    TextColor = color
                }
        };
    }


    // =========================================================
    // OUTLINE BUTTON
    // =========================================================

    private Button CreateOutlineButton(
        string text,
        EventHandler clicked)
    {
        Button button = new()
        {
            Text = text,

            TextColor =
                Color.FromArgb("#2D7D46"),

            BackgroundColor =
                Colors.Transparent,

            BorderColor =
                Color.FromArgb("#2D7D46"),

            BorderWidth = 1,

            CornerRadius = 8
        };


        button.Clicked += clicked;


        return button;
    }


    // =========================================================
    // HARDWARE BACK BUTTON
    // =========================================================    

    protected override bool OnBackButtonPressed()
    {
        return base.OnBackButtonPressed();
    }
}




