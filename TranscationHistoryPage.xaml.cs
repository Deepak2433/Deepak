namespace MauiAppMVVMDEMO.Pages;

public partial class TranscationHistoryPage : ContentPage
{
	public TranscationHistoryPage()
	{
		InitializeComponent();
	}

    private async void OnClickP_Clicked(object sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }
}