using Dapper;
using FreshFarm.Database;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages
{
    public partial class AdminUsersPage : ContentView
    {
        // =====================================================
        // DATABASE
        // =====================================================

        private readonly Conn_Helper _connHelper = new Conn_Helper();

        // =====================================================
        // USER COLLECTIONS
        // =====================================================

        private List<AdminUserRow> _allUsers = new List<AdminUserRow>();

        public ObservableCollection<AdminUserRow> Users { get; set; }
            = new ObservableCollection<AdminUserRow>();

        // =====================================================
        // PAGE CALLBACKS
        // =====================================================

        public Func<string, Task>? EditUserRequested { get; set; }

        public Func<Task>? AddUserRequested { get; set; }

        // Retained for compatibility with the existing dashboard.
        // This page does not display a Back button.
        public Action? BackToDashboard { get; set; }

        // =====================================================
        // CONSTRUCTOR
        // =====================================================

        public AdminUsersPage()
        {
            InitializeComponent();

            BindingContext = this;
        }

        // =====================================================
        // REFRESH USERS
        // =====================================================

        public async Task RefreshUsersAsync()
        {
            await LoadUsersAsync();
        }

        // =====================================================
        // LOAD USERS FROM DATABASE
        // =====================================================

        private async Task LoadUsersAsync()
        {
            try
            {
                string query = @"
    SELECT
        ISNULL(m.Name, '') AS Username,
        ac.Id AS Id,

        LTRIM(RTRIM(
            CONCAT(
                ISNULL(mpd.First_Name, ''),
                ' ',
                ISNULL(mpd.Last_Name, '')
            )
        )) AS FullName,

        CASE
            WHEN ac.Status = 1 THEN 'Active'
            ELSE 'Inactive'
        END AS AccountStatus,

        CASE
            WHEN ac.AppRoleId = 1 THEN 'Admin'
            WHEN ac.AppRoleId = 2 THEN 'Customer'
            ELSE 'Unknown'
        END AS AppRole

    FROM dbo.Masters AS m

    INNER JOIN dbo.App_Credentials AS ac
        ON ac.Id = m.Id

    LEFT JOIN dbo.MasterProfileData AS mpd
        ON mpd.Id = m.Id

    ORDER BY m.Name;";

                var result =
                    await _connHelper.QueryAsync<AdminUserRow>(query);

                _allUsers = result.ToList();

                DisplayUsers(_allUsers);
            }
            catch (Exception ex)
            {
                await Application.Current!.MainPage!.DisplayAlert(
                    "Users Error",
                    ex.Message,
                    "OK");
            }
        }

        // =====================================================
        // DISPLAY USERS
        // =====================================================

        private void DisplayUsers(List<AdminUserRow> users)
        {
            Users.Clear();

            foreach (var user in users)
            {
                Users.Add(user);
            }

            UserCountLabel.Text = $"Total Users: {Users.Count}";
        }

        // =====================================================
        // SEARCH USERS
        // =====================================================

        private void OnSearchTextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            string searchText = e.NewTextValue?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(searchText))
            {
                DisplayUsers(_allUsers);
                return;
            }

            var filteredUsers = _allUsers
                .Where(user =>
                    user.Username.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase)

                    || user.FullName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase)

                    || user.Id.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            DisplayUsers(filteredUsers);
        }

        // =====================================================
        // ADD USER
        // =====================================================

        private async void OnAddUserClicked(
            object sender,
            EventArgs e)
        {
            if (AddUserRequested != null)
            {
                await AddUserRequested.Invoke();
            }
        }

        // =====================================================
        // EDIT USER
        // =====================================================

        private async void OnEditUserClicked(
            object sender,
            EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.CommandParameter is not AdminUserRow selectedUser)
                return;

            if (EditUserRequested != null)
            {
                await EditUserRequested.Invoke(selectedUser.Id);
            }
        }

        // =====================================================
        // ACTIVATE / DEACTIVATE USER
        // =====================================================

        private async void OnAccountActionClicked(
            object sender,
            EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.CommandParameter is not AdminUserRow selectedUser)
                return;

            try
            {
                int newStatus =
                    selectedUser.AccountStatus == "Active" ? 0 : 1;

                string actionText =
                    newStatus == 1 ? "activate" : "deactivate";

                bool confirm = await Application.Current!.MainPage!.DisplayAlert(
                    "Confirm",
                    $"Do you want to {actionText} this user?",
                    "Yes",
                    "No");

                if (!confirm)
                    return;

                string query = @"
                    UPDATE dbo.App_Credentials
                    SET Status = @Status
                    WHERE Id = @UserId;";

                await _connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        Status = newStatus,
                        UserId = selectedUser.Id
                    });

                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                await Application.Current!.MainPage!.DisplayAlert(
                    "Account Error",
                    ex.Message,
                    "OK");
            }
        }

        // =====================================================
        // DELETE USER
        // =====================================================

        private async void OnDeleteUserClicked(
            object sender,
            EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.CommandParameter is not AdminUserRow selectedUser)
                return;

            bool confirm = await Application.Current!.MainPage!.DisplayAlert(
                "Delete User",
                $"Are you sure you want to delete {selectedUser.Username}?",
                "Delete",
                "Cancel");

            if (!confirm)
                return;

            try
            {
                string userId = selectedUser.Id;

                await _connHelper.ExecuteInTransactionAsync(
                    async (connection, transaction) =>
                    {
                        // 1. DELETE DELIVERY ORDER ITEMS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Delivery_Order_Items
                              WHERE UserId = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 2. DELETE DELIVERY ORDERS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Delivery_Orders
                              WHERE UserId = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 3. DELETE SUBSCRIPTION ADDITIONS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Subscription_Additions
                              WHERE UserId = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 4. DELETE SUBSCRIPTION OVERRIDES

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Subscription_Overrides
                              WHERE SubscriptionId IN
                              (
                                  SELECT SubscriptionId
                                  FROM dbo.Subscriptions
                                  WHERE CredentialId = @UserId
                              );",
                            new { UserId = userId },
                            transaction);

                        // 5. DELETE SUBSCRIPTION PAUSE HISTORY

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Subscription_Pause_History
                              WHERE SubscriptionId IN
                              (
                                  SELECT SubscriptionId
                                  FROM dbo.Subscriptions
                                  WHERE CredentialId = @UserId
                              );",
                            new { UserId = userId },
                            transaction);

                        // 6. DELETE SUBSCRIPTION SCHEDULES

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Subscription_Schedules
                              WHERE SubscriptionId IN
                              (
                                  SELECT SubscriptionId
                                  FROM dbo.Subscriptions
                                  WHERE CredentialId = @UserId
                              );",
                            new { UserId = userId },
                            transaction);

                        // 7. DELETE SUBSCRIPTIONS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Subscriptions
                              WHERE CredentialId = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 8. DELETE MASTER ADDRESS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Masters_Address
                              WHERE Id = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 9. DELETE APP CREDENTIALS

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.App_Credentials
                              WHERE Id = @UserId;",
                            new { UserId = userId },
                            transaction);

                        // 10. DELETE MASTER RECORD

                        await connection.ExecuteAsync(
                            @"DELETE FROM dbo.Masters
                              WHERE Id = @UserId;",
                            new { UserId = userId },
                            transaction);
                    });

                await Application.Current!.MainPage!.DisplayAlert(
                    "Success",
                    "User deleted successfully.",
                    "OK");

                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                await Application.Current!.MainPage!.DisplayAlert(
                    "Delete Error",
                    ex.Message,
                    "OK");
            }
        }
    }

    // =========================================================
    // ADMIN USER MODEL
    // =========================================================

    public class AdminUserRow
    {
        public string Username { get; set; } = string.Empty;

        public string Id { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public string AccountStatus { get; set; } = string.Empty;

        public string AppRole { get; set; } = string.Empty;

        // Password is intentionally not loaded from the database.
        public string MaskedPassword { get; set; } = "••••••••";

        public string AccountActionText =>
            AccountStatus == "Active" ? "Deactivate" : "Activate";

        public bool CanManageAccount =>
            AccountStatus == "Active" || AccountStatus == "Inactive";

        public Color StatusColor =>
            AccountStatus == "Active"
                ? Colors.Green
                : Colors.Red;

        public Color AccountActionColor =>
            AccountStatus == "Active"
                ? Colors.Red
                : Colors.Green;
    }
}
