
using FreshFarm.Database;
using MauiAppMVVMDEMO.Pages.Common;
using MauiAppMVVMDEMO.Pages.ProductPages;
using Microsoft.Maui.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.Common
{
    public static class DeliveredHelper
    {
        private static readonly Conn_Helper connHelper = new Conn_Helper();

        // =====================================================
        // GET ALL DELIVERED PRODUCTS FROM SQL
        // =====================================================

        public static async Task<List<DeliveryData>> GetDeliveredOrdersAsync()
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return new List<DeliveryData>();

                string query = @"
                    SELECT
                        p.ProductName AS ProductName,
                        CONVERT(VARCHAR(10), o.DeliveryDate, 23) AS DeliveryDate,
                        i.Quantity AS Quantity,
                        i.DeliveryStatus AS Status,
                        CONVERT(VARCHAR(36), o.OrderId) AS OrderId,
                        CONVERT(VARCHAR(36), i.SubscriptionId) AS SubscriptionId
                    FROM dbo.Delivery_Orders o
                    INNER JOIN dbo.Delivery_Order_Items i
                        ON o.OrderId = i.OrderId
                    INNER JOIN dbo.Products p
                        ON i.ProductId = p.ProductId
                    WHERE
                        o.CredentialId = @CredentialId
                        AND i.DeliveryStatus = 'Delivered'
                    ORDER BY
                        o.DeliveryDate DESC,
                        p.ProductName;";

                return (await connHelper.QueryAsync<DeliveryData>(
                    query,
                    new { CredentialId = credentialId }))
                    .ToList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"GetDeliveredOrdersAsync Error: {ex}");

                return new List<DeliveryData>();
            }
        }


        // =====================================================
        // MOVE COMPLETED DELIVERIES TO DELIVERED STATUS
        //
        // AFTER 7:00 AM INDIA TIME
        //
        // SQL:
        // Delivery_Order_Items.DeliveryStatus
        // Pending -> Delivered
        // =====================================================

        public static async Task MoveCompletedDeliveriesAsync()
        {
            try
            {
                DateTime indiaNow =
                    DeliveryHelper.GetIndiaNow();

                // Do not complete deliveries before 7 AM.
                if (indiaNow.TimeOfDay < new TimeSpan(7, 0, 0))
                    return;

                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return;

                string query = @"
                    UPDATE i
                    SET i.DeliveryStatus = 'Delivered'
                    FROM dbo.Delivery_Order_Items i
                    INNER JOIN dbo.Delivery_Orders o
                        ON i.OrderId = o.OrderId
                    WHERE
                        o.CredentialId = @CredentialId
                        AND o.DeliveryDate <= @Today
                        AND i.DeliveryStatus = 'Pending'
                        AND i.Quantity > 0;";

                await connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        Today = indiaNow.Date
                    });

                System.Diagnostics.Debug.WriteLine(
                    "Completed deliveries updated in SQL.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"MoveCompletedDeliveriesAsync Error: {ex}");
            }
        }


        // =====================================================
        // GET DELIVERED PRODUCTS FOR ONE DATE
        // =====================================================

        public static async Task<List<DeliveryData>>
            GetDeliveredOrdersByDateAsync(DateTime date)
        {
            try
            {
                List<DeliveryData> deliveries =
                    await GetDeliveredOrdersAsync();

                return deliveries
                    .Where(x =>
                        DateTime.TryParse(
                            x.DeliveryDate,
                            out DateTime deliveryDate)
                        &&
                        deliveryDate.Date == date.Date)
                    .ToList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"GetDeliveredOrdersByDateAsync Error: {ex}");

                return new List<DeliveryData>();
            }
        }


        // =====================================================
        // CHECK WHETHER PRODUCT IS ALREADY DELIVERED
        // =====================================================

        public static async Task<bool> IsDeliveredAsync(
            string productName,
            DateTime date)
        {
            try
            {
                List<DeliveryData> deliveries =
                    await GetDeliveredOrdersByDateAsync(date);

                return deliveries.Any(x =>
                    string.Equals(
                        x.ProductName?.Trim(),
                        productName?.Trim(),
                        StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }
    }
}
