using Dapper;
using MauiAppMVVMDEMO.Helper;
using MauiAppMVVMDEMO.Pages;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using System;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages;

public partial class AdminDashboardPage : ContentPage
{
    private readonly Login_Helper _loginHelper;

    private Guid _currentOrderId;




    // =====================================================
    // CONSTRUCTOR
    // =====================================================

    public AdminDashboardPage()
    {
        InitializeComponent();

        // Page 1 -> Page 2: View Order Details
        OrdersContent.ViewDetailsRequested = async (orderId) =>
        {
            OrdersContent.IsVisible = false;
            EditOrderContent.IsVisible = false;

            _currentOrderId = orderId;

            await OrderDetailsContent.LoadOrderAsync(orderId);

            OrderDetailsContent.IsVisible = true;
        };

        // Page 2 -> Page 1: Back to Orders
        OrderDetailsContent.BackRequested = () =>
        {
            OrderDetailsContent.IsVisible = false;
            OrdersContent.IsVisible = true;
        };

        // Page 2 -> Page 3: Edit Order
        OrderDetailsContent.EditRequested = async (orderId) =>
        {
            _currentOrderId = orderId;

            OrderDetailsContent.IsVisible = false;

            await EditOrderContent.LoadOrderAsync(orderId);

            EditOrderContent.IsVisible = true;
        };

        // Page 3 -> Page 2: Discard / Back
        EditOrderContent.BackRequested = async () =>
        {
            EditOrderContent.IsVisible = false;

            await OrderDetailsContent.LoadOrderAsync(_currentOrderId);

            OrderDetailsContent.IsVisible = true;
        };

        // Page 3 -> Page 2: After Save
        EditOrderContent.SavedRequested = async (orderId) =>
        {
            _currentOrderId = orderId;

            EditOrderContent.IsVisible = false;

            await OrderDetailsContent.LoadOrderAsync(orderId);

            OrderDetailsContent.IsVisible = true;
        };

        SubscriptionsContent.ManageSubscriptionRequested =
    ShowManageSubscriptionAsync;

        ManageSubscriptionContent.BackRequested =
    ShowSubscriptionsFromManage;

        _loginHelper = new Login_Helper();

        // Load admin name.
        AdminNameLabel.Text =
            Preferences.Get("UserName", "Admin User");

        // Apply saved theme.
        ApplySavedTheme();

        UpdateThemeButton();

        // Connect Users Back button to Dashboard.
        UsersContent.BackToDashboard = ShowDashboard;

        UsersContent.EditUserRequested = ShowEditUserAsync;

        UsersContent.AddUserRequested = ShowAddUserAsync;

        EditContent.BackToUsers = ShowUsers;

        AddUserContent.BackToUsers = ShowUsersAsync;

        // =========================================
        // CONNECT PRODUCTS TO ADD PRODUCT
        // =========================================

        ProductsContent.AddProductRequested += OnAddProductRequested;
        
        ProductsContent.EditProductRequested += OnEditProductRequested;

        EditProductContent.CancelRequested += OnEditProductCancelled;

        EditProductContent.ProductUpdated += OnProductUpdated;

        AddProductContent.CancelRequested += OnAddProductCancelled;

        AddProductContent.ProductSaved += OnProductSaved;


        // Show Dashboard initially.
        ShowDashboard();
    }

    // =====================================================
    // OPEN EDIT PRODUCT
    // =====================================================

    private async void OnEditProductRequested(string productId)
    {
        await ShowEditProductAsync(productId);
    }


    // =====================================================
    // SHOW EDIT PRODUCT CONTENT
    // =====================================================

    private async Task ShowEditProductAsync(string productId)
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;

        EditProductContent.IsVisible = true;
        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;


        SetSidebarSelection("Products");

        await EditProductContent.LoadProductAsync(productId);
    }


    // =====================================================
    // CANCEL EDIT PRODUCT
    // =====================================================

    private async void OnEditProductCancelled(
        object? sender,
        EventArgs e)
    {
        await ShowProductsAsync();
    }


    // =====================================================
    // PRODUCT UPDATED SUCCESSFULLY
    // =====================================================

    private async void OnProductUpdated(
        object? sender,
        EventArgs e)
    {
        await ShowProductsAsync();
    }

    private async Task ShowEditUserAsync(string userId)
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = true;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;
        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;

        SetSidebarSelection("Users");

        await EditContent.LoadUserAsync(userId);
    }

    private Task ShowAddUserAsync()
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = true;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;
        SubscriptionsContent.IsVisible = false;
        OrdersContent.IsVisible = false;

        SetSidebarSelection("Users");

        AddUserContent.PrepareForNewUser();

        return Task.CompletedTask;
    }
    // =====================================================
    // DASHBOARD CONTENT
    // =====================================================

    private void ShowDashboard()
    {
        DashboardContent.IsVisible = true;

        UsersContent.IsVisible = false;

        EditContent.IsVisible = false;

        AddUserContent.IsVisible = false;

        ProductsContent.IsVisible = false;

        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;

        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;

        SetSidebarSelection("Dashboard");
    }

    // =====================================================
    // USERS CONTENT
    // =====================================================

    private Task ShowUsers()
    {
        return ShowUsersAsync();
    }

    private async Task ShowUsersAsync()
    {
        DashboardContent.IsVisible = false;

        UsersContent.IsVisible = true;

        EditContent.IsVisible = false;

        AddUserContent.IsVisible = false;

        ProductsContent.IsVisible = false;

        AddProductContent.IsVisible = false;

        EditProductContent.IsVisible = false;

        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;

        SetSidebarSelection("Users");

        // Load users from SQL Server.
        await UsersContent.RefreshUsersAsync();
    }

    public async Task ShowManageSubscriptionAsync(Guid subscriptionId)
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;
        SubscriptionsContent.IsVisible = false;

        ManageSubscriptionContent.IsVisible = true;

        OrdersContent.IsVisible = false;

        SetSidebarSelection("Subscriptions");

        await ManageSubscriptionContent.LoadSubscriptionAsync(
            subscriptionId);
    }

    // =====================================================
    // ADD PRODUCT CONTENT
    // =====================================================

    private async void OnAddProductRequested(object? sender, EventArgs e)
    {
        await ShowAddProductAsync();
    }

    private Task ShowAddProductAsync()
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;

        // Show Add Product
        AddProductContent.IsVisible = true;

        EditProductContent.IsVisible = false;

        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;

        // Keep Products selected in sidebar
        SetSidebarSelection("Products");

        return Task.CompletedTask;
    }

    // =====================================================
    // CANCEL ADD PRODUCT
    // =====================================================

    private async void OnAddProductCancelled(object? sender, EventArgs e)
    {
        await ShowProductsAsync();
    }

    // =====================================================
    // PRODUCT SAVED SUCCESSFULLY
    // =====================================================

    private async void OnProductSaved(object? sender, EventArgs e)
    {
        await ShowProductsAsync();
    }
    private async Task ShowProductsAsync()
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = true;

        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;

        SubscriptionsContent.IsVisible = false;

        OrdersContent.IsVisible = false;


        SetSidebarSelection("Products");

        await ProductsContent.LoadProductsAsync();
    }

    // =========================================
    // SHOW ADMIN SUBSCRIPTIONS
    // =========================================

    private async Task ShowSubscriptionsAsync()
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;

        SubscriptionsContent.IsVisible = true;

        OrdersContent.IsVisible = false;

        SetSidebarSelection("Subscriptions");

        await SubscriptionsContent.LoadSubscriptionsAsync();
    }
    // =====================================================
    // SIDEBAR SELECTION
    // =====================================================

    // =====================================================
    // SIDEBAR SELECTION
    // =====================================================

    private void SetSidebarSelection(string selectedMenu)
    {
        Color normalText =
            Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#E5E7EB")
                : Color.FromArgb("#555555");

        Color selectedBackground =
            Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#064E3B")
                : Color.FromArgb("#E8F8F1");

        Color selectedText =
            Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#6EE7B7")
                : Color.FromArgb("#159B68");

        // =========================================
        // RESET ALL SIDEBAR BUTTONS
        // =========================================

        Button[] menuButtons =
        {
        DashboardMenuButton,
        UsersMenuButton,
        ProductsMenuButton,
        SubscriptionsMenuButton,


    };

        foreach (Button button in menuButtons)
        {
            button.BackgroundColor = Colors.Transparent;
            button.TextColor = normalText;
            button.FontAttributes = FontAttributes.None;
        }

        // =========================================
        // SELECT CURRENT MENU
        // =========================================

        Button? selectedButton = selectedMenu switch
        {
            "Dashboard" => DashboardMenuButton,
            "Users" => UsersMenuButton,
            "Products" => ProductsMenuButton,
            "Subscriptions" => SubscriptionsMenuButton,
            "Orders" => OrdersMenuButton,
            _ => null
        };

        if (selectedButton != null)
        {
            selectedButton.BackgroundColor = selectedBackground;
            selectedButton.TextColor = selectedText;
            selectedButton.FontAttributes = FontAttributes.Bold;
        }
    }

    // =========================================
    // SHOW ADMIN ORDERS
    // =========================================

    private async Task ShowOrdersAsync()
    {
        DashboardContent.IsVisible = false;
        UsersContent.IsVisible = false;
        EditContent.IsVisible = false;
        AddUserContent.IsVisible = false;
        ProductsContent.IsVisible = false;
        AddProductContent.IsVisible = false;
        EditProductContent.IsVisible = false;
        SubscriptionsContent.IsVisible = false;
        ManageSubscriptionContent.IsVisible = false;

        OrderDetailsContent.IsVisible = false;
        EditOrderContent.IsVisible = false;

        OrdersContent.IsVisible = true;

        SetSidebarSelection("Orders");

        await OrdersContent.LoadOrdersAsync();
    }
    // =====================================================
    // DASHBOARD BUTTON
    // =====================================================

    private void OnDashboardClicked(
        object sender,
        EventArgs e)
    {   
        ShowDashboard();
    }



    public async void ShowSubscriptionsFromManage()
    {
        ManageSubscriptionContent.IsVisible = false;
        SubscriptionsContent.IsVisible = true;

        await SubscriptionsContent.LoadSubscriptionsAsync();
    }
    // =====================================================
    // SIDEBAR AND MODULE BUTTONS
    // =====================================================

    private async void OnModuleClicked(
  object sender,
  EventArgs e)
    {
        if (sender is not Button button)
            return;

        // Open Users module.
        if (button == UsersMenuButton ||
            button.Text.Contains(
                "Users",
                StringComparison.OrdinalIgnoreCase))
        {
            await ShowUsersAsync();
            return;
        }

        // Open Products module.
        if (button == ProductsMenuButton ||
            button.Text.Contains(
                "Products",
                StringComparison.OrdinalIgnoreCase))
        {
            await ShowProductsAsync();
            return;
        }

        // Open Subscriptions module.
        if (button.Text.Contains(
            "Subscriptions",
            StringComparison.OrdinalIgnoreCase))
        {
            await ShowSubscriptionsAsync();
            return;
        }

        // Open Orders module.
        if (button == OrdersMenuButton ||
            button.Text.Contains(
                "Orders",
                StringComparison.OrdinalIgnoreCase))
        {
            await ShowOrdersAsync();
            return;
        }   

        // Other modules are not connected yet.
        await DisplayAlert(
            button.Text,
            button.Text + " module is coming soon.",
            "OK");
    }

    // =====================================================
    // REFRESH USERS WHEN RETURNING FROM ADD / EDIT
    // =====================================================

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (UsersContent.IsVisible)
        {
            await UsersContent.RefreshUsersAsync();
        }
    }

    // =====================================================
    // APPLY SAVED THEME
    // =====================================================

    private void ApplySavedTheme()
    {
        string savedTheme =
            Preferences.Get("AdminTheme", "System");

        Application.Current!.UserAppTheme =
            savedTheme switch
            {
                "Light" => AppTheme.Light,
                "Dark" => AppTheme.Dark,
                _ => AppTheme.Unspecified
            };
    }

    // =====================================================
    // CHANGE THEME
    // =====================================================

    private void OnThemeClicked(
        object sender,
        EventArgs e)
    {
        string currentTheme =
            Preferences.Get("AdminTheme", "System");

        string nextTheme =
            currentTheme switch
            {
                "System" => "Light",
                "Light" => "Dark",
                _ => "System"
            };

        Preferences.Set("AdminTheme", nextTheme);

        Application.Current!.UserAppTheme =
            nextTheme switch
            {
                "Light" => AppTheme.Light,
                "Dark" => AppTheme.Dark,
                _ => AppTheme.Unspecified
            };

        UpdateThemeButton();

        if (UsersContent.IsVisible ||
    EditContent.IsVisible ||
    AddUserContent.IsVisible)
        {
            SetSidebarSelection("Users");
        }
        else if (ProductsContent.IsVisible ||
          AddProductContent.IsVisible ||
          EditProductContent.IsVisible)
        {
            SetSidebarSelection("Products");
        }

        else if (OrdersContent.IsVisible)
        {
            SetSidebarSelection("Orders");
        }
        else
        {
            SetSidebarSelection("Dashboard");
        }

    }

    // =====================================================
    // UPDATE THEME BUTTON TEXT
    // =====================================================

    private void UpdateThemeButton()
    {
        string theme =
            Preferences.Get("AdminTheme", "System");

        ThemeButton.Text = theme switch
        {
            "Light" => "☀ Light",
            "Dark" => "☾ Dark",
            _ => "◐ System"
        };
    }

    // =====================================================
    // LOGOUT
    // =====================================================

    private async void OnLogoutClicked(
        object sender,
        EventArgs e)
    {
        bool answer = await DisplayAlert(
            "Logout",
            "Are you sure you want to logout?",
            "Yes",
            "No");

        if (!answer)
            return;

        _loginHelper.Logout();

        Application.Current!.MainPage =
            new NavigationPage(new LoginPage());
    }
}
