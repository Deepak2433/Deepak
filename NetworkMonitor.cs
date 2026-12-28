
using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Views;
using MauiAppMVVMDEMO.Pages;

namespace MauiAppMVVMDEMO.Common
{
    public static class NetworkMonitor
    {
        private static bool _started;
        private static OfflinePopup? _offlinePopup;

        public static void Start()
        {
            if (_started)
                return;

            _started = true;

            NetworkHelper.InternetStatusChanged +=
                OnInternetStatusChanged;

            if (!NetworkHelper.IsInternetAvailable())
            {
                ShowOfflinePopup();
            }
        }

        public static void Stop()
        {
            if (!_started)
                return;

            NetworkHelper.InternetStatusChanged -=
                OnInternetStatusChanged;

            _started = false;
        }

        private static void OnInternetStatusChanged(
            object? sender,
            bool isConnected)
        {
            MainThread.BeginInvokeOnMainThread(
                async () =>
                {
                    if (isConnected)
                    {
                        await CloseOfflinePopup();
                        return;
                    }

                    ShowOfflinePopup();
                });
        }

        private static void ShowOfflinePopup()
        {
            MainThread.BeginInvokeOnMainThread(
                async () =>
                {
                    if (_offlinePopup != null)
                        return;

                    Page? currentPage =
                        Application.Current?
                            .Windows
                            .FirstOrDefault()?
                            .Page;

                    if (currentPage == null)
                        return;

                    OfflinePopup popup =
                        new OfflinePopup();

                    _offlinePopup = popup;

                    popup.Closed +=
                        (_, _) =>
                        {
                            if (ReferenceEquals(
                                _offlinePopup,
                                popup))
                            {
                                _offlinePopup = null;
                            }
                        };

                    try
                    {
                        await currentPage.ShowPopupAsync(
                            popup);
                    }
                    catch
                    {
                        _offlinePopup = null;
                    }
                });
        }

        private static async Task CloseOfflinePopup()
        {
            if (_offlinePopup == null)
                return;

            OfflinePopup popup =
                _offlinePopup;

            _offlinePopup = null;

            try
            {
                await popup.CloseAsync();
            }
            catch
            {
            }
        }
    }
}

