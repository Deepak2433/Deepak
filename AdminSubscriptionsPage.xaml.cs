


using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MauiAppMVVMDEMO.AdminPages;

namespace MauiAppMVVMDEMO.AdminPages.SubscriptionPages;


public partial class AdminSubscriptionsPage : ContentView
{
    private readonly Conn_Helper _connHelper = new();

    private List<AdminSubscriptionRow> _subscriptions = new();

    public Func<Guid, Task>? ManageSubscriptionRequested { get; set; }

    public AdminSubscriptionsPage()
    {
        InitializeComponent();

    } 

    // =========================================
    // LOAD SUBSCRIPTIONS FROM SQL SERVER
    // =========================================


    public async Task LoadSubscriptionsAsync()
    {
        try
        {
            string query = @"
    SELECT
        s.SubscriptionId,
        s.CredentialId,

        ISNULL(m.Name, ac.Id) AS CustomerName,

        ISNULL(p.ProductName, 'Unknown Product') AS ProductName,

        ISNULL(sf.FrequencyName, 'Unknown Frequency') AS FrequencyName,

        ISNULL(s.Quantity, 0) AS Quantity,
        ISNULL(s.SucceedingDayQuantity, 0) AS SucceedingDayQuantity,

        s.StartDate,

        ISNULL(s.IsPaused, 0) AS IsPaused,
        ISNULL(s.AdminPaused, 0) AS AdminPaused,
         ISNULL(s.CustomerAdminPaused, 0) AS CustomerAdminPaused,

pauseHistory.AdminPausedDate,

        ISNULL(s.Status, 'Active') AS Status,

        img.ImageData

    FROM dbo.Subscriptions s

    LEFT JOIN dbo.App_Credentials ac
        ON ac.Id = s.CredentialId

    LEFT JOIN dbo.Masters m
        ON m.Id = ac.Id

    LEFT JOIN dbo.Products p
        ON p.ProductId = s.ProductId

    LEFT JOIN dbo.Subscription_Frequencies sf
        ON sf.FrequencyId = s.FrequencyId

   OUTER APPLY
(
    SELECT TOP 1
        h.AdminPausedDate
    FROM dbo.Customer_Admin_Subscription_Pause_History h
    WHERE h.CredentialId = s.CredentialId
      AND h.IsActive = 1
    ORDER BY h.AdminPausedDate DESC
) pauseHistory

    OUTER APPLY
    (
        SELECT TOP 1
            mi.ImageId
        FROM dbo.Masters_Images mi
        WHERE mi.Id = p.ProductId
        ORDER BY
            mi.IsPrimary DESC,
            mi.I_Id DESC
    ) selectedImage

    LEFT JOIN dbo.APP_ImageData img
        ON img.ImageId =
           TRY_CONVERT(UNIQUEIDENTIFIER, selectedImage.ImageId)

    WHERE ISNULL(s.Status, 'Active') <> 'Cancelled'

    ORDER BY
        s.CredentialId,
        s.CreatedDate DESC;";

            var result =
                await _connHelper.QueryAsync<AdminSubscriptionRow>(
                    query);

            _subscriptions = result.ToList();

            DisplaySubscriptions();
        }
        catch (Exception ex)
        {
            await ShowAlertAsync(
                "Subscription Loading Error",
                ex.Message);
        }
    }


    // =========================================
    // DISPLAY SUBSCRIPTIONS
    // =========================================



    private void DisplaySubscriptions()
    {
        SubscriptionsList.Children.Clear();

        string search =
            SearchEntry.Text?.Trim() ?? string.Empty;

        // =========================================
        // SEARCH SUBSCRIPTIONS
        // =========================================

        var filteredSubscriptions =
            _subscriptions.Where(x =>
                (x.CustomerName ?? string.Empty).Contains(
                    search, StringComparison.OrdinalIgnoreCase)
                ||
                (x.ProductName ?? string.Empty).Contains(
                    search, StringComparison.OrdinalIgnoreCase)
                ||
                (x.FrequencyName ?? string.Empty).Contains(
                    search, StringComparison.OrdinalIgnoreCase)
                ||
                (x.CredentialId ?? string.Empty).Contains(
                    search, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // =========================================
        // GROUP BY CUSTOMER
        // =========================================

        var customerGroups = filteredSubscriptions
            .GroupBy(x => x.CredentialId)
            .ToList();

        TotalSubscriptionsLabel.Text =
            $"Customers: {customerGroups.Count} | " +
            $"Product Subscriptions: {filteredSubscriptions.Count}";

        if (customerGroups.Count == 0)
        {
            SubscriptionsList.Children.Add(new Label
            {
                Text = "No subscriptions found.",
                FontSize = 14,
                TextColor = Colors.Gray,
                HorizontalOptions = LayoutOptions.Center,
                Margin = new Thickness(10)
            });

            return;
        }

        // =========================================
        // DISPLAY EACH CUSTOMER
        // =========================================

        foreach (var customerGroup in customerGroups)
        {
            var customer = customerGroup.First();

            var card = new Border
            {
                Padding = 16,
                StrokeThickness = 1,
                Stroke = Color.FromArgb("#E5E7EB"),
                StrokeShape = new RoundRectangle
                {
                    CornerRadius = 12
                },
                BackgroundColor =
                    Application.Current?.RequestedTheme == AppTheme.Dark
                    ? Color.FromArgb("#1F2937")
                    : Colors.White
            };

            var details = new VerticalStackLayout
            {
                Spacing = 7
            };

            // =====================================
            // CUSTOMER NAME
            // =====================================

            details.Children.Add(new Label
            {
                Text = $"Customer: {customer.CustomerName}",
                FontSize = 17,
                FontAttributes = FontAttributes.Bold,
                TextColor =
                    Application.Current?.RequestedTheme == AppTheme.Dark
                    ? Colors.White
                    : Color.FromArgb("#20252D")
            });

            // =====================================
            // SUBSCRIBED PRODUCTS HEADING
            // =====================================

            details.Children.Add(new Label
            {
                Text = "SUBSCRIBED PRODUCTS",
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                TextColor = Colors.Gray,
                Margin = new Thickness(0, 8, 0, 4)
            });

            // =====================================
            // CUSTOMER PRODUCTS
            // =====================================

            foreach (var item in customerGroup)
            {
                var productRow = new Grid
                {
                    ColumnDefinitions =
                {
                    new ColumnDefinition { Width = 85 },
                    new ColumnDefinition { Width = GridLength.Star }
                },
                    ColumnSpacing = 12,
                    Padding = new Thickness(0, 8)
                };

                // PRODUCT IMAGE

                var productImage = new Image
                {
                    WidthRequest = 85,
                    HeightRequest = 85,
                    Aspect = Aspect.AspectFill
                };

                if (item.ImageData != null &&
                    item.ImageData.Length > 0)
                {
                    byte[] imageBytes = item.ImageData;

                    productImage.Source = ImageSource.FromStream(
                        () => new System.IO.MemoryStream(imageBytes));
                }

                productRow.Add(productImage, 0, 0);

                // PRODUCT DETAILS

                var productDetails = new VerticalStackLayout
                {
                    Spacing = 5,
                    VerticalOptions = LayoutOptions.Center
                };

                productDetails.Children.Add(new Label
                {
                    Text = item.ProductName,
                    FontSize = 16,
                    FontAttributes = FontAttributes.Bold,
                    TextColor =
                        Application.Current?.RequestedTheme == AppTheme.Dark
                        ? Colors.White
                        : Color.FromArgb("#20252D")
                });

                productDetails.Children.Add(new Label
                {
                    Text =
                        $"{item.FrequencyName} · Quantity: {item.Quantity}",
                    FontSize = 13,
                    TextColor = Colors.Gray
                });

                bool paused = item.IsPaused || item.AdminPaused;

                productDetails.Children.Add(new Label
                {
                    Text = paused ? "Paused" : item.Status,
                    FontSize = 13,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = paused ? Colors.Orange : Colors.Green
                });

                productRow.Add(productDetails, 1, 0);

                details.Children.Add(productRow);

                // =================================
                // MANAGE SUBSCRIPTION BUTTON
                // =================================

                var manageButton = new Button
                {
                    Text = "Manage Subscription",
                    BackgroundColor = Color.FromArgb("#159B68"),
                    TextColor = Colors.White,
                    FontAttributes = FontAttributes.Bold,
                    CornerRadius = 8,
                    HeightRequest = 45
                };

                manageButton.Clicked += async (sender, e) =>
                {
                    if (ManageSubscriptionRequested != null)
                    {
                        await ManageSubscriptionRequested.Invoke(
                            item.SubscriptionId);
                    }
                };

                details.Children.Add(manageButton);
            }

            // =====================================
            // CUSTOMER WHOLE PAUSE / RESUME BUTTON
            // =====================================

            bool customerPaused =
                customerGroup.Any(x => x.CustomerAdminPaused);

            var wholePauseButton = new Button
            {
                Text = customerPaused
    ? "Whole Subscriptions Resume"
    : "Whole Subscriptions Pause",

                BackgroundColor = customerPaused
                    ? Color.FromArgb("#159B68")
                    : Color.FromArgb("#DC6B35"),

                TextColor = Colors.White,
                FontAttributes = FontAttributes.Bold,
                CornerRadius = 8,
                HeightRequest = 48,
                Margin = new Thickness(0, 12, 0, 0)
            };

            wholePauseButton.Clicked += async (sender, e) =>
            {
                await ToggleCustomerWholePauseAsync(
                    customer.CredentialId,
                    customer.CustomerName,
                    customerPaused);
            };

            details.Children.Add(wholePauseButton);

            card.Content = details;

            SubscriptionsList.Children.Add(card);
        }
    }


    private async Task ToggleCustomerWholePauseAsync(
    string credentialId,
    string customerName,
    bool isCurrentlyPaused)
    {
        try
        {
            string action = isCurrentlyPaused
                ? "resume"
                : "pause";

            bool confirm = await Application.Current!
                .MainPage!
                .DisplayAlert(
                    "Confirm",
                    $"Are you sure you want to {action} all subscriptions for {customerName}?",
                    "Yes",
                    "No");

            if (!confirm)
                return;

            string query;

            if (!isCurrentlyPaused)
            {
                // =====================================
                // ADMIN WHOLE PAUSE
                // =====================================

                query = @"
SET XACT_ABORT ON;

BEGIN TRANSACTION;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.Customer_Admin_Subscription_Pause_History
         WITH (UPDLOCK, HOLDLOCK)
    WHERE CredentialId = @CredentialId
      AND IsActive = 1
)
BEGIN
    INSERT INTO dbo.Customer_Admin_Subscription_Pause_History
    (
        CredentialId,
        AdminPausedDate,
        IsActive,
        PauseNoticeActive,
        ResumeNoticeActive
    )
    VALUES
    (
        @CredentialId,
        SYSDATETIME(),
        1,
        1,
        0
    );

    UPDATE dbo.Subscriptions
    SET
        CustomerAdminPaused = 1,
        Status = 'Paused',
        ModifiedDate = SYSDATETIME()
    WHERE CredentialId = @CredentialId
      AND ISNULL(Status, 'Active') <> 'Cancelled';
END;

COMMIT TRANSACTION;";
            }
            else
            {
                // =====================================
                // ADMIN WHOLE RESUME
                // =====================================

                query = @"
SET XACT_ABORT ON;

BEGIN TRANSACTION;

UPDATE dbo.Customer_Admin_Subscription_Pause_History
SET
    IsActive = 0,
    AdminResumedDate = SYSDATETIME(),
    PauseNoticeActive = 0,
    ResumeNoticeActive = 1
WHERE CredentialId = @CredentialId
  AND IsActive = 1;

UPDATE dbo.Subscriptions
SET
    CustomerAdminPaused = 0,

    Status =
        CASE
            WHEN ISNULL(IsPaused, 0) = 1
              OR ISNULL(AdminPaused, 0) = 1
            THEN 'Paused'
            ELSE 'Active'
        END,

    ModifiedDate = SYSDATETIME()

WHERE CredentialId = @CredentialId
  AND ISNULL(Status, 'Active') <> 'Cancelled';

COMMIT TRANSACTION;";
            }

            int result = await _connHelper.ExecuteAsync(
                query,
                new
                {
                    CredentialId = credentialId
                });

            if (result == 0)
            {
                await ShowAlertAsync(
                    "Error",
                    "Unable to update customer subscriptions. Please check your internet connection and try again.");

                return;
            }

            await ShowAlertAsync(
                "Success",
                isCurrentlyPaused
                    ? "All customer subscriptions have been resumed."
                    : "All customer subscriptions have been paused.");

            await LoadSubscriptionsAsync();
        }
        catch (Exception ex)
        {
            await ShowAlertAsync(
                "Whole Pause / Resume Error",
                ex.Message);
        }
    }


    private async Task ManageSubscriptionAsync(
        AdminSubscriptionRow item)
    {
        string details =
            $"Customer: {item.CustomerName}\n" +
            $"Customer ID: {item.CredentialId}\n" +
            $"Product: {item.ProductName}\n" +
            $"Frequency: {item.FrequencyName}\n" +
            $"Quantity: {item.Quantity}\n" +
            $"Next-day Quantity: {item.SucceedingDayQuantity}\n" +
            $"Start Date: {item.StartDate:dd-MM-yyyy}\n" +
            $"Status: {(item.IsPaused ? "Paused" : item.Status)}\n" +
            $"Subscription ID: {item.SubscriptionId}";

        await Application.Current!.MainPage!.DisplayAlert(
            "Subscription Details",
            details,
            "Close");
    }












    // =========================================
    // SEARCH
    // =========================================


    private void OnSearchClicked(
        object sender,
        EventArgs e)
    {
        DisplaySubscriptions();
    }

    // =========================================
    // REFRESH
    // =========================================

    private async void OnRefreshClicked(
        object sender,
        EventArgs e)
    {
        await LoadSubscriptionsAsync();
    }

    // =========================================
    // ALERT
    // =========================================

    private async Task ShowAlertAsync(
        string title,
        string message)
    {
        var page =
            Application.Current?.Windows.FirstOrDefault()?.Page;

        if (page != null)
        {
            await page.DisplayAlertAsync(
                title,
                message,
                "OK");
        }
    }
}

// =========================================
// SUBSCRIPTION MODEL
// =========================================

public class AdminSubscriptionRow
{
    public Guid SubscriptionId { get; set; }

    public string CredentialId { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string FrequencyName { get; set; } = string.Empty;

    public bool CustomerAdminPaused { get; set; }

    public DateTime? AdminPausedDate { get; set; }

    public int Quantity { get; set; }

    public int SucceedingDayQuantity { get; set; }

    public DateTime StartDate { get; set; }

    public bool IsPaused { get; set; }

    public byte[]? ImageData { get; set; }

    public bool AdminPaused { get; set; }

    public string Status { get; set; } = string.Empty;
}
