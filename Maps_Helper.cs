using System;
using System.Collections.Generic;
using System.Text;

namespace MauiAppMVVMDEMO.Helper
{
    public class Maps_Helper
    {
        public async Task<Dictionary<string, object>> GetLocation_Info()
        {
            Dictionary<string, object> location_dict = new Dictionary<string, object>();
            if (await Verify_permissions())
            {
                try
                {
                    var location = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium));
                    if (location != null)
                    {
                        location_dict.Add("Latitude", location.Latitude);
                        location_dict.Add("Longitude", location.Longitude);
                    }
                }
                catch { }
            }
            return location_dict;
        }

        public async Task<bool> Verify_permissions()
        {
            var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

            if (status == PermissionStatus.Granted)
            {
                return true;
            }
            return false;
        }

        public async Task<bool> VerifyLocationPermissionAsync()
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();

            if (status == PermissionStatus.Granted)
                return true;

            if (status == PermissionStatus.Denied)
            {
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

                if (status == PermissionStatus.Granted)
                    return true;
            }

            // If permanently denied
            if (status == PermissionStatus.Denied)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "Permission Required",
                    "Location permission is required to continue. Please enable it from Settings.",
                    "OK");

                AppInfo.ShowSettingsUI();
            }

            return false;
        }
    }
}
