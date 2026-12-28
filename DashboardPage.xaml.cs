using MauiAppMVVMDEMO.Pages.AccountPages;

namespace MauiAppMVVMDEMO.Pages.HomePages;




public partial class DashboardPage : ContentPage
{
	public DashboardPage()
	{
		InitializeComponent();

        NavigationPage.SetHasNavigationBar(this, false);
    }

    private async void Products_Clicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new ProductsPage());
    }

    private async void MyOrders_Clicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new MyOrdersPage());
    }

    private async void Home_Clicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new HomePage());
    }

    

    private async  void Account_Clicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new AccountPage());
    }
}