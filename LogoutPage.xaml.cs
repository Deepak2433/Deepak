using FreshFarm.Database.Services;
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Pages.AccountPages;
using Microsoft.Extensions.DependencyInjection;

namespace MauiAppMVVMDEMO.Pages;

public partial class LogoutPage : ContentPage
{
    public LogoutPage()
    {
        InitializeComponent();
    }

    // =========================================================
    // LOGOUT
    // =========================================================

    private async void ChangePassword_Tapped(
    object sender,
    TappedEventArgs e)
    {
        await Navigation.PushAsync(
            new ChangePasswordPage());
    }

    private async void Logout_Tapped(
        object sender,
        TappedEventArgs e)
    {
        bool answer =
            await DisplayAlert(
                "Logout",
                "Are you sure you want to logout?",
                "Yes",
                "No");

        if (!answer)
            return;

        // =====================================================
        // CLEAR LOGIN SESSION
        // =====================================================

        new MauiAppMVVMDEMO.Helper.Login_Helper().Logout();

        App_Users_Prop._userDict.Clear();

        // =====================================================
        // GET DATABASE SERVICE FROM DI
        // =====================================================

        //DatabaseService databaseService =
        //    IPlatformApplication.Current!
        //        .Services
        //        .GetRequiredService<DatabaseService>();

        // =====================================================
        // OPEN LOGIN PAGE
        // =====================================================

        Application.Current!.MainPage =
            new NavigationPage(
                new LoginPage());
    }
}