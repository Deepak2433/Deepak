
using MauiAppMVVMDEMO.Common;
using FreshFarm.Database;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.Pages.ProductPages
{
    public static class AddHelper
    {
        // =====================================================
        // DATABASE HELPER
        // =====================================================

        private static readonly Conn_Helper connHelper =
            new Conn_Helper();


        // =====================================================
        // GET ADD DELIVERY DATE
        // BEFORE 10 PM  -> TOMORROW
        // AT/AFTER 10 PM -> DAY AFTER TOMORROW
        // =====================================================

        public static DateTime GetAddDeliveryDate()
        {
            DateTime now = DateTime.Now;

            if (now.TimeOfDay < new TimeSpan(22, 0, 0))
            {
                return DateTime.Today.AddDays(1);
            }

            return DateTime.Today.AddDays(2);
        }


        // =====================================================
        // GET ALL ADD DATA FROM SQL
        // =====================================================

        public static async Task<List<AddData>> GetAddsAsync()
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return new List<AddData>();

                string query = @"
                    SELECT
                        p.ProductName AS ProductName,
                        a.AdditionalQuantity AS Quantity,
                        CONVERT(VARCHAR(10), a.DeliveryDate, 23)
                            AS DeliveryDate
                    FROM dbo.Subscription_Additions a
                    INNER JOIN dbo.Products p
                        ON p.ProductId = a.ProductId
                    WHERE a.CredentialId = @CredentialId
                    ORDER BY a.DeliveryDate;";

                var result =
                    await connHelper.QueryAsync<AddData>(
                        query,
                        new
                        {
                            CredentialId = credentialId
                        });

                return result.ToList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "GetAddsAsync Error: " + ex);

                return new List<AddData>();
            }
        }


        // =====================================================
        // GET ADD QUANTITY FOR PRODUCT + DELIVERY DATE
        // =====================================================

        public static async Task<int> GetAddQuantityAsync(
            string productName,
            DateTime deliveryDate)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return 0;

                string query = @"
                    SELECT
                        ISNULL(SUM(a.AdditionalQuantity), 0)
                    FROM dbo.Subscription_Additions a
                    INNER JOIN dbo.Products p
                        ON p.ProductId = a.ProductId
                    WHERE a.CredentialId = @CredentialId
                      AND p.ProductName = @ProductName
                      AND a.DeliveryDate = @DeliveryDate;";

                return await connHelper.QuerySingleOrDefaultAsync<int>(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        ProductName = productName,
                        DeliveryDate = deliveryDate.Date
                    });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "GetAddQuantityAsync Error: " + ex);

                return 0;
            }
        }


        // =====================================================
        // GET CURRENT / NEXT ADD QUANTITY
        // =====================================================

        public static async Task<int> GetAddQuantityAsync(
            string productName)
        {
            DateTime deliveryDate = GetAddDeliveryDate();

            return await GetAddQuantityAsync(
                productName,
                deliveryDate);
        }


        // =====================================================
        // GET ADD DATA FOR PRODUCT
        // =====================================================

        public static async Task<AddData?> GetAddAsync(
            string productName)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return null;

                string query = @"
                    SELECT TOP 1
                        p.ProductName AS ProductName,
                        a.AdditionalQuantity AS Quantity,
                        CONVERT(VARCHAR(10), a.DeliveryDate, 23)
                            AS DeliveryDate
                    FROM dbo.Subscription_Additions a
                    INNER JOIN dbo.Products p
                        ON p.ProductId = a.ProductId
                    WHERE a.CredentialId = @CredentialId
                      AND p.ProductName = @ProductName
                      AND a.DeliveryDate >= @Today
                    ORDER BY a.DeliveryDate;";

                return await connHelper.QuerySingleOrDefaultAsync<AddData>(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        ProductName = productName,
                        Today = DateTime.Today
                    });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "GetAddAsync Error: " + ex);

                return null;
            }
        }


        // =====================================================
        // SET ADD QUANTITY IN SQL
        //
        // WORKS WITH OR WITHOUT SUBSCRIPTION
        //
        // RETURNS:
        // true  = SQL SAVE SUCCESS
        // false = SQL SAVE FAILED
        // =====================================================

        public static async Task<bool> SetAddQuantityAsync(
            string productName,
            int quantity,
            DateTime deliveryDate)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return false;

                string query = @"
                    SET XACT_ABORT ON;

                    BEGIN TRY

                        BEGIN TRANSACTION;

                        DECLARE @ProductId NVARCHAR(100);
                        DECLARE @SubscriptionId UNIQUEIDENTIFIER = NULL;

                        -- FIND PRODUCT

                        SELECT TOP 1
                            @ProductId = p.ProductId
                        FROM dbo.Products p
                        WHERE p.ProductName = @ProductName;

                        IF @ProductId IS NULL
                        BEGIN
                            THROW 50001, 'Product not found.', 1;
                        END;


                        -- FIND ACTIVE SUBSCRIPTION IF AVAILABLE

                        SELECT TOP 1
                            @SubscriptionId = s.SubscriptionId
                        FROM dbo.Subscriptions s
                        WHERE s.CredentialId = @CredentialId
                          AND s.ProductId = @ProductId
                          AND s.Status = 'Active'
                        ORDER BY s.StartDate DESC;


                        -- ZERO QUANTITY = DELETE ADD RECORD

                        IF @Quantity <= 0
                        BEGIN

                            DELETE FROM dbo.Subscription_Additions
                            WHERE CredentialId = @CredentialId
                              AND ProductId = @ProductId
                              AND DeliveryDate = @DeliveryDate;

                            COMMIT TRANSACTION;

                            RETURN;
                        END;


                        -- UPDATE EXISTING RECORD

                        UPDATE a WITH (UPDLOCK, HOLDLOCK)
                        SET
                            a.SubscriptionId = @SubscriptionId,
                            a.AdditionalQuantity = @Quantity,
                            a.ModifiedDate = SYSDATETIME()
                        FROM dbo.Subscription_Additions a
                        WHERE a.CredentialId = @CredentialId
                          AND a.ProductId = @ProductId
                          AND a.DeliveryDate = @DeliveryDate;


                        -- INSERT IF RECORD DOES NOT EXIST

                        IF @@ROWCOUNT = 0
                        BEGIN

                            INSERT INTO dbo.Subscription_Additions
                            (
                                SubscriptionId,
                                CredentialId,
                                ProductId,
                                DeliveryDate,
                                AdditionalQuantity
                            )
                            VALUES
                            (
                                @SubscriptionId,
                                @CredentialId,
                                @ProductId,
                                @DeliveryDate,
                                @Quantity
                            );

                        END;

                        COMMIT TRANSACTION;

                    END TRY

                    BEGIN CATCH

                        IF @@TRANCOUNT > 0
                            ROLLBACK TRANSACTION;

                        THROW;

                    END CATCH;";

                await connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        ProductName = productName,
                        Quantity = quantity,
                        DeliveryDate = deliveryDate.Date
                    });

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "SetAddQuantityAsync Error: " + ex);

                return false;
            }
        }


        // =====================================================
        // REMOVE ALL ADD DATA FOR PRODUCT
        // =====================================================

        public static async Task<bool> RemoveAddAsync(
            string productName)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return false;

                string query = @"
                    DELETE a
                    FROM dbo.Subscription_Additions a
                    INNER JOIN dbo.Products p
                        ON p.ProductId = a.ProductId
                    WHERE a.CredentialId = @CredentialId
                      AND p.ProductName = @ProductName;";

                await connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        ProductName = productName
                    });

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "RemoveAddAsync Error: " + ex);

                return false;
            }
        }


        // =====================================================
        // REMOVE ADD FOR SPECIFIC PRODUCT + DATE
        // =====================================================

        public static async Task<bool> RemoveAddAsync(
            string productName,
            DateTime deliveryDate)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return false;

                string query = @"
                    DELETE a
                    FROM dbo.Subscription_Additions a
                    INNER JOIN dbo.Products p
                        ON p.ProductId = a.ProductId
                    WHERE a.CredentialId = @CredentialId
                      AND p.ProductName = @ProductName
                      AND a.DeliveryDate = @DeliveryDate;";

                await connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        CredentialId = credentialId,
                        ProductName = productName,
                        DeliveryDate = deliveryDate.Date
                    });

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "RemoveAddAsync Error: " + ex);

                return false;
            }
        }
    }
}
