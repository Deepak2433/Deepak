
using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.Common
{
    public static class PauseHelper
    {
        private static readonly Conn_Helper _connHelper = new();

        // SQL pause ranges cached in memory.
        // SQL remains the permanent source of truth.
        private static readonly List<PauseRange> _pausedRanges = new();

        private static readonly object _lock = new();

        private class PauseRange
        {
            public DateTime PauseStartDate { get; set; }

            public DateTime PauseEndDate { get; set; }
        }

        // =====================================================
        // LOGGED-IN CUSTOMER
        // =====================================================

        private static string GetCredentialId()
        {
            return Preferences.Get(
                "CredentialId",
                string.Empty).Trim();
        }

        // =====================================================
        // MINIMUM ALLOWED PAUSE DATE
        // =====================================================

        public static DateTime GetMinimumPauseDate()
        {
            return DeliveryHelper
                .GetMinimumEditableDeliveryDate()
                .Date;
        }

        // =====================================================
        // LOAD ACTIVE WHOLE PAUSE RANGES FROM SQL
        // =====================================================

        public static async Task LoadPauseStateAsync()
        {
            string credentialId = GetCredentialId();

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                throw new InvalidOperationException(
                    "Logged-in customer ID was not found.");
            }

            const string sql = """
                SELECT DISTINCT
                    ph.PauseStartDate,
                    ph.PauseEndDate
                FROM dbo.Subscription_Pause_History AS ph
                INNER JOIN dbo.Subscriptions AS s
                    ON s.SubscriptionId = ph.SubscriptionId
                WHERE s.CredentialId = @CredentialId
                  AND ph.PauseType = 'Whole'
                  AND ph.IsActive = 1
                  AND ph.PauseEndDate IS NOT NULL;
                """;

            List<PauseRange> ranges = (await _connHelper.QueryAsync<PauseRange>(
    sql, new { CredentialId = credentialId })).ToList();

            lock (_lock)
            {
                _pausedRanges.Clear();

                _pausedRanges.AddRange(
                    ranges.Select(x => new PauseRange
                    {
                        PauseStartDate = x.PauseStartDate.Date,
                        PauseEndDate = x.PauseEndDate.Date
                    }));
            }
        }

        // =====================================================
        // GET ALL PAUSED DATES
        // =====================================================

        public static List<DateTime> GetAllPausedDates()
        {
            lock (_lock)
            {
                HashSet<DateTime> dates = new();

                foreach (PauseRange range in _pausedRanges)
                {
                    for (
                        DateTime date = range.PauseStartDate.Date;
                        date <= range.PauseEndDate.Date;
                        date = date.AddDays(1))
                    {
                        dates.Add(date);
                    }
                }

                return dates.OrderBy(x => x).ToList();
            }
        }

        // =====================================================
        // CHECK WHETHER ANY WHOLE PAUSE IS ACTIVE
        // =====================================================

        public static bool IsDeliveryPaused()
        {
            DateTime today = DeliveryHelper.GetIndiaToday().Date;

            lock (_lock)
            {
                return _pausedRanges.Any(
                    x => x.PauseEndDate.Date >= today);
            }
        }

        // =====================================================
        // CHECK ONE DELIVERY DATE
        // =====================================================

        public static bool IsDatePaused(DateTime date)
        {
            DateTime selectedDate = date.Date;

            lock (_lock)
            {
                return _pausedRanges.Any(
                    x => selectedDate >= x.PauseStartDate.Date &&
                         selectedDate <= x.PauseEndDate.Date);
            }
        }

        // =====================================================
        // SAVE OR CHANGE WHOLE PAUSE RANGE
        // =====================================================

        public static async Task PauseDatesAsync(
            IEnumerable<DateTime> dates)
        {
            List<DateTime> selectedDates = dates
                .Select(x => x.Date)
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            if (selectedDates.Count == 0)
            {
                await ResumeDeliveriesAsync();
                return;
            }

            DateTime startDate = selectedDates.First();
            DateTime endDate = selectedDates.Last();

            if (startDate < GetMinimumPauseDate())
            {
                throw new InvalidOperationException(
                    "The selected pause range contains a date that is no longer editable.");
            }

            string credentialId = GetCredentialId();

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                throw new InvalidOperationException(
                    "Logged-in customer ID was not found.");
            }

            const string sql = """
                IF NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.Subscriptions
                    WHERE CredentialId = @CredentialId
                      AND ISNULL(Status, '') <> 'Cancelled'
                )
                BEGIN
                    THROW 50001, 'No subscriptions were found for this customer.', 1;
                END;

                BEGIN TRY
                    BEGIN TRANSACTION;

                    -- Update existing active Whole pause records.
                    UPDATE ph
                    SET
                        ph.PauseStartDate = @StartDate,
                        ph.PauseEndDate = @EndDate,
                        ph.ModifiedDate = SYSDATETIME()
                    FROM dbo.Subscription_Pause_History AS ph
                    INNER JOIN dbo.Subscriptions AS s
                        ON s.SubscriptionId = ph.SubscriptionId
                    WHERE s.CredentialId = @CredentialId
                      AND ISNULL(s.Status, '') <> 'Cancelled'
                      AND ph.PauseType = 'Whole'
                      AND ph.IsActive = 1;

                    -- Insert a Whole pause record for subscriptions
                    -- that do not already have an active Whole record.
                    INSERT INTO dbo.Subscription_Pause_History
                    (
                        SubscriptionId,
                        PauseType,
                        PauseStartDate,
                        PauseEndDate,
                        IsActive
                    )
                    SELECT
                        s.SubscriptionId,
                        'Whole',
                        @StartDate,
                        @EndDate,
                        1
                    FROM dbo.Subscriptions AS s
                    WHERE s.CredentialId = @CredentialId
                      AND ISNULL(s.Status, '') <> 'Cancelled'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM dbo.Subscription_Pause_History AS ph
                          WHERE ph.SubscriptionId = s.SubscriptionId
                            AND ph.PauseType = 'Whole'
                            AND ph.IsActive = 1
                      );

                    COMMIT TRANSACTION;
                END TRY
                BEGIN CATCH
                    IF @@TRANCOUNT > 0
                        ROLLBACK TRANSACTION;

                    THROW;
                END CATCH;
                """;

            await _connHelper.ExecuteAsync(
                sql,
                new
                {
                    CredentialId = credentialId,
                    StartDate = startDate,
                    EndDate = endDate
                });

            // Refresh cache only after SQL succeeds.
            await LoadPauseStateAsync();

            // Update the existing delivery records using the new pause range.
            DeliveryHelper.SynchronizeGlobalPauseChanges();
        }

        // =====================================================
        // REPLACE EXISTING PAUSE RANGE
        // =====================================================

        public static Task ReplacePausedDatesAsync(
            IEnumerable<DateTime> dates)
        {
            return PauseDatesAsync(dates);
        }

        // =====================================================
        // RESUME WHOLE PAUSE RECORDS
        // =====================================================

        public static async Task ResumeDeliveriesAsync()
        {
            string credentialId = GetCredentialId();

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                throw new InvalidOperationException(
                    "Logged-in customer ID was not found.");
            }

            const string sql = """
                UPDATE ph
                SET
                    ph.IsActive = 0,
                    ph.ModifiedDate = SYSDATETIME()
                FROM dbo.Subscription_Pause_History AS ph
                INNER JOIN dbo.Subscriptions AS s
                    ON s.SubscriptionId = ph.SubscriptionId
                WHERE s.CredentialId = @CredentialId
                  AND ph.PauseType = 'Whole'
                  AND ph.IsActive = 1;
                """;

            await _connHelper.ExecuteAsync(
                sql,
                new { CredentialId = credentialId });

            await LoadPauseStateAsync();

            DeliveryHelper.SynchronizeGlobalPauseChanges();
        }

        // =====================================================
        // AUTO RESUME EXPIRED WHOLE PAUSES
        // =====================================================

        public static async Task<bool> TryAutoResumeAsync()
        {
            string credentialId = GetCredentialId();

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                return false;
            }

            DateTime today = DeliveryHelper.GetIndiaToday().Date;

            const string sql = """
                UPDATE ph
                SET
                    ph.IsActive = 0,
                    ph.ModifiedDate = SYSDATETIME()
                FROM dbo.Subscription_Pause_History AS ph
                INNER JOIN dbo.Subscriptions AS s
                    ON s.SubscriptionId = ph.SubscriptionId
                WHERE s.CredentialId = @CredentialId
                  AND ph.PauseType = 'Whole'
                  AND ph.IsActive = 1
                  AND ph.PauseEndDate < @Today;
                """;

            int affectedRows = await _connHelper.ExecuteAsync(
                sql,
                new
                {
                    CredentialId = credentialId,
                    Today = today
                });

            await LoadPauseStateAsync();

            if (affectedRows > 0)
            {
                DeliveryHelper.SynchronizeGlobalPauseChanges();
                return true;
            }

            return false;
        }

        // =====================================================
        // COMPATIBILITY METHODS
        // These will be connected to the async page flow.
        // =====================================================

        public static void PauseDates(IEnumerable<DateTime> dates)
        {
            _ = PauseDatesAsync(dates);
        }

        public static void ReplacePausedDates(IEnumerable<DateTime> dates)
        {
            _ = ReplacePausedDatesAsync(dates);
        }

        public static void ResumeDeliveries()
        {
            _ = ResumeDeliveriesAsync();
        }

        public static void ClearAllPausedDates()
        {
            _ = ResumeDeliveriesAsync();
        }

        // Existing synchronous DeliveryHelper calls can still compile.
        // Expired rows are deactivated by TryAutoResumeAsync().
        public static bool TryAutoResume()
        {
            DateTime today = DeliveryHelper.GetIndiaToday().Date;

            lock (_lock)
            {
                return _pausedRanges.Any(
                    x => x.PauseEndDate.Date < today);
            }
        }
    }
}
