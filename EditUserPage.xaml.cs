
using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Controls;
using System;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages;

public partial class EditUserPage : ContentView
{
    private readonly Conn_Helper _connHelper = new Conn_Helper();

    private string _userId = "";

    private bool _hasLogin = false;

    // Return to Users page inside Dashboard.
    public Func<Task>? BackToUsers { get; set; }

    public EditUserPage()
    {
        InitializeComponent();
    }

    // =====================================================
    // LOAD USER DETAILS
    // =====================================================

    public async Task LoadUserAsync(string userId)
    {
        _userId = userId;

        try
        {
            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            string query = @"
                SELECT
                    m.Id,
                    m.Name,
                    ac.AppRoleId,
                    ac.Pwd AS CurrentPassword,

                    CASE
                        WHEN ac.Id IS NULL THEN 0
                        ELSE 1
                    END AS HasLogin

                FROM dbo.Masters m

                LEFT JOIN dbo.App_Credentials ac
                    ON ac.Id = m.Id

                WHERE m.Id = @UserId;";

            var user =
                await _connHelper.QuerySingleOrDefaultAsync<EditUserData>(
                    query,
                    new { UserId = _userId });

            if (user == null)
            {
                await ShowAlertAsync(
                    "User Not Found",
                    "The selected user could not be found.");

                if (BackToUsers != null)
                    await BackToUsers();

                return;
            }

            // USER ID
            UserIdEntry.Text = user.Id;

            // USER NAME
            NameEntry.Text = user.Name;

            // CLEAR NEW PASSWORD WHEN LOADING A USER
            NewPasswordEntry.Text = "";

            // LOGIN DETAILS
            _hasLogin = user.HasLogin;

            if (_hasLogin)
            {
                AppRolePicker.IsEnabled = true;
                CurrentPasswordEntry.IsEnabled = true;
                NewPasswordEntry.IsEnabled = true;

                AppRolePicker.SelectedIndex =
                    user.AppRoleId == 1 ? 0 :
                    user.AppRoleId == 2 ? 1 : -1;

                CurrentPasswordEntry.Text =
                    user.CurrentPassword ?? "";

                NoLoginLabel.IsVisible = false;
            }
            else
            {
                AppRolePicker.SelectedIndex = -1;

                AppRolePicker.IsEnabled = false;
                CurrentPasswordEntry.IsEnabled = false;
                NewPasswordEntry.IsEnabled = false;

                CurrentPasswordEntry.Text = "";

                NoLoginLabel.IsVisible = true;
            }

            // RESET PASSWORD VISIBILITY
            CurrentPasswordEntry.IsPassword = true;
            NewPasswordEntry.IsPassword = true;

            CurrentPasswordEyeButton.Text = "👁";
            NewPasswordEyeButton.Text = "👁";
        }
        catch (Exception ex)
        {
            await ShowAlertAsync("Load Error", ex.Message);
        }
        finally
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // =====================================================
    // CURRENT PASSWORD SHOW / HIDE
    // =====================================================

    private void OnCurrentPasswordEyeClicked(
        object sender,
        EventArgs e)
    {
        CurrentPasswordEntry.IsPassword =
            !CurrentPasswordEntry.IsPassword;

        CurrentPasswordEyeButton.Text =
            CurrentPasswordEntry.IsPassword ? "👁" : "🙈";
    }

    // =====================================================
    // NEW PASSWORD SHOW / HIDE
    // =====================================================

    private void OnNewPasswordEyeClicked(
        object sender,
        EventArgs e)
    {
        NewPasswordEntry.IsPassword =
            !NewPasswordEntry.IsPassword;

        NewPasswordEyeButton.Text =
            NewPasswordEntry.IsPassword ? "👁" : "🙈";
    }

    // =====================================================
    // UPDATE USER
    // =====================================================

    private async void OnUpdateUserClicked(
        object sender,
        EventArgs e)
    {
        try
        {
            string name = NameEntry.Text?.Trim() ?? "";

            string newPassword = NewPasswordEntry.Text ?? "";

            if (string.IsNullOrWhiteSpace(name))
            {
                await ShowAlertAsync(
                    "Validation",
                    "Please enter the user name.");

                return;
            }

            int? appRoleId = null;

            if (_hasLogin)
            {
                if (AppRolePicker.SelectedIndex == -1)
                {
                    await ShowAlertAsync(
                        "Validation",
                        "Please select an application role.");

                    return;
                }

                appRoleId =
                    AppRolePicker.SelectedIndex == 0 ? 1 : 2;
            }

            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            await _connHelper.ExecuteInTransactionAsync(
                async (connection, transaction) =>
                {
                    // =====================================
                    // 1. UPDATE USER NAME
                    // =====================================

                    string updateMaster = @"
                        UPDATE dbo.Masters
                        SET Name = @Name
                        WHERE Id = @UserId;";

                    await connection.ExecuteAsync(
                        updateMaster,
                        new
                        {
                            Name = name,
                            UserId = _userId
                        },
                        transaction);

                    // =====================================
                    // 2. UPDATE LOGIN DETAILS
                    // =====================================

                    if (_hasLogin)
                    {
                        string updateCredentials = @"
                            UPDATE dbo.App_Credentials
                            SET
                                AppRoleId = @AppRoleId,
                                RoleId = @RoleId,
                                Pwd = CASE
                                    WHEN @NewPassword <> ''
                                    THEN @NewPassword
                                    ELSE Pwd
                                END
                            WHERE Id = @UserId;";

                        await connection.ExecuteAsync(
                            updateCredentials,
                            new
                            {
                                AppRoleId = appRoleId,
                                RoleId = appRoleId!.Value.ToString(),
                                NewPassword = newPassword,
                                UserId = _userId
                            },
                            transaction);
                    }
                });

            await ShowAlertAsync(
                "Success",
                "User details updated successfully.");

            // Return to Users and refresh the list.
            if (BackToUsers != null)
                await BackToUsers();
        }
        catch (Exception ex)
        {
            await ShowAlertAsync(
                "Update Error",
                ex.Message);
        }
        finally
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // =====================================================
    // BACK
    // =====================================================

    private async void OnBackClicked(
        object sender,
        EventArgs e)
    {
        if (BackToUsers != null)
            await BackToUsers();
    }

    // =====================================================
    // DISPLAY ALERT
    // =====================================================

    private async Task ShowAlertAsync(
        string title,
        string message)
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

// =========================================================
// USER DATA MODEL
// =========================================================

public class EditUserData
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public int? AppRoleId { get; set; }

    public string? CurrentPassword { get; set; }

    public bool HasLogin { get; set; }
}
