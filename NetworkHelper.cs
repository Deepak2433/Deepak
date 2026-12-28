

using MauiAppMVVMDEMO.Common;
using Microsoft.Maui.Networking;


namespace MauiAppMVVMDEMO.Common
{
    public static class NetworkHelper
    {
        public static bool IsInternetAvailable()
        {
            return Connectivity.Current.NetworkAccess
                   == NetworkAccess.Internet;
        }

        public static event EventHandler<bool>?
            InternetStatusChanged;

        private static bool _lastStatus;
        private static bool _monitoring;

        public static void StartMonitoring()
        {
            if (_monitoring)
                return;

            _monitoring = true;

            _lastStatus =
                IsInternetAvailable();

            Connectivity.Current.ConnectivityChanged +=
                OnConnectivityChanged;
        }

        public static void StopMonitoring()
        {
            if (!_monitoring)
                return;

            Connectivity.Current.ConnectivityChanged -=
                OnConnectivityChanged;

            _monitoring = false;
        }

        private static void OnConnectivityChanged(
            object? sender,
            ConnectivityChangedEventArgs e)
        {
            bool isConnected =
                e.NetworkAccess ==
                NetworkAccess.Internet;

            if (_lastStatus == isConnected)
                return;

            _lastStatus = isConnected;

            MainThread.BeginInvokeOnMainThread(
                () =>
                {
                    InternetStatusChanged?.Invoke(
                        null,
                        isConnected);
                });
        }
    }
}
