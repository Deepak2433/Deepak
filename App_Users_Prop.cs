using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Maui.Storage;


namespace MauiAppMVVMDEMO.Common
{

    public static class App_Users_Prop
    {
        public static Dictionary<string, object> _userDict = new Dictionary<string, object>();
    }

    public static class App_Dummy_Prop
    {


        private const string SubscribeJsonKey =
            "Subscribe_Json";

        private const string OverrideJsonKey =
            "Override_Json";

        private const string AddJsonKey =
    "Add_Json";

        private const string DeliveryKey = "DeliveryJson";

        private const string ProductJsonKey =
            "Product_Json";

        private const string PauseJsonKey = "Pause_Json";


        private const string DeliveredJsonKey = "Delivered_Json";




        // =====================================================
        // SUBSCRIPTION JSON
        // =====================================================



        // =====================================================
        // PRODUCT JSON
        // =====================================================

        public static string product_json
        {
            get
            {
                return Preferences.Get(
                    ProductJsonKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    ProductJsonKey,
                    value ?? string.Empty);
            }
        }



        public static string subscribe_json
        {
            get
            {
                return Preferences.Get(
                    SubscribeJsonKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    SubscribeJsonKey,
                    value ?? string.Empty);
            }
        }


        // =====================================================
        // OVERRIDE JSON
        // =====================================================

        public static string override_json
        {
            get
            {
                return Preferences.Get(
                    OverrideJsonKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    OverrideJsonKey,
                    value ?? string.Empty);
            }
        }

        public static string add_json
        {
            get
            {
                return Preferences.Get(
                    AddJsonKey,
                    string.Empty);
            }
            set
            {
                Preferences.Set(
             AddJsonKey,
             value ?? string.Empty);
            }
        }



        public static string delivery_json
        {
            get
            {
                return Preferences.Get(
                    DeliveryKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    DeliveryKey,
                    value ?? string.Empty);
            }
        }


        public static string pause_json
        {
            get
            {
                return Preferences.Get(
                    PauseJsonKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    PauseJsonKey,
                    value ?? string.Empty);
            }
        }


        public static string delivered_json
        {
            get
            {
                return Preferences.Get(
                    DeliveredJsonKey,
                    string.Empty);
            }

            set
            {
                Preferences.Set(
                    DeliveredJsonKey,
                    value ?? string.Empty);
            }
        }



        // =====================================================
        // CLEAR SUBSCRIPTION DATA
        // =====================================================

        public static void ClearSubscriptionData()
        {
            Preferences.Remove(
                SubscribeJsonKey);

            Preferences.Remove(
                OverrideJsonKey);
            Preferences.Remove(DeliveryKey);
            Preferences.Remove(AddJsonKey);
            Preferences.Remove(ProductJsonKey);
            Preferences.Remove(PauseJsonKey);
            Preferences.Remove(DeliveredJsonKey);
        }
    }
}
