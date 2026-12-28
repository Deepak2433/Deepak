
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Storage;

namespace MauiAppMVVMDEMO.Common
{
    public static class DeliveryAddressHelper
    {
        private const string AddressStorageKeyPrefix =
            "delivery_address_";

        private const string LegacyAddressStorageKey =
            "delivery_address";

        private const string CredentialIdPreferenceKey =
            "CredentialId";

        public const string PetAtHomeInstruction = "Pet At Home";
        public const string LeaveAtDoorInstruction = "Leave At Door";
        public const string PlaceInBagInstruction = "Place in Bag";
        public const string RingBellInstruction = "Ring the Bell";
        public const string LeaveWithSecurityInstruction = "Leave with Security";
        public const string LeaveOnShoeRackInstruction = "Leave on Shoe Rack";

        private static string GetCurrentCredentialId()
        {
            return Preferences.Default
                .Get(CredentialIdPreferenceKey, string.Empty)
                .Trim();
        }

        private static string? GetCurrentAddressStorageKey()
        {
            string credentialId = GetCurrentCredentialId();

            if (string.IsNullOrWhiteSpace(credentialId))
                return null;

            // Generate a separate, safe storage key for each account.
            byte[] bytes = Encoding.UTF8.GetBytes(credentialId);
            byte[] hash = SHA256.HashData(bytes);

            return AddressStorageKeyPrefix +
                   Convert.ToHexString(hash);
        }

        private static DeliveryAddressData GetDefaultAddress()
        {
            return new DeliveryAddressData
            {
                Label = "VJA",
                FullAddress =
                    "M.G.Road (Bandar Road),Vijayawada\n" +
                    "NTR District,Andhra Pradesh",
                Latitude = 0,
                Longitude = 0,
                SelectedInstruction = string.Empty
            };
        }

        public static DeliveryAddressData GetAddress()
        {
            try
            {
                string? storageKey = GetCurrentAddressStorageKey();

                // Never read the old shared cache when the user is
                // not authenticated.
                if (storageKey == null)
                    return GetDefaultAddress();

                string json = Preferences.Default.Get(
                    storageKey,
                    string.Empty);

                if (string.IsNullOrWhiteSpace(json))
                    return GetDefaultAddress();

                DeliveryAddressData? address =
                    JsonSerializer.Deserialize<DeliveryAddressData>(json);

                return address ?? GetDefaultAddress();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error loading user delivery address: {ex}");

                return GetDefaultAddress();
            }
        }

        public static bool SaveAddress(DeliveryAddressData address)
        {
            try
            {
                if (address == null)
                    return false;

                string? storageKey = GetCurrentAddressStorageKey();

                // Never save address information into a shared,
                // account-independent preference.
                if (storageKey == null)
                {
                    System.Diagnostics.Debug.WriteLine(
                        "Cannot save address: CredentialId is missing.");

                    return false;
                }

                string json = JsonSerializer.Serialize(address);

                Preferences.Default.Set(storageKey, json);

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error saving user delivery address: {ex}");

                return false;
            }
        }

        public static bool SaveDeliveryInstruction(
            string selectedInstruction)
        {
            try
            {
                DeliveryAddressData address = GetAddress();

                address.SelectedInstruction =
                    selectedInstruction ?? string.Empty;

                return SaveAddress(address);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error saving delivery instruction: {ex}");

                return false;
            }
        }

        public static string GetSelectedDeliveryInstruction()
        {
            try
            {
                return GetAddress().SelectedInstruction
                       ?? string.Empty;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error reading delivery instruction: {ex}");

                return string.Empty;
            }
        }

        public static bool ClearDeliveryInstruction()
        {
            try
            {
                DeliveryAddressData address = GetAddress();
                address.SelectedInstruction = string.Empty;

                return SaveAddress(address);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error clearing delivery instruction: {ex}");

                return false;
            }
        }

        public static bool IsInstructionSelected(string instruction)
        {
            return string.Equals(
                GetSelectedDeliveryInstruction(),
                instruction,
                StringComparison.Ordinal);
        }

        public static bool HasSavedAddress()
        {
            try
            {
                string? storageKey = GetCurrentAddressStorageKey();

                if (storageKey == null)
                    return false;

                return Preferences.Default.ContainsKey(storageKey);
            }
            catch
            {
                return false;
            }
        }

        public static void ClearAddress()
        {
            try
            {
                string? storageKey = GetCurrentAddressStorageKey();

                // Clear only the currently authenticated user's cache.
                if (storageKey != null)
                    Preferences.Default.Remove(storageKey);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Error clearing user delivery address: {ex}");
            }
        }
    }

    public class DeliveryAddressData
    {
        public string Label { get; set; } = string.Empty;

        public string FullAddress { get; set; } = string.Empty;

        public double Latitude { get; set; }

        public double Longitude { get; set; }

        public string SelectedInstruction { get; set; } =
            string.Empty;

        public string DoorNumber { get; set; } = string.Empty;

        public string HouseName { get; set; } = string.Empty;

        public string StreetName { get; set; } = string.Empty;
    }
}
