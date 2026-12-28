
using FreshFarm.Database.Services;
using MauiAppMVVMDEMO.Common;

namespace MauiAppMVVMDEMO.Pages;


using Microsoft.Extensions.DependencyInjection;

public partial class Splash : ContentPage
{
    public Splash()
    {
        InitializeComponent();
        NetworkMonitor.Start();

    }


    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await Task.Delay(2000);

        bool isLoggedIn =
            Preferences.Get("IsLoggedIn", false);

        if (isLoggedIn)
        {
            Application.Current!.MainPage =
                new AppShell();
        }
        else
        {
            /*DatabaseService databaseService =
                IPlatformApplication.Current!
                    .Services
                    .GetRequiredService<DatabaseService>();*/

            Application.Current!.MainPage =
                new NavigationPage(
                    new LoginPage());
        }
    }
}