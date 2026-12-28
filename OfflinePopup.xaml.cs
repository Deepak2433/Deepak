using CommunityToolkit.Maui.Views;
using MauiAppMVVMDEMO.Common;





namespace MauiAppMVVMDEMO.Pages
{
    public partial class OfflinePopup : Popup
    {
        public OfflinePopup()
        {
            InitializeComponent();
        }

        // =====================================================
        // RETRY BUTTON
        // =====================================================

        private async void RetryButton_Clicked(
            object sender,
            EventArgs e)
        {
            // Disable button while checking
            RetryButton.IsEnabled = false;

            RetryButton.Text = "Checking...";

            try
            {
                // Check actual internet availability
                bool isConnected =
                    NetworkHelper.IsInternetAvailable();

                // =================================================
                // INTERNET AVAILABLE
                // =================================================

                if (isConnected)
                {
                    // Close popup
                    await CloseAsync();
                }
                else
                {
                    // =================================================
                    // STILL OFFLINE
                    // =================================================

                    await Application.Current!
                        .Windows[0]
                        .Page!
                        .DisplayAlertAsync(
                            "No Internet",
                            "Internet is still unavailable. Please connect to the internet and try again.",
                            "OK");
                }
            }
            finally
            {
                // Enable button again
                RetryButton.IsEnabled = true;

                RetryButton.Text = "Retry";
            }
        }
    }
}