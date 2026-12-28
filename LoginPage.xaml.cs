using MauiAppMVVMDEMO.AdminPages;
using MauiAppMVVMDEMO.AdminPages;
using MauiAppMVVMDEMO.Helper;

namespace MauiAppMVVMDEMO.Pages;

public partial class LoginPage : ContentPage
{
    private readonly Login_Helper _loginHelper;
    private bool _isLoggingIn;

    public LoginPage()
    {
        InitializeComponent();

        NavigationPage.SetHasNavigationBar(this, false);

        _loginHelper = new Login_Helper();
    }

    private async void OnLoginButtonClicked(
        object sender,
        EventArgs e)
    {
        await user_loginProcess(sender as Button);
    }

    public async Task user_loginProcess(Button? loginButton = null)
    {
        if (_isLoggingIn)
            return;

        string username = UsernameEntry.Text?.Trim() ?? string.Empty;
        string password = PasswordEntry.Text ?? string.Empty;

        if (!_loginHelper.User_Validation(username, password))
        {
            await DisplayAlert(
                "Login",
                _loginHelper.LastError ?? "Please enter your login details.",
                "OK");

            return;
        }

        _isLoggingIn = true;

        if (loginButton != null)
            loginButton.IsEnabled = false;

        try
        {
            bool valid = await _loginHelper.ValidateUserAsync(
                username,
                password);

            if (!valid)
            {
                await DisplayAlert(
                    "Login Failed",
                    _loginHelper.LastError ?? "Unable to login.",
                    "OK");

                return;
            }

            if (_loginHelper.LoggedInAppRoleId == 1)
            {
                // Admin Login
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.MainPage =
                        new NavigationPage(new AdminDashboardPage());
                });
            }
            else if (_loginHelper.LoggedInAppRoleId == 2)
            {
                // Customer Login
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.MainPage = new AppShell();
                });
            }
            else
            {
                await DisplayAlert(
                    "Login Error",
                    "Invalid application role.",
                    "OK");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[LOGIN PAGE ERROR] {ex}");

            await DisplayAlert(
                "Login Error",
                "Unable to connect to the server. Please try again later.",
                "OK");
        }
        finally
        {
            _isLoggingIn = false;

            if (loginButton != null)
                loginButton.IsEnabled = true;
        }
    }
}