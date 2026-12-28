
using FreshFarm.Database;

namespace MauiAppMVVMDEMO.DatabaseTest;

public partial class TailscaleTestPage : ContentPage
{
    private readonly Conn_Helper _connHelper = new();

    public TailscaleTestPage()
    {
        InitializeComponent();
    }

    private async void TestButton_Clicked(
        object sender, EventArgs e)
    {
        TestButton.IsEnabled = false;
        LoadingIndicator.IsVisible = true;
        LoadingIndicator.IsRunning = true;

        ResultLabel.Text = "Connecting to FreshFarm database...";
        ResultLabel.TextColor = Colors.Black;

        try
        {
            string result =
                await _connHelper.TestDatabaseConnectionAsync();

            ResultLabel.Text = result;

            ResultLabel.TextColor =
                result.StartsWith("CONNECTED")
                    ? Colors.Green
                    : Colors.Red;
        }
        catch (Exception ex)
        {
            ResultLabel.Text = ex.Message;
            ResultLabel.TextColor = Colors.Red;
        }
        finally
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            TestButton.IsEnabled = true;
        }
    }
}
