using MauiAppMVVMDEMO.Pages.Common;
using MauiAppMVVMDEMO.Pages.ProductPages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using FreshFarm.Database;
using System.Threading;

namespace MauiAppMVVMDEMO.Common
{
    public static class DeliveryHelper
    {

        // =====================================================
        // PREVENT MULTIPLE DELIVERY GENERATION CALLS
        // =====================================================

        private static readonly SemaphoreSlim _deliveryGenerationLock =
            new SemaphoreSlim(1, 1);
        // =====================================================
        // CUT-OFF TIME
        // 10:00 PM
        // =====================================================

        public static readonly TimeSpan CutOffTime =
        new TimeSpan(22, 0, 0);

        // =====================================================
        // DELIVERY COMPLETION TIME
        // 7:00 AM
        // =====================================================

        public static readonly TimeSpan DeliveryCompletionTime =
            new TimeSpan(7, 0, 0);


        // =====================================================
        // GET INDIA TIME
        // =====================================================

        public static DateTime GetIndiaNow()
        {
            try
            {
                // UTC is independent of Windows/Android timezone settings
                DateTime utcNow = DateTime.UtcNow;

                // India Standard Time = UTC + 05:30
                DateTime indiaNow =
                    utcNow.AddHours(5)
                         .AddMinutes(30);

                return indiaNow;
            }
            catch
            {
                // Safety fallback
                return DateTime.UtcNow
                    .AddHours(5)
                    .AddMinutes(30);
            }
        }


        // =====================================================
        // GET INDIA TODAY
        // =====================================================

        public static DateTime GetIndiaToday()
        {
            return GetIndiaNow().Date;
        }


        // =====================================================
        // GET MINIMUM EDITABLE DELIVERY DATE
        // =====================================================

        public static DateTime GetMinimumEditableDeliveryDate()
        {
            DateTime indiaNow =
                GetIndiaNow();

            DateTime indiaToday =
                indiaNow.Date;

            TimeSpan currentTime =
                indiaNow.TimeOfDay;


            // =================================================
            // DEBUG
            // =================================================

            System.Diagnostics.Debug.WriteLine(
                "======================================");

            System.Diagnostics.Debug.WriteLine(
                $"UTC NOW     : {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");

            System.Diagnostics.Debug.WriteLine(
                $"INDIA NOW   : {indiaNow:yyyy-MM-dd HH:mm:ss}");

            System.Diagnostics.Debug.WriteLine(
                $"INDIA TIME  : {currentTime}");

            System.Diagnostics.Debug.WriteLine(
                $"CUT OFF     : {CutOffTime}");



            // =================================================
            // BEFORE 10 PM
            // =================================================

            if (currentTime < CutOffTime)
            {
                DateTime tomorrow =
                    indiaToday.AddDays(1);

                System.Diagnostics.Debug.WriteLine(
                    $"RULE        : BEFORE 10 PM");

                System.Diagnostics.Debug.WriteLine(
                    $"DELIVERY    : {tomorrow:yyyy-MM-dd}");

                System.Diagnostics.Debug.WriteLine(
                    "======================================");

                return tomorrow;
            }

            DateTime dayAfterTomorrow =
       indiaToday.AddDays(2);

            System.Diagnostics.Debug.WriteLine(
                $"RULE        : 10 PM OR AFTER");

            System.Diagnostics.Debug.WriteLine(
                $"DELIVERY    : {dayAfterTomorrow:yyyy-MM-dd}");

            System.Diagnostics.Debug.WriteLine(
                "======================================");

            return dayAfterTomorrow;
        }

        private class DeliverySubscriptionRow
        {
            public Guid SubscriptionId { get; set; }
            public string CredentialId { get; set; } = string.Empty;
            public string ProductId { get; set; } = string.Empty;
            public string ProductName { get; set; } = string.Empty;

            public int Quantity { get; set; }
            public int SucceedingDayQuantity { get; set; }

            public DateTime StartDate { get; set; }
            public bool IsPaused { get; set; }
            public string Status { get; set; } = string.Empty;

            public string ScheduleType { get; set; } = string.Empty;
            public int? IntervalDays { get; set; }
            public int? DayOfWeek { get; set; }
        }

        private class DeliveryOverrideRow
        {
            public Guid SubscriptionId { get; set; }
            public DateTime OverrideDate { get; set; }
            public int OverrideQuantity { get; set; }
        }

        private class DeliveryPauseRow
        {
            public Guid SubscriptionId { get; set; }
            public string PauseType { get; set; } = string.Empty;
            public DateTime PauseStartDate { get; set; }
            public DateTime? PauseEndDate { get; set; }
            public bool IsActive { get; set; }
        }


        private class DeliveryAdditionRow
        {
            public Guid? SubscriptionId { get; set; }

            public string ProductId { get; set; } = string.Empty;

            public DateTime DeliveryDate { get; set; }

            public int AdditionalQuantity { get; set; }
        }

        // =====================================================
        // LOAD DELIVERY RECORDS FROM SQL SERVER
        // =====================================================


        public static async Task<List<DeliveryData>> GetDeliveriesFromSqlAsync()
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return new List<DeliveryData>();

                Conn_Helper connHelper = new Conn_Helper();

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
                AND i.Quantity > 0
                AND
                (
                    -- Subscription-based delivery
                    i.SubscriptionId IS NOT NULL

                    OR

                    -- Standalone delivery must have an active Add record
                    EXISTS
                    (
                        SELECT 1
                        FROM dbo.Subscription_Additions a
                        WHERE a.CredentialId = o.CredentialId
                          AND a.ProductId = i.ProductId
                          AND a.DeliveryDate = o.DeliveryDate
                          AND a.SubscriptionId IS NULL
                          AND a.AdditionalQuantity > 0
                    )
                )
            ORDER BY
                o.DeliveryDate,
                p.ProductName;
        ";

                List<DeliveryData> deliveries =
                    (await connHelper.QueryAsync<DeliveryData>(
                        query,
                        new { CredentialId = credentialId }))
                    .ToList();

                return deliveries;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"GetDeliveriesFromSqlAsync Error: {ex}");

                return new List<DeliveryData>();
            }
        }



        // =====================================================
        // UPDATE DELIVERY QUANTITY IN SQL SERVER
        // =====================================================



        public static async Task EnsureAllDailyDeliveriesAsync()
        {
            await _deliveryGenerationLock.WaitAsync();

            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return;

                Conn_Helper connHelper = new Conn_Helper();

                DateTime startDate =
                    GetMinimumEditableDeliveryDate().Date;

                DateTime endDate =
                    startDate.AddDays(364);


                // =====================================================
                // STEP 1: LOAD ALL SUBSCRIPTIONS AND ACTIVE SCHEDULES
                // =====================================================

                string subscriptionSql = @"
            SELECT
                s.SubscriptionId,
                s.CredentialId,
                s.ProductId,
                p.ProductName,
                s.Quantity,
                ISNULL(s.SucceedingDayQuantity, 0)
                    AS SucceedingDayQuantity,
                s.StartDate,
                s.IsPaused,
                s.Status,
                sch.ScheduleType,
                sch.IntervalDays,
                sch.DayOfWeek
            FROM dbo.Subscriptions s
            INNER JOIN dbo.Products p
                ON p.ProductId = s.ProductId
            LEFT JOIN dbo.Subscription_Schedules sch
                ON sch.SubscriptionId = s.SubscriptionId
                AND sch.IsActive = 1
            WHERE s.CredentialId = @CredentialId
            ORDER BY s.SubscriptionId;
        ";

                List<DeliverySubscriptionRow> subscriptions =
                    (await connHelper.QueryAsync<DeliverySubscriptionRow>(
                        subscriptionSql,
                        new
                        {
                            CredentialId = credentialId
                        }))
                    .ToList();


                // =====================================================
                // STEP 2: LOAD DATE OVERRIDES
                // =====================================================

                string overrideSql = @"
            SELECT
                o.SubscriptionId,
                o.OverrideDate,
                o.OverrideQuantity
            FROM dbo.Subscription_Overrides o
            INNER JOIN dbo.Subscriptions s
                ON s.SubscriptionId = o.SubscriptionId
            WHERE s.CredentialId = @CredentialId
              AND o.OverrideDate >= @StartDate
              AND o.OverrideDate <= @EndDate;
        ";

                List<DeliveryOverrideRow> overrides =
                    (await connHelper.QueryAsync<DeliveryOverrideRow>(
                        overrideSql,
                        new
                        {
                            CredentialId = credentialId,
                            StartDate = startDate,
                            EndDate = endDate
                        }))
                    .ToList();


                // =====================================================
                // STEP 3: LOAD ADDITIONAL QUANTITIES
                // FROM Subscription_Additions TABLE
                // =====================================================

                // =====================================================
                // STEP 3: LOAD ALL ADDITIONAL QUANTITIES
                // SUBSCRIPTION + STANDALONE
                // =====================================================

                string additionSql = @"
    SELECT
        a.SubscriptionId,
        a.ProductId,
        a.DeliveryDate,
        SUM(a.AdditionalQuantity) AS AdditionalQuantity
    FROM dbo.Subscription_Additions a
    LEFT JOIN dbo.Subscriptions s
        ON s.SubscriptionId = a.SubscriptionId
    WHERE a.CredentialId = @CredentialId
      AND a.DeliveryDate >= @StartDate
      AND a.DeliveryDate <= @EndDate
      AND
      (
          a.SubscriptionId IS NULL
          OR
          (
              s.CredentialId = @CredentialId
              AND s.Status = 'Active'
          )
      )
    GROUP BY
        a.SubscriptionId,
        a.ProductId,
        a.DeliveryDate;
";

                List<DeliveryAdditionRow> additions =
                    (await connHelper.QueryAsync<DeliveryAdditionRow>(
                        additionSql,
                        new
                        {
                            CredentialId = credentialId,
                            StartDate = startDate,
                            EndDate = endDate
                        }))
                    .ToList();


                // =====================================================
                // STEP 4: LOAD ACTIVE PAUSE HISTORY
                // =====================================================

                string pauseSql = @"
            SELECT
                h.SubscriptionId,
                h.PauseType,
                h.PauseStartDate,
                h.PauseEndDate,
                h.IsActive
            FROM dbo.Subscription_Pause_History h
            INNER JOIN dbo.Subscriptions s
                ON s.SubscriptionId = h.SubscriptionId
            WHERE s.CredentialId = @CredentialId
              AND h.IsActive = 1
              AND h.PauseStartDate <= @EndDate
              AND
              (
                    h.PauseEndDate IS NULL
                    OR h.PauseEndDate >= @StartDate
              );
        ";

                List<DeliveryPauseRow> pauses =
                    (await connHelper.QueryAsync<DeliveryPauseRow>(
                        pauseSql,
                        new
                        {
                            CredentialId = credentialId,
                            StartDate = startDate,
                            EndDate = endDate
                        }))
                    .ToList();


                // =====================================================
                // STEP 5: RECONCILE EXISTING PENDING DELIVERIES
                // =====================================================

                string reconcileSql = @"
            UPDATE i
            SET
                i.Quantity = 0,
                i.DeliveryStatus = 'Skipped',
                i.ModifiedDate = SYSDATETIME()
            FROM dbo.Delivery_Order_Items i
            INNER JOIN dbo.Delivery_Orders o
                ON o.OrderId = i.OrderId
            INNER JOIN dbo.Subscriptions s
                ON s.SubscriptionId = i.SubscriptionId
            WHERE o.CredentialId = @CredentialId
              AND o.DeliveryDate >= @StartDate
              AND o.DeliveryDate <= @EndDate
              AND i.DeliveryStatus <> 'Delivered'
              AND
              (
                    ISNULL(s.Status, '') <> 'Active'
                    OR s.IsPaused = 1
                    OR EXISTS
                    (
                        SELECT 1
                        FROM dbo.Subscription_Pause_History h
                        WHERE h.SubscriptionId = s.SubscriptionId
                          AND h.IsActive = 1
                          AND o.DeliveryDate >= h.PauseStartDate
                          AND
                          (
                                h.PauseEndDate IS NULL
                                OR o.DeliveryDate <= h.PauseEndDate
                          )
                    )
              );
        ";

                await connHelper.ExecuteAsync(
                    reconcileSql,
                    new
                    {
                        CredentialId = credentialId,
                        StartDate = startDate,
                        EndDate = endDate
                    });


                // =====================================================
                // STEP 6: GROUP SCHEDULES BY SUBSCRIPTION
                // =====================================================

                var subscriptionGroups =
                    subscriptions.GroupBy(x => x.SubscriptionId);

                foreach (var subscriptionGroup in subscriptionGroups)
                {
                    DeliverySubscriptionRow subscription =
                        subscriptionGroup.First();

                    List<DeliverySubscriptionRow> scheduleRows =
                        subscriptionGroup
                            .Where(x =>
                                !string.IsNullOrWhiteSpace(x.ScheduleType))
                            .ToList();


                    // =================================================
                    // CANCELLED / INACTIVE SUBSCRIPTION
                    // =================================================

                    if (!string.Equals(
                        subscription.Status,
                        "Active",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }


                    // =================================================
                    // WHOLE SUBSCRIPTION PAUSED
                    // =================================================

                    if (subscription.IsPaused)
                        continue;


                    // =================================================
                    // GET SUBSCRIPTION OVERRIDES
                    // =================================================

                    List<DeliveryOverrideRow> productOverrides =
                        overrides
                            .Where(x =>
                                x.SubscriptionId == subscription.SubscriptionId)
                            .ToList();


                    // =================================================
                    // GET SUBSCRIPTION ADDITIONS
                    // =================================================

                    List<DeliveryAdditionRow> productAdditions =
                        additions
                            .Where(x =>
                                x.SubscriptionId == subscription.SubscriptionId)
                            .ToList();


                    // =================================================
                    // GET SUBSCRIPTION PAUSE HISTORY
                    // =================================================

                    List<DeliveryPauseRow> productPauses =
                        pauses
                            .Where(x =>
                                x.SubscriptionId == subscription.SubscriptionId)
                            .ToList();


                    // =================================================
                    // STEP 7: GENERATE EACH DELIVERY DATE
                    // =================================================

                    for (
                        DateTime deliveryDate = startDate;
                        deliveryDate <= endDate;
                        deliveryDate = deliveryDate.AddDays(1))
                    {
                        int daysFromStart =
                            (deliveryDate.Date -
                             subscription.StartDate.Date).Days;

                        if (daysFromStart < 0)
                            continue;


                        // =============================================
                        // CHECK DELIVERY SCHEDULE
                        // =============================================

                        bool scheduled = false;

                        bool isAlternateDays = false;

                        foreach (DeliverySubscriptionRow schedule in scheduleRows)
                        {
                            if (string.Equals(
                                schedule.ScheduleType,
                                "INTERVAL",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                int intervalDays =
                                    schedule.IntervalDays ?? 1;

                                if (intervalDays == 1)
                                {
                                    // DAILY
                                    scheduled = true;
                                    break;
                                }
                                else if (intervalDays == 2)
                                {
                                    // ALTERNATE DAYS FREQUENCY MODE
                                    // Delivery every day.
                                    // Quantity changes every day.

                                    scheduled = true;
                                    isAlternateDays = true;
                                    break;
                                }
                            }
                            else if (string.Equals(
                                schedule.ScheduleType,
                                "WEEKDAY",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                // C# Sunday = 0
                                // SQL Monday = 1 ... Sunday = 7

                                int sqlDayOfWeek =
                                    ((int)deliveryDate.DayOfWeek + 6) % 7 + 1;

                                if (schedule.DayOfWeek == sqlDayOfWeek)
                                {
                                    scheduled = true;
                                    break;
                                }
                            }
                        }


                        // =============================================
                        // CHECK DATE OVERRIDE
                        // =============================================

                        DeliveryOverrideRow? dateOverride =
                            productOverrides.FirstOrDefault(x =>
                                x.OverrideDate.Date == deliveryDate.Date);


                        // =============================================
                        // FREQUENCY CHANGE RECONCILIATION
                        // =============================================

                        if (!scheduled && dateOverride == null)
                        {
                            string skipOldDeliverySql = @"
                        UPDATE i
                        SET
                            i.Quantity = 0,
                            i.DeliveryStatus = 'Skipped',
                            i.ModifiedDate = SYSDATETIME()
                        FROM dbo.Delivery_Order_Items i
                        INNER JOIN dbo.Delivery_Orders o
                            ON o.OrderId = i.OrderId
                        WHERE o.CredentialId = @CredentialId
                          AND o.DeliveryDate = @DeliveryDate
                          AND i.SubscriptionId = @SubscriptionId
                          AND i.DeliveryStatus = 'Pending';
                    ";

                            await connHelper.ExecuteAsync(
                                skipOldDeliverySql,
                                new
                                {
                                    CredentialId = credentialId,
                                    DeliveryDate = deliveryDate.Date,
                                    SubscriptionId = subscription.SubscriptionId
                                });

                            continue;
                        }


                        // =============================================
                        // DETERMINE NORMAL DELIVERY QUANTITY
                        // =============================================

                        int quantity = 0;

                        if (scheduled)
                        {
                            if (isAlternateDays)
                            {
                                // START DATE = Quantity
                                // SUCCEEDING DATE = SucceedingDayQuantity

                                if (daysFromStart % 2 == 0)
                                {
                                    quantity = subscription.Quantity;
                                }
                                else
                                {
                                    quantity =
                                        subscription.SucceedingDayQuantity;
                                }
                            }
                            else
                            {
                                // DAILY / CUSTOM DAYS

                                quantity = subscription.Quantity;
                            }
                        }


                        // =============================================
                        // APPLY DATE OVERRIDE
                        // =============================================

                        if (dateOverride != null)
                        {
                            quantity = dateOverride.OverrideQuantity;
                        }


                        // =============================================
                        // APPLY ADDITIONAL QUANTITY
                        // FROM Subscription_Additions
                        // =============================================

                        int additionalQuantity =
                            productAdditions
                                .Where(x =>
                                    x.DeliveryDate.Date == deliveryDate.Date)
                                .Sum(x => x.AdditionalQuantity);

                        quantity += Math.Max(0, additionalQuantity);


                        // =============================================
                        // CHECK ACTIVE PAUSE HISTORY
                        // PAUSE TAKES PRIORITY OVER ADDITIONS
                        // =============================================

                        bool isPausedForDate =
                            productPauses.Any(x =>
                                x.IsActive &&
                                deliveryDate.Date >= x.PauseStartDate.Date &&
                                (
                                    x.PauseEndDate == null ||
                                    deliveryDate.Date <= x.PauseEndDate.Value.Date
                                ));

                        if (isPausedForDate)
                        {
                            quantity = 0;
                        }


                        // =============================================
                        // FINAL QUANTITY AND STATUS
                        // =============================================

                        quantity = Math.Max(0, quantity);

                        string deliveryStatus =
                            quantity > 0 ? "Pending" : "Skipped";


                        // =============================================
                        // SAVE DELIVERY TO SQL
                        // =============================================

                        await SaveDeliveryToSqlAsync(
                            connHelper,
                            subscription,
                            deliveryDate,
                            quantity,
                            deliveryStatus);
                    }
                }

                // =====================================================
                // STEP 8: GENERATE STANDALONE ADD DELIVERIES
                // SubscriptionId = NULL
                // =====================================================

                List<DeliveryAdditionRow> standaloneAdditions =
                    additions
                        .Where(x => x.SubscriptionId == null)
                        .ToList();

                foreach (DeliveryAdditionRow addition in standaloneAdditions)
                {
                    // -------------------------------------------------
                    // CHECK DATA PAUSE
                    // DATA PAUSE APPLIES TO ALL CUSTOMER DELIVERIES
                    // -------------------------------------------------

                    bool isPausedForDate =
                        pauses.Any(x =>
                            string.Equals(
                                x.PauseType,
                                "Data",
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.IsActive
                            &&
                            addition.DeliveryDate.Date >= x.PauseStartDate.Date
                            &&
                            (
                                x.PauseEndDate == null
                                ||
                                addition.DeliveryDate.Date <=
                                x.PauseEndDate.Value.Date
                            ));

                    // -------------------------------------------------
                    // DETERMINE FINAL QUANTITY
                    // -------------------------------------------------

                    int quantity = isPausedForDate
                        ? 0
                        : Math.Max(0, addition.AdditionalQuantity);

                    string deliveryStatus =
                        quantity > 0 ? "Pending" : "Skipped";

                    // -------------------------------------------------
                    // SAVE STANDALONE DELIVERY
                    // -------------------------------------------------

                    await SaveStandaloneAdditionToSqlAsync(
                        connHelper,
                        credentialId,
                        addition.ProductId,
                        addition.DeliveryDate,
                        quantity,
                        deliveryStatus);
                }


                System.Diagnostics.Debug.WriteLine(
                    "SQL delivery generation completed successfully.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"EnsureAllDailyDeliveriesAsync Error: {ex}");
            }
            finally
            {
                _deliveryGenerationLock.Release();
            }
        }


        private static async Task SaveDeliveryToSqlAsync(
   Conn_Helper connHelper,
   DeliverySubscriptionRow subscription,
   DateTime deliveryDate,
   int quantity,
   string status)
        {
            string sql = @"
        SET NOCOUNT ON;
        SET XACT_ABORT ON;

        BEGIN TRY

            BEGIN TRANSACTION;

            DECLARE @OrderId UNIQUEIDENTIFIER;

            -- =============================================
            -- STEP 1: FIND THE CUSTOMER'S ORDER FOR THE DATE
            --
            -- UPDLOCK + HOLDLOCK prevents concurrent
            -- generation from creating duplicate orders.
            -- =============================================

            SELECT
                @OrderId = OrderId
            FROM dbo.Delivery_Orders WITH
            (
                UPDLOCK,
                HOLDLOCK,
                INDEX(UQ_Delivery_Orders_Customer_Date)
            )
            WHERE CredentialId = @CredentialId
              AND DeliveryDate = @DeliveryDate;


            -- =============================================
            -- STEP 2: CREATE ORDER IF IT DOES NOT EXIST
            --
            -- OrderId and I_Id are generated by SQL Server.
            -- =============================================

            IF @OrderId IS NULL
            BEGIN
                DECLARE @NewOrder TABLE
                (
                    OrderId UNIQUEIDENTIFIER
                );

                INSERT INTO dbo.Delivery_Orders
                (
                    CredentialId,
                    DeliveryDate
                )
                OUTPUT INSERTED.OrderId
                    INTO @NewOrder
                VALUES
                (
                    @CredentialId,
                    @DeliveryDate
                );

                SELECT
                    @OrderId = OrderId
                FROM @NewOrder;
            END;


            -- =============================================
            -- STEP 3: CHECK WHETHER ITEM ALREADY EXISTS
            --
            -- One item per OrderId + SubscriptionId.
            -- =============================================

            IF EXISTS
            (
                SELECT 1
                FROM dbo.Delivery_Order_Items WITH
                (
                    UPDLOCK,
                    HOLDLOCK
                   
                )
                WHERE OrderId = @OrderId
                  AND SubscriptionId = @SubscriptionId
            )
            BEGIN

                -- =========================================
                -- UPDATE EXISTING ITEM
                --
                -- NEVER UPDATE DELIVERED ITEMS.
                -- =========================================

                UPDATE dbo.Delivery_Order_Items
                SET
                    Quantity = @Quantity,
                    DeliveryStatus = @Status,
                    ModifiedDate = SYSDATETIME()
                WHERE OrderId = @OrderId
                  AND SubscriptionId = @SubscriptionId
                  AND DeliveryStatus <> 'Delivered';

            END
            ELSE
            BEGIN

                -- =========================================
                -- INSERT NEW DELIVERY ITEM
                --
                -- DeliveryId and I_Id are generated
                -- automatically by SQL Server.
                -- =========================================

                INSERT INTO dbo.Delivery_Order_Items
                (
                    OrderId,
                    SubscriptionId,
                    ProductId,
                    Quantity,
                    DeliveryStatus
                )
                VALUES
                (
                    @OrderId,
                    @SubscriptionId,
                    @ProductId,
                    @Quantity,
                    @Status
                );

            END;


            COMMIT TRANSACTION;

        END TRY
        BEGIN CATCH

            IF @@TRANCOUNT > 0
                ROLLBACK TRANSACTION;

            THROW;

        END CATCH;
    ";

            await connHelper.ExecuteAsync(
                sql,
                new
                {
                    CredentialId = subscription.CredentialId,
                    DeliveryDate = deliveryDate.Date,
                    SubscriptionId = subscription.SubscriptionId,
                    ProductId = subscription.ProductId,
                    Quantity = Math.Max(0, quantity),
                    Status = status
                });
        }


        // =====================================================
        // SAVE STANDALONE ADD DELIVERY TO SQL SERVER
        // SubscriptionId = NULL
        // =====================================================


        private static async Task SaveStandaloneAdditionToSqlAsync(
            Conn_Helper connHelper,
            string credentialId,
            string productId,
            DateTime deliveryDate,
            int quantity,
            string status)
        {
            string sql = @"
        SET NOCOUNT ON;
        SET XACT_ABORT ON;

        BEGIN TRY
            BEGIN TRANSACTION;

            DECLARE @OrderId UNIQUEIDENTIFIER;

            -- Find existing customer order
            SELECT
                @OrderId = OrderId
            FROM dbo.Delivery_Orders WITH
            (
                UPDLOCK,
                HOLDLOCK,
                INDEX(UQ_Delivery_Orders_Customer_Date)
            )
            WHERE CredentialId = @CredentialId
              AND DeliveryDate = @DeliveryDate;

            -- If quantity is zero, remove the pending standalone item
            IF @Quantity <= 0
            BEGIN
                IF @OrderId IS NOT NULL
                BEGIN
                    DELETE FROM dbo.Delivery_Order_Items
                    WHERE OrderId = @OrderId
                      AND ProductId = @ProductId
                      AND SubscriptionId IS NULL
                      AND DeliveryStatus <> 'Delivered';
                END;

                COMMIT TRANSACTION;
                RETURN;
            END;

            -- Create customer order if it does not exist
            IF @OrderId IS NULL
            BEGIN
                DECLARE @NewOrder TABLE
                (
                    OrderId UNIQUEIDENTIFIER
                );

                INSERT INTO dbo.Delivery_Orders
                (
                    CredentialId,
                    DeliveryDate
                )
                OUTPUT INSERTED.OrderId INTO @NewOrder
                VALUES
                (
                    @CredentialId,
                    @DeliveryDate
                );

                SELECT @OrderId = OrderId
                FROM @NewOrder;
            END;

            -- Update an existing standalone item
            IF EXISTS
            (
                SELECT 1
                FROM dbo.Delivery_Order_Items WITH
                (
                    UPDLOCK,
                    HOLDLOCK
                )
                WHERE OrderId = @OrderId
                  AND ProductId = @ProductId
                  AND SubscriptionId IS NULL
            )
            BEGIN
                UPDATE dbo.Delivery_Order_Items
                SET
                    Quantity = @Quantity,
                    DeliveryStatus = @Status,
                    ModifiedDate = SYSDATETIME()
                WHERE OrderId = @OrderId
                  AND ProductId = @ProductId
                  AND SubscriptionId IS NULL
                  AND DeliveryStatus <> 'Delivered';
            END
            ELSE
            BEGIN
                -- Insert a new standalone item
                INSERT INTO dbo.Delivery_Order_Items
                (
                    OrderId,
                    SubscriptionId,
                    ProductId,
                    Quantity,
                    DeliveryStatus1525
                )
                VALUES
                (
                    @OrderId,
                    NULL,
                    @ProductId,
                    @Quantity,
                    @Status
                );
            END;

            COMMIT TRANSACTION;
        END TRY
        BEGIN CATCH
            IF @@TRANCOUNT > 0
                ROLLBACK TRANSACTION;

            THROW;
        END CATCH;
    ";

            await connHelper.ExecuteAsync(
                sql,
                new
                {
                    CredentialId = credentialId,
                    DeliveryDate = deliveryDate.Date,
                    ProductId = productId,
                    Quantity = Math.Max(0, quantity),
                    Status = status
                });
        }



        public static async Task<bool> UpdateDeliveryQuantityAsync(
            string productName,
            DateTime deliveryDate,
            int quantity)
        {
            try
            {
                string credentialId =
                    Preferences.Get("CredentialId", string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(credentialId))
                    return false;

                // Never modify a completed delivery.
                if (IsDeliveryCompleted(deliveryDate))
                    return false;

                Conn_Helper connHelper = new Conn_Helper();

                // Check whether this delivery is already Delivered.
                string deliveredSql = @"
            SELECT COUNT(1)
            FROM dbo.Delivery_Order_Items i
            INNER JOIN dbo.Delivery_Orders o
                ON o.OrderId = i.OrderId
            INNER JOIN dbo.Products p
                ON p.ProductId = i.ProductId
            WHERE o.CredentialId = @CredentialId
              AND o.DeliveryDate = @DeliveryDate
              AND p.ProductName = @ProductName
              AND i.DeliveryStatus = 'Delivered';
        ";

                int deliveredCount =
                    await connHelper.QuerySingleOrDefaultAsync<int>(
                        deliveredSql,
                        new
                        {
                            CredentialId = credentialId,
                            DeliveryDate = deliveryDate.Date,
                            ProductName = productName
                        });

                if (deliveredCount > 0)
                    return false;

                // Recalculate delivery quantities using SQL source tables:
                // Subscriptions + Overrides + Subscription_Additions + Pauses.
                await EnsureAllDailyDeliveriesAsync();

                // Confirm that a delivery record exists after regeneration.
                string checkSql = @"
            SELECT COUNT(1)
            FROM dbo.Delivery_Order_Items i
            INNER JOIN dbo.Delivery_Orders o
                ON o.OrderId = i.OrderId
            INNER JOIN dbo.Products p
                ON p.ProductId = i.ProductId
            WHERE o.CredentialId = @CredentialId
              AND o.DeliveryDate = @DeliveryDate
              AND p.ProductName = @ProductName;
        ";

                int recordCount =
                    await connHelper.QuerySingleOrDefaultAsync<int>(
                        checkSql,
                        new
                        {
                            CredentialId = credentialId,
                            DeliveryDate = deliveryDate.Date,
                            ProductName = productName
                        });

                return recordCount > 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"UpdateDeliveryQuantityAsync Error: {ex}");

                return false;
            }
        }


        // =====================================================
        // RESUME ENTIRE ACCOUNT DELIVERY SERVICE
        // =====================================================


        public static async Task ResumeAllDeliveriesAsync()
        {
            try
            {
                // =====================================================
                // STEP 1:
                // GET PAUSED DATES BEFORE CLEARING PAUSE STATE
                // =====================================================

                List<DateTime> pausedDates =
                    PauseHelper
                        .GetAllPausedDates()
                        .Select(x => x.Date)
                        .OrderBy(x => x)
                        .ToList();


                // =====================================================
                // STEP 2:
                // GET NEXT VALID DATE AFTER RESUME
                // =====================================================

                DateTime minimumResumeDate =
                    GetMinimumEditableDeliveryDate().Date;


                // =====================================================
                // STEP 3:
                // GET CURRENT DELIVERY JSON
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // STEP 4:
                // REMOVE PAUSE-GENERATED SKIPPED RECORDS
                //
                // Delivered records are NEVER touched.
                // =====================================================

                deliveries.RemoveAll(
                    delivery =>
                    {
                        if (string.Equals(
                            delivery.Status,
                            "Delivered",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }

                        if (!DateTime.TryParse(
                            delivery.DeliveryDate,
                            out DateTime deliveryDate))
                        {
                            return false;
                        }

                        if (!pausedDates.Contains(
                            deliveryDate.Date))
                        {
                            return false;
                        }

                        return delivery.Quantity <= 0 ||
                               string.Equals(
                                   delivery.Status,
                                   "Skipped",
                                   StringComparison.OrdinalIgnoreCase);
                    });


                // =====================================================
                // STEP 5:
                // SAVE CLEAN DELIVERY JSON
                // =====================================================

                SaveDeliveries(deliveries);


                // =====================================================
                // STEP 6:
                // REMOVE ACCOUNT-LEVEL PAUSE FROM SQL
                // =====================================================

                await PauseHelper.ResumeDeliveriesAsync();


                // =====================================================
                // STEP 7:
                // READ ALL ACTIVE SUBSCRIPTIONS
                // =====================================================

                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    EnsureDeliveriesAfterResume();
                    return;
                }


                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<List<SubscriptionData>>(
                        App_Dummy_Prop.subscribe_json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });


                if (subscriptions == null)
                {
                    EnsureDeliveriesAfterResume();
                    return;
                }


                // =====================================================
                // STEP 8:
                // RESTORE REMAINING FUTURE PAUSED DATES
                //
                // Past / locked dates remain skipped.
                // Individual product pauses remain respected.
                // =====================================================

                foreach (SubscriptionData subscription in subscriptions)
                {
                    if (subscription.IsPaused)
                    {
                        continue;
                    }

                    foreach (DateTime pausedDate in pausedDates)
                    {
                        if (pausedDate.Date < minimumResumeDate.Date)
                        {
                            continue;
                        }

                        CreateDelivery(
                            subscription.ProductName,
                            pausedDate);
                    }
                }


                // =====================================================
                // STEP 9:
                // MAKE SURE THE NEXT DELIVERY EXISTS
                // =====================================================

                EnsureDeliveriesAfterResume();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"ResumeAllDeliveriesAsync Error: {ex}");

                throw;
            }
        }

        // =====================================================
        // MOVE COMPLETED DELIVERIES TO DELIVERED STATUS IN SQL
        // =====================================================

        public static async Task MoveCompletedDeliveriesToDeliveredJson()
        {
            try
            {
                // =====================================================
                // STEP 1: GET INDIA CURRENT DATE + TIME
                // =====================================================

                DateTime indiaNow = GetIndiaNow();

                DateTime today = indiaNow.Date;

                TimeSpan currentTime = indiaNow.TimeOfDay;


                // =====================================================
                // STEP 2: DELIVERY COMPLETION TIME = 7:00 AM
                // =====================================================

                TimeSpan deliveryCutOff =
                    new TimeSpan(7, 0, 0);


                // =====================================================
                // STEP 3: BEFORE 7 AM, DO NOT UPDATE
                // =====================================================

                if (currentTime < deliveryCutOff)
                {
                    return;
                }


                // =====================================================
                // STEP 4: UPDATE PENDING DELIVERIES IN SQL
                // =====================================================

                await DeliveredHelper.MoveCompletedDeliveriesAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"MoveCompletedDeliveriesToDeliveredJson Error: {ex}");
            }
        }


        // =====================================================
        // CHECK IF DELIVERY DATE HAS ALREADY COMPLETED
        // =====================================================

        public static bool IsDeliveryCompleted(
            DateTime deliveryDate)
        {
            try
            {
                DateTime indiaNow =
                    GetIndiaNow();

                DateTime today =
                    indiaNow.Date;

                TimeSpan currentTime =
                    indiaNow.TimeOfDay;

                deliveryDate =
                    deliveryDate.Date;


                // =====================================================
                // PAST DATE
                // =====================================================

                if (deliveryDate < today)
                {
                    return true;
                }


                // =====================================================
                // TODAY AFTER 7 AM
                // =====================================================

                if (deliveryDate == today &&
                    currentTime >= DeliveryCompletionTime)
                {
                    return true;
                }


                return false;
            }
            catch
            {
                return false;
            }
        }
        public static bool IsDeliveryDateEditable(
    DateTime deliveryDate)
        {
            DateTime minimumDate =
                GetMinimumEditableDeliveryDate();

            return deliveryDate.Date >=
                   minimumDate.Date;
        }



        // =====================================================
        // CREATE TOMORROW DELIVERY
        // =====================================================

        public static void CreateTomorrowDelivery(
    string productName)
        {
            try
            {
                // =====================================================
                // DETERMINE NEXT EDITABLE DELIVERY DATE
                // =====================================================

                DateTime deliveryDate =
                    GetMinimumEditableDeliveryDate();

                // =====================================================
                // GET EFFECTIVE QUANTITY
                // =====================================================

                if (PauseHelper.IsDatePaused(deliveryDate))
                {
                    return;
                }


                int quantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);


                
                // =====================================================
                // READ EXISTING DELIVERIES
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");

                // =====================================================
                // CHECK WHETHER DELIVERY ALREADY EXISTS
                // =====================================================

                DeliveryData? existing =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);

                // =====================================================
                // DELIVERY ALREADY EXISTS
                // =====================================================

                if (existing != null)
                {
                    return;
                }

                // =====================================================
                // CREATE NEW DELIVERY
                // =====================================================

                deliveries.Add(
                    new DeliveryData
                    {
                        ProductName = productName,

                        DeliveryDate = date,

                        Quantity = quantity,

                        Status =
                            quantity == 0
                                ? "Skipped"
                                : "Pending"
                    });

                // =====================================================
                // SAVE DELIVERY JSON
                // =====================================================

                SaveDeliveries(deliveries);
            }
            catch
            {
                // Do not break existing app functionality
            }
        }

        public static void CreateDelivery(
    string productName,
    DateTime deliveryDate)
        {
            try
            {
                deliveryDate =
            deliveryDate.Date;

                if (PauseHelper.IsDatePaused(deliveryDate))
                {
                    return;
                }

                int quantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);

                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");

                DeliveryData? existing =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);

                // Delivery already exists
                if (existing != null)
                {
                    return;
                }

                deliveries.Add(
                    new DeliveryData
                    {
                        ProductName = productName,

                        DeliveryDate = date,

                        Quantity = quantity,

                        Status = quantity == 0
                            ? "Skipped"
                            : "Pending"
                    });

                SaveDeliveries(deliveries);
            }
            catch(Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
            $"CreateDelivery Error: {ex}");
            }
        }






       


        // =====================================================
        // GET DELIVERY QUANTITY
        // =====================================================


        public static void RemovePendingDeliveries(
    string productName)
        {
            try
            {
                // =====================================================
                // READ EXISTING DELIVERIES
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // REMOVE ONLY NON-DELIVERED DELIVERIES
                // =====================================================

                deliveries.RemoveAll(
                    x =>
                        string.Equals(
                            x.ProductName,
                            productName,
                            StringComparison.OrdinalIgnoreCase)
                        &&
                        !string.Equals(
                            x.Status,
                            "Delivered",
                            StringComparison.OrdinalIgnoreCase));


                // =====================================================
                // SAVE UPDATED DELIVERY JSON
                // =====================================================

                SaveDeliveries(
                    deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }

        // =====================================================
        // GET DELIVERY QUANTITY
        // =====================================================
        
public static int GetDeliveryQuantity(
    string productName,
    DateTime deliveryDate)
        {
            try
            {
                // =====================================================
                // STEP 1: GET SUBSCRIPTION
                // =====================================================

                SubscriptionData? subscription =
                    GetSubscription(productName);


                // -----------------------------------------------------
                // No subscription found
                // -----------------------------------------------------

                if (subscription == null)
                {
                    return 0;
                }


                // =====================================================
                // STEP 2: CHECK PAUSED
                // =====================================================

                if (subscription.IsPaused)
                {
                    return 0;
                }


                // =====================================================
                // STEP 3: GET START DATE
                // =====================================================

                if (!DateTime.TryParse(
                        subscription.StartDate,
                        out DateTime startDate))
                {
                    return 0;
                }


                // =====================================================
                // STEP 4: PREVENT DELIVERY BEFORE START DATE
                // =====================================================

                if (deliveryDate.Date < startDate.Date)
                {
                    return 0;
                }

                if (PauseHelper.IsDatePaused(
       
       deliveryDate))
                {
                    return 0;
                }


                // =====================================================
                // STEP 5: CHECK DATE-SPECIFIC OVERRIDE
                // =====================================================



                int? overrideQuantity =
                    GetOverrideQuantity(
                        productName,
                        deliveryDate);



                // -----------------------------------------------------
                // Override exists for this exact date
                // -----------------------------------------------------

                if (overrideQuantity.HasValue)
                {
                    return Math.Max(
                        0,
                        overrideQuantity.Value);
                }


                // =====================================================
                // STEP 6: DAILY SUBSCRIPTION
                // =====================================================

                if (string.Equals(
                        subscription.Frequency,
                        "Daily",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return Math.Max(
                        0,
                        subscription.subscribe);
                }


                // =====================================================
                // STEP 7: ALTERNATE SUBSCRIPTION
                // =====================================================

                if (string.Equals(
                        subscription.Frequency,
                        "Alternate",
                        StringComparison.OrdinalIgnoreCase))
                {
                    // -------------------------------------------------
                    // Calculate number of days from StartDate
                    // -------------------------------------------------

                    int dayDifference =
                        (deliveryDate.Date -
                         startDate.Date).Days;


                    // -------------------------------------------------
                    // EVEN DAY
                    // StartDate quantity
                    // -------------------------------------------------

                    if (dayDifference % 2 == 0)
                    {
                        return Math.Max(
                            0,
                            subscription.StartDateQuantity);
                    }


                    // -------------------------------------------------
                    // ODD DAY
                    // Succeeding day quantity
                    // -------------------------------------------------

                    return Math.Max(
                        0,
                        subscription.SucceedingDayQuantity);
                }


                // =====================================================
                // STEP 8: CUSTOM SUBSCRIPTION
                // =====================================================

                if (string.Equals(
                        subscription.Frequency,
                        "Custom",
                        StringComparison.OrdinalIgnoreCase))
                {
                    // -------------------------------------------------
                    // Check whether CustomDays exists
                    // -------------------------------------------------

                    if (subscription.CustomDays == null ||
                        subscription.CustomDays.Count == 0)
                    {
                        return 0;
                    }


                    // -------------------------------------------------
                    // Get the ACTUAL weekday of this delivery date
                    //
                    // Example:
                    //
                    // 30 Aug 2026 = Sunday
                    // 31 Aug 2026 = Monday
                    // 01 Sep 2026 = Tuesday
                    // 02 Sep 2026 = Wednesday
                    //
                    // Therefore Custom uses the real date.
                    // -------------------------------------------------

                    DayOfWeek deliveryDay =
                        deliveryDate.DayOfWeek;


                    // -------------------------------------------------
                    // Check whether this weekday was selected
                    // -------------------------------------------------

                    if (!subscription.CustomDays.Contains(
                            deliveryDay))
                    {
                        return 0;
                    }


                    // -------------------------------------------------
                    // Get Custom quantity
                    //
                    // If CustomDayQuantity is available,
                    // use it.
                    //
                    // Otherwise use normal subscribe quantity.
                    // -------------------------------------------------

                    int quantity =
                        subscription.CustomDayQuantity > 0
                            ? subscription.CustomDayQuantity
                            : subscription.subscribe;


                    // -------------------------------------------------
                    // Return Custom quantity
                    // -------------------------------------------------

                    return Math.Max(
                        0,
                        quantity);
                }


                // =====================================================
                // STEP 9: UNKNOWN FREQUENCY
                // =====================================================

                return Math.Max(
                    0,
                    subscription.subscribe);
            }
            catch
            {
                // =====================================================
                // SAFETY
                // =====================================================

                return 0;
            }
        }


        // =====================================================
        // REMOVE / SKIP ALL PENDING DELIVERIES FOR PAUSED DATES
        // =====================================================

        public static void ApplyGlobalPauseToDeliveries()
        {
            try
            {
                List<DeliveryData> deliveries =
                    GetDeliveries();

                bool changed = false;

                foreach (DeliveryData delivery in deliveries)
                {
                    if (string.Equals(
                        delivery.Status,
                        "Delivered",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!DateTime.TryParse(
                        delivery.DeliveryDate,
                        out DateTime deliveryDate))
                    {
                        continue;
                    }

                    if (PauseHelper.IsDatePaused(
                        deliveryDate))
                    {
                        delivery.Quantity = 0;
                        delivery.Status = "Skipped";

                        changed = true;
                    }
                }

                if (changed)
                {
                    SaveDeliveries(deliveries);
                }
            }
            catch
            {
                // Keep application safe
            }
        }



        // =====================================================
        // SYNCHRONIZE DELIVERY JSON WITH CURRENT PAUSE STATE
        //
        // Called whenever PauseHelper changes the paused dates.
        //
        // IMPORTANT:
        // - Current pause dates  -> Skipped
        // - Dates removed from pause -> restored
        // - Delivered records -> NEVER modified
        // - Uses GetDeliveryQuantity() so Daily / Alternate /
        //   Custom / Override logic remains intact.
        // =====================================================


        public static void SynchronizePauseChanges()
        {
            try
            {
                // =====================================================
                // STEP 1:
                // GET CURRENT DELIVERY JSON
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();

                // =====================================================
                // STEP 2:
                // GET CURRENT PAUSED DATES
                // =====================================================

                HashSet<DateTime> pausedDates =
                    PauseHelper
                        .GetAllPausedDates()
                        .Select(x => x.Date)
                        .ToHashSet();

                // =====================================================
                // STEP 3:
                // GET MINIMUM EDITABLE DATE
                // =====================================================

                DateTime minimumDate =
                    GetMinimumEditableDeliveryDate().Date;

                // =====================================================
                // STEP 4:
                // UPDATE EXISTING DELIVERY RECORDS
                // =====================================================

                foreach (DeliveryData delivery
                         in deliveries)
                {
                    // -------------------------------------------------
                    // NEVER MODIFY DELIVERED
                    // -------------------------------------------------

                    if (string.Equals(
                            delivery.Status,
                            "Delivered",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // -------------------------------------------------
                    // INVALID DATE
                    // -------------------------------------------------

                    if (!DateTime.TryParse(
                            delivery.DeliveryDate,
                            out DateTime deliveryDate))
                    {
                        continue;
                    }

                    deliveryDate =
                        deliveryDate.Date;

                    // -------------------------------------------------
                    // NEVER MODIFY LOCKED DATES
                    // -------------------------------------------------

                    if (deliveryDate < minimumDate)
                    {
                        continue;
                    }

                    // =================================================
                    // DATE IS PAUSED
                    // =================================================

                    if (pausedDates.Contains(
                            deliveryDate))
                    {
                        delivery.Quantity = 0;

                        delivery.Status = "Skipped";

                        continue;
                    }

                    // =================================================
                    // DATE IS NOT PAUSED
                    //
                    // RECALCULATE REAL QUANTITY
                    // =================================================

                    int quantity =
                        GetDeliveryQuantity(
                            delivery.ProductName,
                            deliveryDate);

                    delivery.Quantity =
                        quantity;

                    delivery.Status =
                        quantity > 0
                            ? "Pending"
                            : "Skipped";
                }

                // =====================================================
                // STEP 5:
                // SAVE DELIVERY JSON
                // =====================================================

                SaveDeliveries(
                    deliveries);

                // =====================================================
                // STEP 6:
                // RECREATE MISSING FUTURE DELIVERIES
                //
                // Important for:
                //
                // Clear All
                // Remove Date
                // Resume
                // =====================================================

                EnsureDeliveriesAfterResume();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SynchronizePauseChanges Error: {ex}");
            }
        }




        // =====================================================
        // ADD ONE PAUSE DATE
        // =====================================================

        // =====================================================
        // ADD ONE PAUSE DATE
        // =====================================================

        public static void AddPauseDate(
            string productName,
            DateTime date)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return;
                }

                List<PauseData> pauseList =
                    GetPauseList();

                string selectedDate =
                    date.Date.ToString("yyyy-MM-dd");

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                // -------------------------------------------------
                // CREATE PRODUCT PAUSE RECORD
                // -------------------------------------------------

                if (productPause == null)
                {
                    productPause =
                        new PauseData
                        {
                            ProductName = productName
                        };

                    pauseList.Add(productPause);
                }

                // -------------------------------------------------
                // DON'T ADD DUPLICATE
                // -------------------------------------------------

                if (!productPause.PauseDates.Contains(
                        selectedDate))
                {
                    productPause.PauseDates.Add(
                        selectedDate);
                }

                // -------------------------------------------------
                // SAVE
                // -------------------------------------------------

                SavePauseList(
                    pauseList);

                // -------------------------------------------------
                // UPDATE DELIVERY JSON
                // -------------------------------------------------

                SynchronizePauseChanges();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"AddPauseDate Error: {ex}");
            }
        }


        // =====================================================
        // ADD PAUSE DATE RANGE
        //
        // Example:
        //
        // Start = 18
        // End   = 25
        //
        // Result:
        //
        // 18
        // 19
        // 20
        // 21
        // 22
        // 23
        // 24
        // 25
        // =====================================================

        public static void AddPauseDateRange(
            string productName,
            DateTime startDate,
            DateTime endDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return;
                }

                startDate = startDate.Date;
                endDate = endDate.Date;

                // -------------------------------------------------
                // HANDLE BACKWARD SELECTION
                //
                // Example:
                // 25 -> 18
                //
                // Becomes:
                // 18 -> 25
                // -------------------------------------------------

                if (startDate > endDate)
                {
                    DateTime temp = startDate;

                    startDate = endDate;
                    endDate = temp;
                }

                List<PauseData> pauseList =
                    GetPauseList();

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                // -------------------------------------------------
                // CREATE PRODUCT ENTRY
                // -------------------------------------------------

                if (productPause == null)
                {
                    productPause =
                        new PauseData
                        {
                            ProductName = productName
                        };

                    pauseList.Add(productPause);
                }

                // -------------------------------------------------
                // ADD EVERY DATE
                // -------------------------------------------------

                for (
                    DateTime date = startDate;
                    date <= endDate;
                    date = date.AddDays(1))
                {
                    string selectedDate =
                        date.ToString("yyyy-MM-dd");

                    if (!productPause.PauseDates.Contains(
                            selectedDate))
                    {
                        productPause.PauseDates.Add(
                            selectedDate);
                    }
                }

                // -------------------------------------------------
                // SAVE PAUSE JSON
                // -------------------------------------------------

                SavePauseList(
                    pauseList);

                // -------------------------------------------------
                // APPLY PAUSE TO DELIVERY JSON
                // -------------------------------------------------

                SynchronizePauseChanges();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"AddPauseDateRange Error: {ex}");
            }
        }



        // =====================================================
        // REMOVE ONE PAUSE DATE
        // =====================================================

        public static void RemovePauseDate(
       string productName,
       DateTime date)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return;
                }

                List<PauseData> pauseList =
                    GetPauseList();

                string selectedDate =
                    date.Date.ToString("yyyy-MM-dd");

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                if (productPause == null)
                {
                    return;
                }

                // -------------------------------------------------
                // REMOVE DATE
                // -------------------------------------------------

                productPause.PauseDates.Remove(
                    selectedDate);

                // -------------------------------------------------
                // REMOVE EMPTY PRODUCT ENTRY
                // -------------------------------------------------

                if (productPause.PauseDates.Count == 0)
                {
                    pauseList.Remove(
                        productPause);
                }

                // -------------------------------------------------
                // SAVE
                // -------------------------------------------------

                SavePauseList(
                    pauseList);

                // -------------------------------------------------
                // RESTORE DELIVERY
                // -------------------------------------------------

                SynchronizePauseChanges();

                EnsureDeliveriesAfterResume();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"RemovePauseDate Error: {ex}");
            }
        }


        // =====================================================
        // REMOVE PAUSE DATE RANGE
        // =====================================================

        public static void RemovePauseDateRange(
            string productName,
            DateTime startDate,
            DateTime endDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return;
                }

                startDate = startDate.Date;
                endDate = endDate.Date;

                if (startDate > endDate)
                {
                    DateTime temp = startDate;

                    startDate = endDate;
                    endDate = temp;
                }

                List<PauseData> pauseList =
                    GetPauseList();

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                if (productPause == null)
                {
                    return;
                }

                // -------------------------------------------------
                // REMOVE EVERY DATE IN RANGE
                // -------------------------------------------------

                for (
                    DateTime date = startDate;
                    date <= endDate;
                    date = date.AddDays(1))
                {
                    productPause.PauseDates.Remove(
                        date.ToString("yyyy-MM-dd"));
                }

                // -------------------------------------------------
                // REMOVE EMPTY PRODUCT
                // -------------------------------------------------

                if (productPause.PauseDates.Count == 0)
                {
                    pauseList.Remove(
                        productPause);
                }

                // -------------------------------------------------
                // SAVE
                // -------------------------------------------------

                SavePauseList(
                    pauseList);

                // -------------------------------------------------
                // RESTORE DELIVERY JSON
                // -------------------------------------------------

                SynchronizePauseChanges();

                EnsureDeliveriesAfterResume();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"RemovePauseDateRange Error: {ex}");
            }
        }


        public static void ClearAllPauseDates(
    string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return;
                }

                List<PauseData> pauseList =
                    GetPauseList();

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                if (productPause == null)
                {
                    // Still synchronize in case delivery state
                    // needs refreshing.
                    SynchronizePauseChanges();

                    return;
                }

                // -------------------------------------------------
                // CLEAR ALL DATES
                // -------------------------------------------------

                productPause.PauseDates.Clear();

                // -------------------------------------------------
                // REMOVE EMPTY PRODUCT ENTRY
                // -------------------------------------------------

                pauseList.Remove(
                    productPause);

                // -------------------------------------------------
                // SAVE
                // -------------------------------------------------

                SavePauseList(
                    pauseList);

                // -------------------------------------------------
                // RESTORE ELIGIBLE DELIVERIES
                // -------------------------------------------------

                SynchronizePauseChanges();

                EnsureDeliveriesAfterResume();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"ClearAllPauseDates Error: {ex}");
            }
        }





        // =====================================================
        // GET ALL PAUSE DATES FOR PRODUCT
        // =====================================================

        public static List<DateTime> GetPauseDates(
    string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(productName))
                {
                    return new List<DateTime>();
                }

                List<PauseData> pauseList =
                    GetPauseList();

                PauseData? productPause =
                    pauseList.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                if (productPause == null)
                {
                    return new List<DateTime>();
                }

                List<DateTime> dates =
                    new List<DateTime>();

                foreach (string dateString
                         in productPause.PauseDates)
                {
                    if (DateTime.TryParse(
                            dateString,
                            out DateTime date))
                    {
                        dates.Add(
                            date.Date);
                    }
                }

                return dates
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();
            }
            catch
            {
                return new List<DateTime>();
            }
        }


        // =====================================================
        // GET PAUSE LIST
        // =====================================================

        private static List<PauseData> GetPauseList()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.pause_json))
                {
                    return new List<PauseData>();
                }

                return JsonSerializer.Deserialize<List<PauseData>>(
                    App_Dummy_Prop.pause_json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    })
                    ?? new List<PauseData>();
            }
            catch
            {
                return new List<PauseData>();
            }
        }


        // =====================================================
        // SAVE PAUSE LIST
        // =====================================================

        private static void SavePauseList(
            List<PauseData> pauseList)
        {
            App_Dummy_Prop.pause_json =
                JsonSerializer.Serialize(
                    pauseList);
        }


        // =====================================================
        // ENSURE NEXT SUBSCRIPTION DELIVERY
        // Works for:
        // Daily     → A, A, A, A...
        // Alternate → A, B, A, B...
        // =====================================================

        public static async Task<bool> HasOrderForDate(
            string productName,
            DateTime date)
        {
            try
            {


                if (PauseHelper.IsDatePaused(date))
                {
                    return false;
                }
                // =====================================================
                // STEP 1: CHECK SUBSCRIPTION
                // =====================================================

                SubscriptionData? subscription =
                    GetSubscription(productName);

                if (subscription != null)
                {
                    // -------------------------------------------------
                    // Paused subscription = no order
                    // -------------------------------------------------

                    if (subscription.IsPaused)
                    {
                        return false;
                    }

                    // -------------------------------------------------
                    // Check subscription start date
                    // -------------------------------------------------

                    if (DateTime.TryParse(
                            subscription.StartDate,
                            out DateTime startDate))
                    {
                        if (date.Date >= startDate.Date)
                        {
                            int quantity =
                                GetDeliveryQuantity(
                                    productName,
                                    date);

                            if (quantity > 0)
                            {
                                return true;
                            }
                        }
                    }
                }


                // =====================================================
                // STEP 2: CHECK DELIVERY JSON
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();

                bool deliveryExists =
                    deliveries.Any(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            DateTime.TryParse(
                                x.DeliveryDate,
                                out DateTime deliveryDate)
                            &&
                            deliveryDate.Date == date.Date
                            &&
                            x.Quantity > 0
                            &&
                            !string.Equals(
                                x.Status,
                                "Skipped",
                                StringComparison.OrdinalIgnoreCase));

                if (deliveryExists)
                {
                    return true;
                }


                // =====================================================
                // STEP 3: CHECK ADD
                // =====================================================

                int addQuantity =
                    await AddHelper.GetAddQuantityAsync(
                        productName,
                        date);

                if (addQuantity > 0)
                {
                    return true;
                }


                // =====================================================
                // NO ORDER
                // =====================================================

                return false;
            }
            catch
            {
                return false;
            }
        }




        public static void EnsureNextDailyDelivery(
    string productName)
{
    try
    {
        // =====================================================
        // STEP 1: GET SUBSCRIPTION
        // =====================================================

        SubscriptionData? subscription =
            GetSubscription(productName);

        if (subscription == null)
        {
            return;
        }


        // =====================================================
        // STEP 2: IGNORE PAUSED SUBSCRIPTION
        // =====================================================

        if (subscription.IsPaused)
        {
            return;
        }


        // =====================================================
        // STEP 3: GET SUBSCRIPTION START DATE
        // =====================================================

        if (!DateTime.TryParse(
                subscription.StartDate,
                out DateTime startDate))
        {
            return;
        }


        // =====================================================
        // STEP 4: GET MINIMUM EDITABLE DELIVERY DATE
        // =====================================================

        DateTime minimumDate =
            GetMinimumEditableDeliveryDate();


        // =====================================================
        // STEP 5: READ EXISTING DELIVERIES
        // =====================================================

        List<DeliveryData> deliveries =
            GetDeliveries();


                // =====================================================
                // STEP 6: CHECK WHETHER A PENDING DELIVERY EXISTS
                // =====================================================

                DeliveryData? pendingDelivery =
    deliveries.FirstOrDefault(
        x =>
            string.Equals(
                x.ProductName,
                productName,
                StringComparison.OrdinalIgnoreCase)
            &&
            string.Equals(
                x.Status,
                "Pending",
                StringComparison.OrdinalIgnoreCase)
            &&
            DateTime.TryParse(
                x.DeliveryDate,
                out DateTime pendingDate)
            &&
            pendingDate.Date >= minimumDate.Date);

                if (pendingDelivery != null)
                {
                    return;
                }



                // =====================================================
                // STEP 7: FIND LATEST DELIVERY DATE
                // =====================================================

                List<DateTime> productDates =
            deliveries
                .Where(
                    x =>
                        string.Equals(
                            x.ProductName,
                            productName,
                            StringComparison.OrdinalIgnoreCase)
                        &&
                        DateTime.TryParse(
                            x.DeliveryDate,
                            out _))
                .Select(
                    x =>
                        DateTime.Parse(
                            x.DeliveryDate).Date)
                .ToList();


        // =====================================================
        // STEP 8: DETERMINE NEXT DELIVERY DATE
        // =====================================================

        DateTime nextDeliveryDate;


        // -----------------------------------------------------
        // NO PREVIOUS DELIVERY
        // -----------------------------------------------------

        if (productDates.Count == 0)
        {
            nextDeliveryDate =
                startDate.Date > minimumDate.Date
                    ? startDate.Date
                    : minimumDate.Date;
        }
        else
        {
            // -------------------------------------------------
            // CONTINUE AFTER LATEST DELIVERY
            // -------------------------------------------------

            DateTime latestDeliveryDate =
                productDates.Max();

            nextDeliveryDate =
                latestDeliveryDate.AddDays(1);


            // -------------------------------------------------
            // NEVER CREATE BEFORE MINIMUM DATE
            // -------------------------------------------------

            if (nextDeliveryDate.Date < minimumDate.Date)
            {
                nextDeliveryDate =
                    minimumDate.Date;
            }
        }


        // =====================================================
        // STEP 9: GET EFFECTIVE QUANTITY
        // =====================================================

        int quantity =
            GetDeliveryQuantity(
                productName,
                nextDeliveryDate);

                



                // =====================================================
                // STEP 10: CHECK WHETHER THAT DATE ALREADY EXISTS
                // =====================================================

                string date =
            nextDeliveryDate.ToString(
                "yyyy-MM-dd");


        DeliveryData? existing =
            deliveries.FirstOrDefault(
                x =>
                    string.Equals(
                        x.ProductName,
                        productName,
                        StringComparison.OrdinalIgnoreCase)
                    &&
                    x.DeliveryDate == date);


        // =====================================================
        // STEP 11: IF ALREADY EXISTS, STOP
        // =====================================================

        if (existing != null)
        {
            return;
        }


        // =====================================================
        // STEP 12: CREATE NEXT DELIVERY
        // =====================================================

        deliveries.Add(
            new DeliveryData
            {
                ProductName =
                    productName,

                DeliveryDate =
                    date,

                Quantity =
                    quantity,

                Status =
                    quantity == 0
                        ? "Skipped"
                        : "Pending"
            });

              


                // =====================================================
                // STEP 13: SAVE
                // =====================================================

                SaveDeliveries(
            deliveries);
    }
    catch
    {
        // Keep application safe
    }
}


        // =====================================================
        // GET SUBSCRIPTION
        // =====================================================

        private static SubscriptionData? GetSubscription(
            string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return null;
                }

                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<
                        List<SubscriptionData>>(
                            App_Dummy_Prop.subscribe_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });

                if (subscriptions == null)
                {
                    return null;
                }

                return subscriptions.FirstOrDefault(
                    x =>
                        string.Equals(
                            x.ProductName,
                            productName,
                            StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }




        // =====================================================
        // GET OVERRIDE QUANTITY
        // =====================================================

        private static int? GetOverrideQuantity(
            string productName,
            DateTime date)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.override_json))
                {
                    return null;
                }

                List<SubscriptionOverride>? overrides =
                    JsonSerializer.Deserialize<
                        List<SubscriptionOverride>>(
                            App_Dummy_Prop.override_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });

                if (overrides == null)
                {
                    return null;
                }

                string selectedDate =
                    date.ToString("yyyy-MM-dd");

                SubscriptionOverride? existing =
                    overrides.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.Date == selectedDate);

                if (existing == null)
                {
                    return null;
                }

                return existing.TotalQty;
            }
            catch
            {
                return null;
            }
        }


        // =====================================================
        // CREATE NEXT SUBSCRIPTION DELIVERY
        // =====================================================

        public static void CreateNextDelivery(
            string productName,
            DateTime deliveryDate)
        {
            try
            {
                // =================================================
                // CHECK WHETHER SUBSCRIPTION EXISTS
                // =================================================

                int quantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);


                // =================================================
                // READ EXISTING DELIVERIES
                // =================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                string date =
                    deliveryDate.ToString(
                        "yyyy-MM-dd");


                // =================================================
                // CHECK IF DELIVERY ALREADY EXISTS
                // =================================================

                DeliveryData? existing =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);


                // =================================================
                // DO NOT CREATE DUPLICATE
                // =================================================

                if (existing != null)
                {
                    return;
                }


                // =================================================
                // CREATE DELIVERY
                // =================================================

                deliveries.Add(
                    new DeliveryData
                    {
                        ProductName =
                            productName,

                        DeliveryDate =
                            date,

                        Quantity =
                            quantity,

                        Status =
                            quantity == 0
                                ? "Skipped"
                                : "Pending"
                    });


                // =================================================
                // SAVE DELIVERY JSON
                // =================================================

                SaveDeliveries(
                    deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }



        // =====================================================
        // CREATE CONTINUOUS DAILY DELIVERIES
        // =====================================================

        // =====================================================
        // CREATE CONTINUOUS DAILY DELIVERIES
        // =====================================================

        public static void CreateContinuousDeliveries(
    string productName,
    int days = 365)
        {
            try
            {
                // =====================================================
                // STEP 1: GET SUBSCRIPTION
                // =====================================================

                SubscriptionData? subscription =
                    GetSubscription(productName);

                if (subscription == null)
                {
                    return;
                }


                // =====================================================
                // STEP 2: PAUSED = STOP FUTURE DELIVERY CREATION
                // =====================================================

                if (subscription.IsPaused)
                {
                    return;
                }


                // =====================================================
                // STEP 3: GET SUBSCRIPTION START DATE
                // =====================================================

                if (!DateTime.TryParse(
                        subscription.StartDate,
                        out DateTime startDate))
                {
                    return;
                }

                startDate =
                    startDate.Date;


                // =====================================================
                // STEP 4: GET TODAY
                // =====================================================

                DateTime today =
                    GetIndiaToday();


                // =====================================================
                // STEP 5: GET EXISTING DELIVERIES
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // STEP 6: DETERMINE FUTURE START DATE
                //
                // NEVER CREATE DELIVERY BEFORE SUBSCRIPTION START DATE
                // =====================================================

                DateTime firstDate =
                    startDate;


                // =====================================================
                // STEP 7: IF DELIVERY RECORDS ALREADY EXIST,
                // CONTINUE AFTER THE LATEST DELIVERY
                // =====================================================

                List<DateTime> productDates =
                    deliveries
                        .Where(x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            DateTime.TryParse(
                                x.DeliveryDate,
                                out _))
                        .Select(x =>
                            DateTime.Parse(
                                x.DeliveryDate).Date)
                        .ToList();


                if (productDates.Count > 0)
                {
                    DateTime latestDate =
                        productDates.Max();

                    firstDate =
                        latestDate.AddDays(1);
                }


                // =====================================================
                // STEP 8: NEVER GO BEFORE START DATE
                // =====================================================

                if (firstDate < startDate)
                {
                    firstDate =
                        startDate;
                }


                // =====================================================
                // STEP 9: CREATE CONTINUOUS FUTURE DELIVERIES
                // =====================================================

                for (int i = 0; i < days; i++)
                {
                    DateTime deliveryDate =
                        firstDate.AddDays(i);


                    // -------------------------------------------------
                    // NEVER CREATE BEFORE SUBSCRIPTION START
                    // -------------------------------------------------

                    if (deliveryDate < startDate)
                    {
                        continue;
                    }


                    string date =
                        deliveryDate.ToString(
                            "yyyy-MM-dd");


                    // -------------------------------------------------
                    // CHECK DUPLICATE
                    // -------------------------------------------------

                    DeliveryData? existing =
                        deliveries.FirstOrDefault(
                            x =>
                                string.Equals(
                                    x.ProductName,
                                    productName,
                                    StringComparison.OrdinalIgnoreCase)
                                &&
                                x.DeliveryDate == date);


                    if (existing != null)
                    {
                        continue;
                    }


                    // -------------------------------------------------
                    // GET EFFECTIVE QUANTITY
                    //
                    // Daily
                    // Alternate
                    // Custom
                    // Calendar Override
                    // -------------------------------------------------

                    int quantity =
                        GetDeliveryQuantity(
                            productName,
                            deliveryDate);


                    // -------------------------------------------------
                    // CREATE DELIVERY RECORD
                    // -------------------------------------------------

                    deliveries.Add(
                        new DeliveryData
                        {
                            ProductName =
                                productName,

                            DeliveryDate =
                                date,

                            Quantity =
                                quantity,

                            Status =
                                quantity == 0
                                    ? "Skipped"
                                    : "Pending"
                        });
                }


                // =====================================================
                // STEP 10: SAVE
                // =====================================================

                SaveDeliveries(
                    deliveries);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"CreateContinuousDeliveries Error: {ex}");
            }
        }

        // =====================================================
        // GET EXISTING DELIVERIES
        // =====================================================

        public static void UpdateDeliveryQuantity(
    string productName,
    DateTime deliveryDate,
    int quantity)
        {
            try
            {

                if (IsDeliveryCompleted(deliveryDate))
                {
                    return;
                }


                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);

                // -------------------------------------------------
                // Delivery does not exist yet
                // -------------------------------------------------

                if (delivery == null)
                {
                    deliveries.Add(
                        new DeliveryData
                        {
                            ProductName = productName,
                            DeliveryDate = date,
                            Quantity = quantity,

                            Status = quantity == 0
                                ? "Skipped"
                                : "Pending"
                        });

                    SaveDeliveries(deliveries);

                    return;
                }

                // -------------------------------------------------
                // Do not modify Delivered delivery
                // -------------------------------------------------

                if (string.Equals(
                    delivery.Status,
                    "Delivered",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // -------------------------------------------------
                // Update Pending delivery
                // -------------------------------------------------

                delivery.Quantity = quantity;

                delivery.Status =
                    quantity == 0
                        ? "Skipped"
                        : "Pending";

                SaveDeliveries(deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }


        public static void EnsureAllDailyDeliveries()
        {
            try
            {



                // =====================================================
                // AUTOMATIC PAUSE EXPIRATION
                // =====================================================

                PauseHelper.TryAutoResume();
                // =====================================================
                // STEP 1: CHECK SUBSCRIPTION JSON
                // =====================================================

                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return;
                }


                // =====================================================
                // STEP 2: READ SUBSCRIPTIONS
                // =====================================================

                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<
                        List<SubscriptionData>>(
                            App_Dummy_Prop.subscribe_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });


                if (subscriptions == null)
                {
                    return;
                }


                // =====================================================
                // STEP 3: PROCESS EVERY SUBSCRIPTION
                // =====================================================

                foreach (
                    SubscriptionData subscription
                    in subscriptions)
                {
                    // -------------------------------------------------
                    // SKIP PAUSED SUBSCRIPTION
                    // -------------------------------------------------

                    if (subscription.IsPaused)
                    {
                        continue;
                    }


                    // -------------------------------------------------
                    // CREATE CONTINUOUS DELIVERIES
                    // -------------------------------------------------

                    CreateContinuousDeliveries(
                        subscription.ProductName,
                        365);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"EnsureAllDailyDeliveries Error: {ex}");
            }
        }



        // =====================================================
        // GET EXISTING DELIVERY QUANTITY
        // =====================================================

        public static int GetExistingDeliveryQuantity(
            string productName,
            DateTime deliveryDate)
        {
            try
            {
                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);

                if (delivery == null)
                {
                    return 0;
                }

                return Math.Max(
                    0,
                    delivery.Quantity);
            }
            catch
            {
                return 0;
            }
        }


        // =====================================================
        // REMOVE ONE DELIVERY
        // PRODUCT + DATE
        // =====================================================

        public static void RemoveDelivery(
            string productName,
            DateTime deliveryDate)
        {
            try
            {

                if (IsDeliveryCompleted(deliveryDate))
                {
                    return;
                }
                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");


                // =================================================
                // FIND DELIVERY
                // =================================================

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);


                // =================================================
                // NOTHING TO REMOVE
                // =================================================

                if (delivery == null)
                {
                    return;
                }


                // =================================================
                // NEVER REMOVE DELIVERED DELIVERY
                // =================================================

                if (string.Equals(
                    delivery.Status,
                    "Delivered",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }


                // =================================================
                // REMOVE DELIVERY
                // =================================================

                deliveries.Remove(delivery);


                // =================================================
                // SAVE DELIVERY JSON
                // =================================================

                SaveDeliveries(deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }


        public static void RefreshPendingDelivery(
    string productName,
    DateTime deliveryDate)
        {
            try
            {
                if (IsDeliveryCompleted(deliveryDate))
                {
                    return;
                }

                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);

                // ---------------------------------------------
                // No delivery exists yet
                // ---------------------------------------------

                if (delivery == null)
                {
                    CreateDelivery(
                        productName,
                        deliveryDate);

                    return;
                }

                // ---------------------------------------------
                // Never modify Delivered delivery
                // ---------------------------------------------

                if (string.Equals(
                    delivery.Status,
                    "Delivered",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // ---------------------------------------------
                // Get current effective quantity
                // ---------------------------------------------

                int quantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);

                delivery.Quantity =
                    quantity;

                delivery.Status =
                    quantity == 0
                        ? "Skipped"
                        : "Pending";

                SaveDeliveries(deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }

        public static void RefreshFuturePendingDeliveries(
    string productName)
        {
            try
            {
                // =====================================================
                // STEP 1: GET ALL DELIVERIES
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // STEP 2: GET MINIMUM EDITABLE DATE
                // =====================================================

                DateTime minimumDate =
                    GetMinimumEditableDeliveryDate();


                // =====================================================
                // STEP 3: FIND FUTURE PENDING DELIVERIES
                // =====================================================

                List<DeliveryData> pendingDeliveries =
                    deliveries
                        .Where(
                            x =>
                                string.Equals(
                                    x.ProductName,
                                    productName,
                                    StringComparison.OrdinalIgnoreCase)
                                &&
                                x.DeliveryDate != null
                                &&
                                DateTime.TryParse(
                                    x.DeliveryDate,
                                    out DateTime deliveryDate)
                                &&
                                deliveryDate.Date >= minimumDate.Date
                                &&
                                string.Equals(
                                    x.Status,
                                    "Pending",
                                    StringComparison.OrdinalIgnoreCase))
                        .ToList();


                // =====================================================
                // STEP 4: UPDATE EACH FUTURE PENDING DELIVERY
                // =====================================================

                foreach (DeliveryData delivery
                         in pendingDeliveries)
                {
                    DateTime deliveryDate =
                        DateTime.Parse(
                            delivery.DeliveryDate);

                    // -------------------------------------------------
                    // GET EFFECTIVE QUANTITY
                    // -------------------------------------------------

                    int quantity =
                        GetDeliveryQuantity(
                            productName,
                            deliveryDate);


                    // -------------------------------------------------
                    // UPDATE QUANTITY
                    // -------------------------------------------------

                    delivery.Quantity =
                        quantity;


                    // -------------------------------------------------
                    // UPDATE STATUS
                    // -------------------------------------------------

                    delivery.Status =
                        quantity == 0
                            ? "Skipped"
                            : "Pending";
                }


                // =====================================================
                // STEP 5: SAVE DELIVERY JSON
                // =====================================================

                SaveDeliveries(
                    deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }


        private static List<DeliveryData> GetDeliveries()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.delivery_json))
                {
                    return new List<DeliveryData>();
                }

                return JsonSerializer.Deserialize<
                    List<DeliveryData>>(
                        App_Dummy_Prop.delivery_json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        })
                    ?? new List<DeliveryData>();
            }
            catch
            {
                return new List<DeliveryData>();
            }
        }


        // =====================================================
        // SAVE DELIVERIES
        // =====================================================

        private static void SaveDeliveries(
            List<DeliveryData> deliveries)
        {
            App_Dummy_Prop.delivery_json =
                JsonSerializer.Serialize(
                    deliveries);
        }

        // =====================================================
        // REMOVE PENDING DELIVERIES
        // =====================================================


        // =====================================================
        // APPLY ADD QUANTITY TO DELIVERY
        // ONE-TIME ADD
        // =====================================================


        public static async Task ApplyAddToDeliveryAsync(
     string productName,
     DateTime deliveryDate)
        {
            try
            {

                if (IsDeliveryCompleted(deliveryDate))
                {
                    return;
                }


                // =================================================
                // STEP 1: GET ADD QUANTITY
                // =================================================

                if (PauseHelper.IsDatePaused(deliveryDate))
                {
                    return;
                }


                int addQuantity =
                   await AddHelper.GetAddQuantityAsync(
                        productName,
                        deliveryDate);


                // =================================================
                // NO ADD QUANTITY
                // =================================================

                if (addQuantity <= 0)
                {
                    return;
                }


                // =================================================
                // STEP 2: GET EXISTING DELIVERIES
                // =================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                string date =
                    deliveryDate.ToString(
                        "yyyy-MM-dd");


                // =================================================
                // STEP 3: FIND DELIVERY
                // =================================================

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);


                // =================================================
                // STEP 4: NEVER MODIFY DELIVERED DELIVERY
                // =================================================

                if (delivery != null &&
                    string.Equals(
                        delivery.Status,
                        "Delivered",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }


                // =================================================
                // STEP 5: GET EFFECTIVE SUBSCRIPTION QUANTITY
                // =================================================

                int subscriptionQuantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);


                // =================================================
                // STEP 6: CALCULATE FINAL QUANTITY
                // =================================================

                int finalQuantity =
                    subscriptionQuantity +
                    Math.Max(0, addQuantity);


                // =================================================
                // STEP 7: DELIVERY DOES NOT EXIST
                // =================================================

                if (delivery == null)
                {
                    deliveries.Add(
                        new DeliveryData
                        {
                            ProductName =
                                productName,

                            DeliveryDate =
                                date,

                            Quantity =
                                finalQuantity,

                            Status =
                                finalQuantity == 0
                                    ? "Skipped"
                                    : "Pending"
                        });
                }
                else
                {
                    // =================================================
                    // STEP 8: REPLACE QUANTITY
                    // =================================================

                    delivery.Quantity =
                        finalQuantity;

                    delivery.Status =
                        finalQuantity == 0
                            ? "Skipped"
                            : "Pending";
                }


                // =================================================
                // STEP 9: SAVE DELIVERY JSON
                // =================================================

                SaveDeliveries(
                    deliveries);


                AddHelper.RemoveAddAsync(
  productName,
  deliveryDate);
            }
            catch
            {
                // Keep application safe
            }
        }


        // =====================================================
        // UPDATE ONE-TIME ADD DELIVERY
        // REPLACES PREVIOUS ADD QUANTITY
        // =====================================================

        public static void UpdateAddDelivery(
            string productName,
            DateTime deliveryDate,
            int addQuantity)
        {
            try
            {

                if (IsDeliveryCompleted(deliveryDate))
                {
                    return;
                }

                // =================================================
                // STEP 1: READ DELIVERIES
                // =================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();

                string date =
                    deliveryDate.ToString(
                        "yyyy-MM-dd");


                // =================================================
                // STEP 2: FIND DELIVERY
                // =================================================

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);


                // =================================================
                // STEP 3: GET NORMAL SUBSCRIPTION QUANTITY
                // =================================================

                int subscriptionQuantity =
                    GetDeliveryQuantity(
                        productName,
                        deliveryDate);


                // =================================================
                // STEP 4: CALCULATE FINAL QUANTITY
                // =================================================

                int finalQuantity =
                    subscriptionQuantity +
                    Math.Max(0, addQuantity);


                // =================================================
                // STEP 5: DELIVERY DOES NOT EXIST
                // =================================================

                if (delivery == null)
                {
                    deliveries.Add(
                        new DeliveryData
                        {
                            ProductName =
                                productName,

                            DeliveryDate =
                                date,

                            Quantity =
                                finalQuantity,

                            Status =
                                finalQuantity == 0
                                    ? "Skipped"
                                    : "Pending"
                        });

                    SaveDeliveries(
                        deliveries);

                    return;
                }


                // =================================================
                // STEP 6: NEVER MODIFY DELIVERED DELIVERY
                // =================================================

                if (string.Equals(
                    delivery.Status,
                    "Delivered",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }


                // =================================================
                // STEP 7: REPLACE QUANTITY
                // =================================================

                delivery.Quantity =
                    finalQuantity;

                delivery.Status =
                    finalQuantity == 0
                        ? "Skipped"
                        : "Pending";


                // =================================================
                // STEP 8: SAVE
                // =================================================

                SaveDeliveries(
                    deliveries);
            }
            catch
            {
                // Keep application safe
            }
        }


        // =====================================================
        // ENSURE DELIVERIES AFTER RESUME
        //
        // Used after the account-level pause is removed.
        //
        // It checks every subscription and makes sure the
        // next eligible delivery exists.
        // =====================================================

        public static void EnsureDeliveriesAfterResume()
        {
            try
            {
                // =====================================================
                // STEP 1:
                // MAKE SURE ACCOUNT IS NOT STILL PAUSED
                // =====================================================

                if (PauseHelper.IsDeliveryPaused())
                {
                    return;
                }


                // =====================================================
                // STEP 2:
                // CHECK SUBSCRIPTION JSON
                // =====================================================

                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return;
                }


                // =====================================================
                // STEP 3:
                // READ ALL SUBSCRIPTIONS
                // =====================================================

                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<
                        List<SubscriptionData>>(
                            App_Dummy_Prop.subscribe_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });


                if (subscriptions == null)
                {
                    return;
                }


                // =====================================================
                // STEP 4:
                // PROCESS EVERY ACTIVE SUBSCRIPTION
                // =====================================================

                foreach (
                    SubscriptionData subscription
                    in subscriptions)
                {
                    // -------------------------------------------------
                    // Subscription itself is paused
                    // -------------------------------------------------

                    if (subscription.IsPaused)
                    {
                        continue;
                    }


                    // -------------------------------------------------
                    // Make sure next delivery exists
                    // -------------------------------------------------

                    EnsureNextDailyDelivery(
                        subscription.ProductName);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"EnsureDeliveriesAfterResume Error: {ex}");
            }
        }




        public static void MarkDeliveryAsDelivered(
    string productName,
    DateTime deliveryDate)
        {
            try
            {
                // =====================================================
                // STEP 1: GET ALL DELIVERIES
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // STEP 2: CONVERT DATE TO JSON FORMAT
                // =====================================================

                string date =
                    deliveryDate.ToString("yyyy-MM-dd");


                // =====================================================
                // STEP 3: FIND THE DELIVERY
                // =====================================================

                DeliveryData? delivery =
                    deliveries.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.DeliveryDate == date);


                // =====================================================
                // STEP 4: DELIVERY DOES NOT EXIST
                // =====================================================

                if (delivery == null)
                {
                    return;
                }


                // =====================================================
                // STEP 5: ALREADY DELIVERED
                // =====================================================

                if (string.Equals(
                    delivery.Status,
                    "Delivered",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }


                // =====================================================
                // STEP 6: CHECK WHETHER DELIVERY WAS SKIPPED
                // =====================================================

                if (delivery.Quantity <= 0)
                {
                    delivery.Status =
                        "Skipped";
                }
                else
                {
                    // =================================================
                    // STEP 7: MARK NORMAL DELIVERY AS DELIVERED
                    // =================================================

                    delivery.Status =
                        "Delivered";
                }


                // =====================================================
                // STEP 8: SAVE CURRENT DELIVERY
                // =====================================================

                SaveDeliveries(
                    deliveries);


                // =====================================================
                // STEP 9: CREATE NEXT DAILY DELIVERY
                // =====================================================

                EnsureNextDailyDelivery(
                    productName);
            }
            catch
            {
                // Keep application safe
            }
        }

        public static void SynchronizeGlobalPauseChanges()
        {
            try
            {
                // =====================================================
                // STEP 1:
                // GET ALL DELIVERY RECORDS
                // =====================================================

                List<DeliveryData> deliveries =
                    GetDeliveries();


                // =====================================================
                // STEP 2:
                // PROCESS EVERY DELIVERY
                // =====================================================

                foreach (DeliveryData delivery in deliveries)
                {
                    // -------------------------------------------------
                    // INVALID DATE
                    // -------------------------------------------------

                    if (!DateTime.TryParse(
                            delivery.DeliveryDate,
                            out DateTime deliveryDate))
                    {
                        continue;
                    }


                    deliveryDate =
                        deliveryDate.Date;


                    // =================================================
                    // NEVER MODIFY COMPLETED DELIVERY
                    // =================================================

                    if (string.Equals(
                            delivery.Status,
                            "Delivered",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }


                    // =================================================
                    // CHECK GLOBAL PAUSE
                    // =================================================

                    bool isPaused =
                        PauseHelper.IsDatePaused(
                            deliveryDate);


                    // =================================================
                    // PAUSED DATE
                    // =================================================

                    if (isPaused)
                    {
                        delivery.Quantity = 0;

                        delivery.Status = "Skipped";

                        continue;
                    }


                    // =================================================
                    // NOT PAUSED
                    //
                    // RESTORE EFFECTIVE DELIVERY QUANTITY
                    // =================================================

                    int quantity =
                        GetDeliveryQuantity(
                            delivery.ProductName,
                            deliveryDate);


                    delivery.Quantity =
                        quantity;


                    delivery.Status =
                        quantity > 0
                            ? "Pending"
                            : "Skipped";
                }


                // =====================================================
                // STEP 3:
                // SAVE UPDATED DELIVERY JSON
                // =====================================================

                SaveDeliveries(
                    deliveries);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SynchronizeGlobalPauseChanges Error: {ex}");
            }
        }

    }
}