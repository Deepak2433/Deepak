
using Microsoft.Maui.Controls;
using System;
using System.Linq;
using System.Threading.Tasks;
using FreshFarm.Database;

namespace MauiAppMVVMDEMO.AdminPages.SubscriptionPages
{
    public partial class AdminManageSubscriptionPage : ContentView
    {
        private Guid _subscriptionId;

        public Action? BackRequested { get; set; }

        private readonly Conn_Helper _connHelper =
            new Conn_Helper();

        public AdminManageSubscriptionPage()
        {
            InitializeComponent();
        }

        // =========================================
        // LOAD SUBSCRIPTION DETAILS
        // =========================================

        public async Task LoadSubscriptionAsync(Guid subscriptionId)
        {
            _subscriptionId = subscriptionId;

            try
            {
                string query = @"
                    SELECT
                        s.SubscriptionId,
                        s.CredentialId,
                        ISNULL(m.Name, ac.Id) AS CustomerName,
                        ISNULL(p.ProductName, 'Unknown Product') AS ProductName,
                        ISNULL(sf.FrequencyName, 'Unknown Frequency') AS FrequencyName,
                        s.Quantity,
                        s.SucceedingDayQuantity,
                        s.StartDate,
                        s.IsPaused,
                        s.Status
                    FROM dbo.Subscriptions s
                    LEFT JOIN dbo.App_Credentials ac
                        ON ac.Id = s.CredentialId
                    LEFT JOIN dbo.Masters m
                        ON m.Id = ac.Id
                    LEFT JOIN dbo.Products p
                        ON p.ProductId = s.ProductId
                    LEFT JOIN dbo.Subscription_Frequencies sf
                        ON sf.FrequencyId = s.FrequencyId
                    WHERE s.SubscriptionId = @SubscriptionId;";

                var result =
                    await _connHelper.QueryAsync<AdminSubscriptionRow>(
                        query,
                        new { SubscriptionId = _subscriptionId });

                var item = result.FirstOrDefault();

                if (item == null)
                {
                    await ShowAlertAsync(
                        "Subscription",
                        "Subscription record not found.");

                    return;
                }

                CustomerNameLabel.Text =
                    $"Customer: {item.CustomerName}";

                CustomerIdLabel.Text =
                    $"Customer ID: {item.CredentialId}";

                ProductNameLabel.Text =
                    $"Product: {item.ProductName}";

                FrequencyLabel.Text =
                    $"Frequency: {item.FrequencyName}";

                QuantityLabel.Text =
                    $"Quantity: {item.Quantity}";

                NextQuantityLabel.Text =
                    $"Next-day Quantity: {item.SucceedingDayQuantity}";

                StartDateLabel.Text =
                    $"Start Date: {item.StartDate:dd-MM-yyyy}";

                StatusLabel.Text =
                    $"Status: {(item.IsPaused ? "Paused" : item.Status)}";

                SubscriptionIdLabel.Text =
                    item.SubscriptionId.ToString();

                UpdateActionButtons(item);
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Subscription Loading Error",
                    ex.Message);
            }
        }

        // =========================================
        // UPDATE ACTION BUTTON VISIBILITY
        // =========================================

        private void UpdateActionButtons(AdminSubscriptionRow item)
        {
            bool isActive =
                string.Equals(
                    item.Status,
                    "Active",
                    StringComparison.OrdinalIgnoreCase);

            PauseButton.IsVisible =
                isActive && !item.IsPaused;

            ResumeButton.IsVisible =
                isActive && item.IsPaused;

            CancelButton.IsVisible =
                isActive;
        }

        // =========================================
        // PAUSE SUBSCRIPTION
        // =========================================

        private async void OnPauseClicked(
            object sender,
            EventArgs e)
        {
            bool confirm = await ConfirmAsync(
                "Pause Subscription",
                "Are you sure you want to pause this subscription?");

            if (!confirm)
                return;

            try
            {
                string query = @"
                    IF EXISTS
                    (
                        SELECT 1
                        FROM dbo.Subscriptions
                        WHERE SubscriptionId = @SubscriptionId
                          AND Status = 'Active'
                          AND IsPaused = 0
                    )
                    BEGIN
                        INSERT INTO dbo.Subscription_Pause_History
                        (
                            SubscriptionId,
                            PauseType,
                            PauseStartDate,
                            PauseEndDate,
                            CreatedDate,
                            IsActive
                        )
                        VALUES
                        (
                            @SubscriptionId,
                            'Normal',
                            CAST(GETDATE() AS DATE),
                            NULL,
                            SYSDATETIME(),
                            1
                        );

                        UPDATE dbo.Subscriptions
                        SET IsPaused = 1
                        WHERE SubscriptionId = @SubscriptionId
                          AND Status = 'Active';
                    END;";

                await _connHelper.ExecuteAsync(
                    query,
                    new { SubscriptionId = _subscriptionId });

                await LoadSubscriptionAsync(_subscriptionId);

                await ShowAlertAsync(
                    "Success",
                    "Subscription paused successfully.");
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Pause Error",
                    ex.Message);
            }
        }

        // =========================================
        // RESUME SUBSCRIPTION
        // =========================================

        private async void OnResumeClicked(
            object sender,
            EventArgs e)
        {
            bool confirm = await ConfirmAsync(
                "Resume Subscription",
                "Are you sure you want to resume this subscription?");

            if (!confirm)
                return;

            try
            {
                string query = @"
                    BEGIN TRANSACTION;

                    UPDATE dbo.Subscription_Pause_History
                    SET
                        PauseEndDate = CAST(GETDATE() AS DATE),
                        ModifiedDate = SYSDATETIME(),
                        IsActive = 0
                    WHERE SubscriptionId = @SubscriptionId
                      AND PauseType = 'Normal'
                      AND IsActive = 1;

                    UPDATE dbo.Subscriptions
                    SET IsPaused = 0
                    WHERE SubscriptionId = @SubscriptionId
                      AND Status = 'Active';

                    COMMIT TRANSACTION;";

                await _connHelper.ExecuteAsync(
                    query,
                    new { SubscriptionId = _subscriptionId });

                await LoadSubscriptionAsync(_subscriptionId);

                await ShowAlertAsync(
                    "Success",
                    "Subscription resumed successfully.");
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Resume Error",
                    ex.Message);
            }
        }

        // =========================================
        // CANCEL SUBSCRIPTION
        // =========================================


        private async void OnCancelClicked(
            object sender,
            EventArgs e)
        {
            bool confirm = await ConfirmAsync(
                "Cancel Subscription",
                "Are you sure you want to cancel this subscription?");

            if (!confirm)
                return;

            try
            {
                string query = @"
            BEGIN TRY
                BEGIN TRANSACTION;

                DECLARE @CredentialId NVARCHAR(50);
                DECLARE @ProductId NVARCHAR(100);
                DECLARE @StartDate DATE;

                -- Get subscription details
                SELECT
                    @CredentialId = CredentialId,
                    @ProductId = ProductId,
                    @StartDate = StartDate
                FROM dbo.Subscriptions
                WHERE SubscriptionId = @SubscriptionId
                  AND Status = 'Active';

                -- Check subscription exists
                IF @CredentialId IS NULL
                BEGIN
                    THROW 50001, 'Active subscription not found.', 1;
                END;

                -- Insert Admin cancellation history
                INSERT INTO dbo.Subscription_Admin_Cancellation_History
                (
                    SubscriptionId,
                    CredentialId,
                    ProductId,
                    SubscriptionStartDate,
                    AdminCancelledDate,
                    IsNoticeActive
                )
                VALUES
                (
                    @SubscriptionId,
                    @CredentialId,
                    @ProductId,
                    @StartDate,
                    SYSDATETIME(),
                    1
                );

                -- Close active pause history
                UPDATE dbo.Subscription_Pause_History
                SET
                    PauseEndDate = CAST(GETDATE() AS DATE),
                    ModifiedDate = SYSDATETIME(),
                    IsActive = 0
                WHERE SubscriptionId = @SubscriptionId
                  AND PauseType = 'Normal'
                  AND IsActive = 1;

                -- Cancel subscription
                UPDATE dbo.Subscriptions
                SET
                    Status = 'Cancelled',
                    IsPaused = 0,
                    AdminPaused = 0
                WHERE SubscriptionId = @SubscriptionId
                  AND Status = 'Active';

                COMMIT TRANSACTION;
            END TRY
            BEGIN CATCH
                IF @@TRANCOUNT > 0
                    ROLLBACK TRANSACTION;

                THROW;
            END CATCH;
        ";

                await _connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        SubscriptionId = _subscriptionId
                    });

                await LoadSubscriptionAsync(_subscriptionId);

                await ShowAlertAsync(
                    "Success",
                    "Subscription cancelled successfully. Customer notification has been saved.");
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Cancel Error",
                    ex.Message);
            }
        }




        // =========================================
        // BACK BUTTON
        // =========================================

        private void OnBackClicked(
            object sender,
            EventArgs e)
        {
            BackRequested?.Invoke();
        }

        // =========================================
        // CONFIRMATION ALERT
        // =========================================

        private async Task<bool> ConfirmAsync(
            string title,
            string message)
        {
            var page =
                Application.Current?.Windows.FirstOrDefault()?.Page;

            if (page == null)
                return false;

            return await page.DisplayAlert(
                title,
                message,
                "Yes",
                "No");
        }

        // =========================================
        // NORMAL ALERT
        // =========================================

        private async Task ShowAlertAsync(
            string title,
            string message)
        {
            var page =
                Application.Current?.Windows.FirstOrDefault()?.Page;

            if (page != null)
            {
                await page.DisplayAlert(
                    title,
                    message,
                    "OK");
            }
        }
    }
}
