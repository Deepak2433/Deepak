
using FreshFarm.Database;
using Dapper;
using Microsoft.Maui.Controls;
using System;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages;

public partial class AddUserPage : ContentView
{
    private readonly Conn_Helper _connHelper = new Conn_Helper();

    // Dashboard provides this callback.
    public Func<Task>? BackToUsers { get; set; }

    public AddUserPage()
    {
        InitializeComponent();
    }

    // =====================================================
    // CLEAR FORM
    // =====================================================

    public void PrepareForNewUser()
    {
        UsernameEntry.Text = "";
        PasswordEntry.Text = "";
        ConfirmPasswordEntry.Text = "";

        AppRolePicker.SelectedIndex = -1;
    }

    // =====================================================
    // SAVE USER
    // =====================================================

    private async void OnSaveUserClicked(object sender, EventArgs e)
    {
        string username = UsernameEntry.Text?.Trim() ?? "";
        string password = PasswordEntry.Text ?? "";
        string confirmPassword = ConfirmPasswordEntry.Text ?? "";

        // =================================================
        // VALIDATION
        // =================================================

        if (string.IsNullOrWhiteSpace(username))
        {
            await ShowAlertAsync("Validation", "Enter Login ID.");
            return;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            await ShowAlertAsync("Validation", "Enter password.");
            return;
        }

        if (password != confirmPassword)
        {
            await ShowAlertAsync("Validation", "Passwords do not match.");
            return;
        }

        if (AppRolePicker.SelectedIndex < 0)
        {
            await ShowAlertAsync("Validation", "Select application role.");
            return;
        }

        // =================================================
        // ROLE DETAILS
        // =================================================

        int appRoleId = AppRolePicker.SelectedIndex == 0 ? 1 : 2;

        int roleId = appRoleId;

        // Existing group mapping retained.
        int groupId = appRoleId == 1 ? 31054 : 31051;
        int groupTypeId = groupId;
        int parentId = groupId;

        string userId = Guid.NewGuid().ToString().ToUpperInvariant();

        try
        {
            // =================================================
            // DUPLICATE LOGIN ID CHECK
            // =================================================

            string duplicateQuery = @"
                SELECT COUNT(1)
                FROM dbo.App_Credentials
                WHERE Id = @Username;";

            int duplicateCount =
                await _connHelper.QuerySingleOrDefaultAsync<int>(
                    duplicateQuery,
                    new { Username = username });

            if (duplicateCount > 0)
            {
                await ShowAlertAsync(
                    "Duplicate Login ID",
                    "This Login ID already exists.");

                return;
            }

            // =================================================
            // INSERT ALL USER DATA IN ONE TRANSACTION
            // =================================================

            await _connHelper.ExecuteInTransactionAsync(
                async (connection, transaction) =>
                {
                    // 1. MASTERS
                    // Name is kept empty because the Name field
                    // has been removed from the Add User page.

                    string mastersQuery = @"
                        INSERT INTO dbo.Masters
                        (
                            Id,
                            Name
                        )
                        VALUES
                        (
                            @Id,
                            ''
                        );";

                    await connection.ExecuteAsync(
                        mastersQuery,
                        new { Id = userId },
                        transaction);

                    // 2. APP CREDENTIALS

                    string credentialsQuery = @"
                        INSERT INTO dbo.App_Credentials
                        (
                            Id,
                            Pwd,
                            RoleId,
                            DesignationId,
                            Status,
                            AppRoleId
                        )
                        VALUES
                        (
                            @Id,
                            @Pwd,
                            @RoleId,
                            '',
                            1,
                            @AppRoleId
                        );";

                    await connection.ExecuteAsync(
                        credentialsQuery,
                        new
                        {
                            Id = userId,
                            Pwd = password,
                            RoleId = roleId.ToString(),
                            AppRoleId = appRoleId
                        },
                        transaction);

                    // 3. MASTERS DATA

                    string mastersDataQuery = @"
                        INSERT INTO dbo.Masters_Data
                        (
                            Id,
                            Code,
                            Description,
                            DisplayName,
                            ShortName,
                            PrintName
                        )
                        VALUES
                        (
                            @Id,
                            '',
                            '',
                            '',
                            '',
                            ''
                        );";

                    await connection.ExecuteAsync(
                        mastersDataQuery,
                        new { Id = userId },
                        transaction);

                    // 4. MASTERS PROPERTIES

                    string propertiesQuery = @"
                        INSERT INTO dbo.Masters_Properties
                        (
                            Id,
                            GroupId,
                            GroupTypeId,
                            isGroup,
                            ParentId,
                            Active
                        )
                        VALUES
                        (
                            @Id,
                            @GroupId,
                            @GroupTypeId,
                            0,
                            @ParentId,
                            1
                        );";

                    await connection.ExecuteAsync(
                        propertiesQuery,
                        new
                        {
                            Id = userId,
                            GroupId = groupId,
                            GroupTypeId = groupTypeId,
                            ParentId = parentId
                        },
                        transaction);

                    // 5. MASTERS PREFERENCES

                    string preferencesQuery = @"
                        INSERT INTO dbo.Masters_Preferences
                        (
                            Id,
                            Languagecode,
                            Theme,
                            NotificationEnabled
                        )
                        VALUES
                        (
                            @Id,
                            NULL,
                            NULL,
                            NULL
                        );";

                    await connection.ExecuteAsync(
                        preferencesQuery,
                        new { Id = userId },
                        transaction);
                });

            // =================================================
            // SUCCESS
            // =================================================

            await ShowAlertAsync(
                "Success",
                "User created successfully.");

            // Return to Users and refresh.
            if (BackToUsers != null)
                await BackToUsers();
        }
        catch (Exception ex)
        {
            await ShowAlertAsync(
                "Add User Error",
                ex.Message);
        }
    }

    // =====================================================
    // CANCEL
    // =====================================================

    private async void OnCancelClicked(object sender, EventArgs e)
    {
        if (BackToUsers != null)
            await BackToUsers();
    }

    // =====================================================
    // BACK
    // =====================================================

    private async void OnBackClicked(object sender, EventArgs e)
    {
        if (BackToUsers != null)
            await BackToUsers();
    }

    // =====================================================
    // DISPLAY ALERT
    // =====================================================

    private async Task ShowAlertAsync(string title, string message)
    {
        Page? page = GetHostPage();

        if (page != null)
            await page.DisplayAlert(title, message, "OK");
    }

    private Page? GetHostPage()
    {
        var mainPage = Application.Current?.MainPage;

        if (mainPage is NavigationPage navigationPage)
            return navigationPage.CurrentPage;

        return mainPage;
    }
}
