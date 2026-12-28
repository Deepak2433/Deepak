    using MauiAppMVVMDEMO.Common;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
using FreshFarm.Database;
using Microsoft.Maui.Storage;



namespace MauiAppMVVMDEMO.Pages.ProductPages;    

    public partial class SubscriptionPage : ContentPage
    {
        // =====================================================
        // PRODUCT DATA RECEIVED FROM ProductDynamicPage
        // =====================================================

        private string productName;
        private string productUnit;

    private Guid? dailyFrequencyId;
    private Guid? alternateFrequencyId;
    private Guid? customFrequencyId;

    private Guid? _existingSubscriptionId;

    private Guid? _existingFrequencyId;

    private int _existingQuantity;

    private int _existingSucceedingQuantity;


    private class ExistingSubscriptionRecord
    {
        public Guid SubscriptionId { get; set; }

        public Guid FrequencyId { get; set; }

        public string FrequencyCode { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public int SucceedingDayQuantity { get; set; }

        public DateTime StartDate { get; set; }

        public bool IsPaused { get; set; }

        public bool AdminPaused { get; set; }

        public string Status { get; set; } = string.Empty;
    }

    private class FrequencyRecord
    {
        public Guid FrequencyId { get; set; }
        public string FrequencyCode { get; set; } = string.Empty;
    }

    private Task _frequencyLoadTask = Task.CompletedTask;

    private readonly Conn_Helper _connHelper = new Conn_Helper();


    private string _masterId = string.Empty;
    private ImageSource? productImage;
    private decimal productPrice;


        // =====================================================
        // FREQUENCY
        // =====================================================

        private string selectedFrequency = "Daily";


        // =====================================================
        // DATE
        // =====================================================

        private DateTime selectedDate;


        // =====================================================
        // DAILY QUANTITY
        // =====================================================

        private int dailyQuantity;

        private bool _isEditingDailyQuantity = false;

        private int originalDailyQuantity;

        private bool isExistingSubscription = false;


        // =====================================================
        // ALTERNATE QUANTITY
        // =====================================================

        private int alternateStartQuantity = 1;
        private int alternateNextQuantity = 0;


        // =====================================================
        // CUSTOM DAYS
        // =====================================================

        private readonly HashSet<DayOfWeek> selectedDays = new();

        private readonly HashSet<DayOfWeek> originalCustomDays = new();


        // =====================================================
        // PAUSE
        // =====================================================

        private bool isPaused = false;

    private bool isAdminPaused = false;
    private bool _isCustomerAdminPaused = false;
    private DateTime? _customerAdminPausedDate; 

    private string _productId;


    // =====================================================
    // CONSTRUCTOR
    // Receives Name, Unit, Image and Price
    // =====================================================


    public SubscriptionPage(
            string ProductId,
            string name,
            string unit,
            ImageSource? image,
            decimal price
       
            )
        {
            InitializeComponent();

        _frequencyLoadTask = LoadFrequencyIdsAsync();

        _masterId = Preferences.Get("CredentialId", string.Empty);


        _productId = ProductId;




        // Daily is the default frequency
        selectedFrequency = "Daily";

            // Calendar icon is NOT required for Daily
            AlternativeCalendarBorder.IsVisible = false;
    



        // =================================================
        // SAVE PRODUCT DATA
        // =================================================

        productName = name;
            productUnit = unit;
            productImage = image;

        System.Diagnostics.Debug.WriteLine(
    $"Subscription Image is NULL: {productImage == null}");

        System.Diagnostics.Debug.WriteLine(
            $"Subscription Image Type: {productImage?.GetType().FullName}");
        productPrice = price;
       

        

            // =================================================
            // DISPLAY PRODUCT DATA
            // =================================================

            ProductNameLabel.Text =
                productName;

            ProductUnitLabel.Text =
                productUnit;

            ProductPriceLabel.Text =
                $"₹{productPrice:0}";

            ProductImage.Source =
                productImage;

        System.Diagnostics.Debug.WriteLine(
    $"Subscription Image Source: {ProductImage.Source}");


        // =================================================
        // DEFAULT DATE = TOMORROW
        // =================================================

        selectedDate =
        DeliveryHelper.GetMinimumEditableDeliveryDate();

            SubscriptionDatePicker.Date =
                selectedDate;

        

            DateLabel.Text =
                selectedDate.ToString("dd-M-yyyy");


            // =================================================
            // DEFAULT QUANTITIES
            // =================================================

            DailyQuantityLabel.Text =
               dailyQuantity.ToString();

   
            DailyQuantityEntry.Text =
                dailyQuantity.ToString();

            AlternateStartQuantityLabel.Text =
                alternateStartQuantity.ToString();

            AlternateNextQuantityLabel.Text =
                alternateNextQuantity.ToString();


            SetupDailyQuantityEntry();


           



            UpdatePauseButton();


            // =================================================
            // DEFAULT FREQUENCY
            // =================================================

            ShowDaily();


            // =================================================
            // BUTTON STATE
            // =================================================

            UpdateButtonState();

        _ = LoadExistingSubscriptionAsync();
    }


    private async Task LoadFrequencyIdsAsync()
    {
        const string sql = """
        SELECT
            FrequencyId,
            FrequencyCode
        FROM dbo.Subscription_Frequencies
        WHERE IsActive = 1
          AND FrequencyCode IN
          (
              'DAILY',
              'ALTERNATE_DAYS',
              'CUSTOM_DAYS'
          );
        """;

        try
        {
            var frequencies =
                await _connHelper.QueryAsync<FrequencyRecord>(sql);

            foreach (var frequency in frequencies)
            {
                switch (frequency.FrequencyCode)
                {
                    case "DAILY":
                        dailyFrequencyId = frequency.FrequencyId;
                        break;

                    case "ALTERNATE_DAYS":
                        alternateFrequencyId = frequency.FrequencyId;
                        break;

                    case "CUSTOM_DAYS":
                        customFrequencyId = frequency.FrequencyId;
                        break;
                }
            }

            if (dailyFrequencyId == null ||
                alternateFrequencyId == null ||
                customFrequencyId == null)
            {
                throw new Exception(
                    "One or more subscription frequencies are missing.");
            }

            System.Diagnostics.Debug.WriteLine(
                $"Daily Frequency ID: {dailyFrequencyId}");

            System.Diagnostics.Debug.WriteLine(
                $"Alternate Frequency ID: {alternateFrequencyId}");

            System.Diagnostics.Debug.WriteLine(
                $"Custom Frequency ID: {customFrequencyId}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Frequency Loading Error: {ex}");
        }
    }


    private async Task<bool> SaveSubscriptionToSqlAsync(bool isUpdate)
    {
        System.Diagnostics.Debug.WriteLine(
            "SaveSubscriptionToSqlAsync started.");

        try
        {
            // =========================================
            // 1. VALIDATE CUSTOMER AND PRODUCT
            // =========================================

            if (string.IsNullOrWhiteSpace(_masterId))
                throw new Exception("Customer ID is missing.");

            if (string.IsNullOrWhiteSpace(_productId))
                throw new Exception("Product ID is missing.");


            // =========================================
            // 2. GET SELECTED FREQUENCY INFORMATION
            // =========================================

            string frequencyCode;
            string frequencyName;
            short? frequencyIntervalDays;
            bool isCustomDays;

            int? intervalDays = null;
            string scheduleType;
            string dayOfWeekList = string.Empty;

            if (selectedFrequency == "Daily")
            {
                frequencyCode = "DAILY";
                frequencyName = "Daily";
                frequencyIntervalDays = 1;
                isCustomDays = false;

                scheduleType = "INTERVAL";
                intervalDays = 1;
            }
            else if (selectedFrequency == "Alternate")
            {
                frequencyCode = "ALTERNATE_DAYS";
                frequencyName = "Alternate Days";
                frequencyIntervalDays = 2;
                isCustomDays = false;

                scheduleType = "INTERVAL";
                intervalDays = 2;
            }
            else if (selectedFrequency == "Custom")
            {
                frequencyCode = "CUSTOM_DAYS";
                frequencyName = "Custom Days";
                frequencyIntervalDays = null;
                isCustomDays = true;

                scheduleType = "WEEKDAY";

                // SQL mapping: Monday = 1 ... Sunday = 7.
                dayOfWeekList = string.Join(
                    ",",
                    selectedDays.Select(day =>
                        ((int)day + 6) % 7 + 1));

                if (string.IsNullOrWhiteSpace(dayOfWeekList))
                    throw new Exception(
                        "Please select at least one custom day.");
            }
            else
            {
                throw new Exception(
                    "Invalid subscription frequency selected.");
            }


            // =========================================
            // 3. DETERMINE QUANTITIES
            // =========================================

            int quantity = selectedFrequency switch
            {
                "Daily" => dailyQuantity,
                "Alternate" => alternateStartQuantity,
                "Custom" => dailyQuantity,
                _ => 0
            };

            int succeedingQuantity =
                selectedFrequency == "Alternate"
                    ? alternateNextQuantity
                    : 0;

            if (quantity <= 0)
                throw new Exception(
                    "Please enter a valid quantity.");


            // =========================================
            // 4. SQL TRANSACTION
            // =========================================

            const string sql = """

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY

    BEGIN TRANSACTION;

    DECLARE @FrequencyId UNIQUEIDENTIFIER;
    DECLARE @SubscriptionId UNIQUEIDENTIFIER;


    -- =========================================
    -- GET OR CREATE SELECTED FREQUENCY
    -- =========================================

    SELECT
        @FrequencyId = FrequencyId
    FROM dbo.Subscription_Frequencies
        WITH (UPDLOCK, HOLDLOCK)
    WHERE FrequencyCode = @FrequencyCode;

    -- Create only when selected frequency
    -- does not already exist.
    IF @FrequencyId IS NULL
    BEGIN

        INSERT INTO dbo.Subscription_Frequencies
        (
            FrequencyCode,
            FrequencyName,
            IntervalDays,
            IsCustomDays,
            IsActive
        )
        VALUES
        (
            @FrequencyCode,
            @FrequencyName, 
            @FrequencyIntervalDays,
            @IsCustomDays,
            1
        );

        SELECT
            @FrequencyId = FrequencyId
        FROM dbo.Subscription_Frequencies
        WHERE FrequencyCode = @FrequencyCode;

    END;


    -- =========================================
    -- FIND EXISTING SUBSCRIPTION
    -- =========================================

        SELECT TOP 1
    @SubscriptionId = SubscriptionId
FROM dbo.Subscriptions WITH (UPDLOCK, HOLDLOCK)
WHERE CredentialId = @MasterId
  AND ProductId = @ProductId
  AND Status <> 'Cancelled'
ORDER BY CreatedDate DESC;

    -- =========================================
    -- UPDATE EXISTING SUBSCRIPTION
    -- =========================================

    IF @SubscriptionId IS NOT NULL
    BEGIN

        UPDATE dbo.Subscriptions
        SET
            FrequencyId = @FrequencyId,
            Quantity = @Quantity,
            SucceedingDayQuantity = @SucceedingDayQuantity,
            IsPaused = @IsPaused,

            Status = CASE
                WHEN @IsPaused = 1 THEN 'Paused'
                ELSE 'Active'
            END,

            ModifiedDate = SYSDATETIME()

        WHERE SubscriptionId = @SubscriptionId;

    END
    ELSE
    BEGIN

        -- =====================================
        -- INSERT NEW SUBSCRIPTION
        -- =====================================

        DECLARE @NewSubscription TABLE
        (
            SubscriptionId UNIQUEIDENTIFIER
        );

        INSERT INTO dbo.Subscriptions
        (
            CredentialId,
            ProductId,
            FrequencyId,
            Quantity,
            SucceedingDayQuantity,
            StartDate,
            IsPaused,
            Status
        )
        OUTPUT INSERTED.SubscriptionId
            INTO @NewSubscription

        VALUES
        (
            @MasterId,
            @ProductId,
            @FrequencyId,
            @Quantity,
            @SucceedingDayQuantity,
            @StartDate,
            @IsPaused,

            CASE
                WHEN @IsPaused = 1 THEN 'Paused'
                ELSE 'Active'
            END
        );

        SELECT
            @SubscriptionId = SubscriptionId
        FROM @NewSubscription;

    END;


    -- =========================================
    -- REPLACE OLD SCHEDULE RECORDS
    -- =========================================

    DELETE FROM dbo.Subscription_Schedules
    WHERE SubscriptionId = @SubscriptionId;


    -- =========================================
    -- DAILY / ALTERNATE DAYS
    -- =========================================

    IF @ScheduleType = 'INTERVAL'
    BEGIN

        INSERT INTO dbo.Subscription_Schedules
        (
            SubscriptionId,
            ScheduleType,
            DayOfWeek,
            IntervalDays
        )
        VALUES
        (
            @SubscriptionId,
            'INTERVAL',
            NULL,
            @IntervalDays
        );

    END
    ELSE
    BEGIN

        -- =====================================
        -- CUSTOM SELECTED WEEKDAYS
        -- =====================================

        INSERT INTO dbo.Subscription_Schedules
        (
            SubscriptionId,
            ScheduleType,
            DayOfWeek,
            IntervalDays
        )
        SELECT
            @SubscriptionId,
            'WEEKDAY',
            TRY_CONVERT(TINYINT, value),
            NULL
        FROM STRING_SPLIT(@DayOfWeekList, ',');

    END;

    -- =========================================
    -- DEACTIVATE ADMIN CANCELLATION NOTICE
    -- =========================================

    UPDATE dbo.Subscription_Admin_Cancellation_History
    SET
        IsNoticeActive = 0
    WHERE CredentialId = @MasterId
      AND ProductId = @ProductId
      AND IsNoticeActive = 1;
-- =========================================
    -- DEACTIVATE ADMIN CANCELLATION NOTICE
    -- =========================================

    UPDATE dbo.Subscription_Admin_Cancellation_History
    SET
        IsNoticeActive = 0
    WHERE CredentialId = @MasterId
      AND ProductId = @ProductId
      AND IsNoticeActive = 1;



    -- =========================================
    -- COMMIT
    -- =========================================

    COMMIT TRANSACTION;

    SELECT 1 AS Result;

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;

END CATCH;

""";


            // =========================================
            // 5. EXECUTE SQL
            // =========================================

            int? result =
                await _connHelper.QuerySingleOrDefaultAsync<int>(
                    sql,
                    new
                    {
                        MasterId = _masterId,
                        ProductId = _productId,

                        FrequencyCode = frequencyCode,
                        FrequencyName = frequencyName,
                        FrequencyIntervalDays = frequencyIntervalDays,
                        IsCustomDays = isCustomDays,

                        Quantity = quantity,
                        SucceedingDayQuantity = succeedingQuantity,

                        StartDate = selectedDate.Date,
                        IsPaused = isPaused,

                        ScheduleType = scheduleType,
                        IntervalDays = intervalDays,
                        DayOfWeekList = dayOfWeekList
                    });


            if (result != 1)
                throw new Exception(
                    "Subscription could not be saved in SQL Server.");


            System.Diagnostics.Debug.WriteLine(
                $"Subscription saved successfully. Frequency: {frequencyCode}");

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"SQL Subscription Save Error: {ex}");

            await DisplayAlertAsync(
                "Subscription Error",
                ex.Message,
                "OK");

            return false;
        }
    }

    private void SetupDailyQuantityEntry()
        {
            if (DailyQuantityEntry == null)
                return;

            DailyQuantityEntry.HandlerChanged += (_, _) =>
            {
    #if ANDROID

                var editText =
                    DailyQuantityEntry.Handler?.PlatformView
                    as Android.Widget.EditText;

                if (editText != null)
                {
                    // Numeric keyboard
                    editText.InputType =
                        Android.Text.InputTypes.ClassNumber;

                    // Digits only
                    editText.KeyListener =
                        Android.Text.Method.DigitsKeyListener
                            .GetInstance("0123456789");




                }

    #elif WINDOWS

            var textBox =
                DailyQuantityEntry.Handler?.PlatformView
                as Microsoft.UI.Xaml.Controls.TextBox;

            if (textBox != null)
            {
                // Remove Windows Copy/Paste menu
            

                // Allow numbers only
                textBox.BeforeTextChanging += (_, args) =>
                {
                    string text =
                        args.NewText ?? string.Empty;

                    if (!text.All(
                            c => c >= '0' && c <= '9'))
                    {
                        args.Cancel = true;
                    }
                };
            }

    #endif
            };

            DailyQuantityEntry.Completed += (_, _) =>
            {
                CommitDailyQuantityEdit();
            };


            // =================================================
            // ENTRY LOSES FOCUS
            // =================================================

            DailyQuantityEntry.Unfocused += (_, _) =>
            {
                CommitDailyQuantityEdit();
            };
        }

        private void StartDailyQuantityEditing()
        {
            if (_isEditingDailyQuantity)
                return;

            _isEditingDailyQuantity = true;

            DailyQuantityEntry.Text =
                dailyQuantity.ToString();

            DailyQuantityLabel.IsVisible = false;

            DailyQuantityEntry.IsVisible = true;

            DailyQuantityEntry.Focus();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                DailyQuantityEntry.CursorPosition =
                    DailyQuantityEntry.Text?.Length ?? 0;
            });
        }
        private void CommitDailyQuantityEdit()
        {
            if (!_isEditingDailyQuantity)
                return;

            string text =
                DailyQuantityEntry.Text?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(text))
            {
                dailyQuantity = 1;
            }
            else if (int.TryParse(
                text,
                out int value))
            {
                dailyQuantity =
                    value <= 0 ? 1 : value;
            }
            else
            {
                dailyQuantity = 1;
            }

            DailyQuantityEntry.Text =
                dailyQuantity.ToString();

            DailyQuantityLabel.Text =
                dailyQuantity.ToString();

            DailyQuantityEntry.IsVisible = false;

            DailyQuantityLabel.IsVisible = true;

            _isEditingDailyQuantity = false;

            DailyQuantityEntry.Unfocus();

            UpdateButtonState();

        

    }

        private void DailyQuantityLabel_Tapped(
        object sender,
        TappedEventArgs e)
        {
            StartDailyQuantityEditing();
        }
        private void DailyQuantityEntry_Completed(
        object sender,
        EventArgs e)
        {
            CommitDailyQuantityEdit();
        }


    private async Task CheckCustomerAdminPauseAsync()
    {
        string pauseSql = @"
SELECT TOP 1
    AdminPausedDate
FROM dbo.Customer_Admin_Subscription_Pause_History
WHERE CredentialId = @CredentialId
  AND IsActive = 1
ORDER BY AdminPausedDate DESC;";

        var activePause = (await _connHelper
            .QueryAsync<CustomerAdminPauseInfo>(
                pauseSql,
                new { CredentialId = _masterId }))
            .FirstOrDefault();

        if (activePause != null)
        {
            _isCustomerAdminPaused = true;
            _customerAdminPausedDate = activePause.AdminPausedDate;

            await DisplayAlertAsync(
                "All Subscriptions On Hold",
                $"Your All Subscriptions Are in Hold From " +
                $"{activePause.AdminPausedDate:dd-MM-yyyy}. " +
                "Please Contact Administrator.",
                "OK");

            return;
        }

        _isCustomerAdminPaused = false;
        _customerAdminPausedDate = null;

        // Check whether Admin recently resumed all subscriptions.
        string resumeSql = @"
SELECT TOP 1
    AdminPausedDate,
    AdminResumedDate
FROM dbo.Customer_Admin_Subscription_Pause_History
WHERE CredentialId = @CredentialId
  AND ResumeNoticeActive = 1
ORDER BY AdminResumedDate DESC;";

        var resumedNotice = (await _connHelper
            .QueryAsync<CustomerAdminPauseInfo>(
                resumeSql,
                new { CredentialId = _masterId }))
            .FirstOrDefault();

        if (resumedNotice != null)
        {
            await DisplayAlertAsync(
                "All Subscriptions Active",
                $"Your All Subscriptions Are Active Now From " +
                $"{resumedNotice.AdminPausedDate:dd-MM-yyyy}.",
                "OK");

            string updateSql = @"
UPDATE dbo.Customer_Admin_Subscription_Pause_History
SET ResumeNoticeActive = 0
WHERE CredentialId = @CredentialId
  AND ResumeNoticeActive = 1;";

            await _connHelper.ExecuteAsync(
                updateSql,
                new { CredentialId = _masterId });
        }
    }
    private class CustomerAdminPauseInfo
    {
        public DateTime AdminPausedDate { get; set; }
        public DateTime? AdminResumedDate { get; set; }
    }
    private void DailyQuantityEntry_Unfocused(
        object sender,
        FocusEventArgs e)
        {
            CommitDailyQuantityEdit();
        }


        // =====================================================
        // CALENDAR ICON
        // =====================================================

        private void CalendarIcon_Tapped(
            object sender,
            TappedEventArgs e)
        {
            // =================================================
            // EXISTING SUBSCRIPTION
            // START DATE IS READ-ONLY
            // =================================================

            if (isExistingSubscription)
            {
                return;
            }


            // =================================================
            // NEW SUBSCRIPTION
            // OPEN DATE PICKER
            // =================================================

            SubscriptionDatePicker.Focus();
        }


    private string _existingFrequency = "Daily";

    private async Task LoadExistingSubscriptionAsync()
    {
        try
        {
            await _frequencyLoadTask;
            await CheckCustomerAdminPauseAsync();

            const string sql = """
            SELECT TOP 1
                s.SubscriptionId,
                s.FrequencyId,
                f.FrequencyCode,
                s.Quantity,
                ISNULL(s.SucceedingDayQuantity, 0) AS SucceedingDayQuantity,
                s.StartDate,
                ISNULL(s.IsPaused, 0) AS IsPaused,
            ISNULL(s.AdminPaused, 0) AS AdminPaused,
                ISNULL(s.Status, 'Active') AS Status
            FROM dbo.Subscriptions s
            INNER JOIN dbo.Subscription_Frequencies f
                ON f.FrequencyId = s.FrequencyId
            WHERE s.CredentialId = @MasterId
              AND s.ProductId = @ProductId
              AND ISNULL(s.Status, 'Active') <> 'Cancelled'
            ORDER BY s.CreatedDate DESC;
            """;

            var existing =
                await _connHelper.QuerySingleOrDefaultAsync<ExistingSubscriptionRecord>(
                    sql,
                    new
                    {
                        MasterId = _masterId,
                        ProductId = _productId
                    });

            if (existing == null)
            {
                isExistingSubscription = false;
                _existingSubscriptionId = null;

                dailyQuantity = 1;
                originalDailyQuantity = 1;

                selectedFrequency = "Daily";
                isPaused = false;

                selectedDays.Clear();
                originalCustomDays.Clear();

                DailyQuantityLabel.Text = "1";
                DailyQuantityEntry.Text = "1";

                ShowDaily();
                UpdateSubscriptionButtonVisibility();
                UpdatePauseButton();
                UpdateButtonState();

                return;
            }

            // Existing SQL subscription found.
            isExistingSubscription = true;

            _existingSubscriptionId = existing.SubscriptionId;
            _existingFrequencyId = existing.FrequencyId;
            _existingQuantity = existing.Quantity;
            _existingSucceedingQuantity = existing.SucceedingDayQuantity;

            _existingFrequency = existing.FrequencyCode switch
            {
                "DAILY" => "Daily",
                "ALTERNATE_DAYS" => "Alternate",
                "CUSTOM_DAYS" => "Custom",
                _ => "Daily"
            };

            selectedFrequency = _existingFrequency;

            dailyQuantity = Math.Max(1, existing.Quantity);
            originalDailyQuantity = dailyQuantity;

            alternateStartQuantity = Math.Max(1, existing.Quantity);
            alternateNextQuantity = Math.Max(0, existing.SucceedingDayQuantity);

            selectedDate = existing.StartDate.Date;

            SubscriptionDatePicker.Date = selectedDate;
            DateLabel.Text = selectedDate.ToString("dd-M-yyyy");

            isPaused = existing.IsPaused;
            isAdminPaused = existing.AdminPaused;

            // Load the existing custom weekdays.
            selectedDays.Clear();
            originalCustomDays.Clear();

            const string scheduleSql = """
            SELECT DayOfWeek
            FROM dbo.Subscription_Schedules
            WHERE SubscriptionId = @SubscriptionId
              AND ScheduleType = 'WEEKDAY'
              AND DayOfWeek IS NOT NULL;
            """;

            var savedDays =
                await _connHelper.QueryAsync<int>(
                    scheduleSql,
                    new
                    {
                        SubscriptionId = existing.SubscriptionId
                    });

            foreach (int sqlDay in savedDays)
            {
                if (sqlDay >= 1 && sqlDay <= 7)
                {
                    // SQL: Monday=1 ... Sunday=7
                    // C#: Sunday=0 ... Saturday=6
                    DayOfWeek day = (DayOfWeek)(sqlDay % 7);

                    selectedDays.Add(day);
                    originalCustomDays.Add(day);
                }
            }

            DailyQuantityLabel.Text = dailyQuantity.ToString();
            DailyQuantityEntry.Text = dailyQuantity.ToString();

            AlternateStartQuantityLabel.Text =
                alternateStartQuantity.ToString();

            AlternateNextQuantityLabel.Text =
                alternateNextQuantity.ToString();

            UpdateCustomDaysUI();

            if (selectedFrequency == "Alternate")
                ShowAlternate();
            else if (selectedFrequency == "Custom")
                ShowCustom();
            else
                ShowDaily();

            UpdateSubscriptionButtonVisibility();
            UpdatePauseButton();
            UpdateButtonState();

            System.Diagnostics.Debug.WriteLine(
                $"Existing SQL subscription loaded: {_existingSubscriptionId}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadExistingSubscription Error: {ex}");

            await DisplayAlertAsync(
                "Subscription Loading Error",
                ex.Message,
                "OK");
        }
    }



    private void UpdateCustomDaysUI()
        {
            SetDaySelected(
                SundayBorder,
                selectedDays.Contains(DayOfWeek.Sunday));

            SetDaySelected(
                MondayBorder,
                selectedDays.Contains(DayOfWeek.Monday));

            SetDaySelected(
                TuesdayBorder,
                selectedDays.Contains(DayOfWeek.Tuesday));

            SetDaySelected(
                WednesdayBorder,
                selectedDays.Contains(DayOfWeek.Wednesday));

            SetDaySelected(
                ThursdayBorder,
                selectedDays.Contains(DayOfWeek.Thursday));

            SetDaySelected(
                FridayBorder,
                selectedDays.Contains(DayOfWeek.Friday));

            SetDaySelected(
                SaturdayBorder,
                selectedDays.Contains(DayOfWeek.Saturday));
        }
        private void UpdateSubscriptionButtonVisibility()
        {
            if (isExistingSubscription)
            {
                PlaceOrderButton.IsVisible = false;
                UpdateButton.IsVisible = true;
            }
            else
            {
                PlaceOrderButton.IsVisible = true;
                UpdateButton.IsVisible = false;
            }
        }


        private void SetDaySelected(
        Border border,
        bool selected)
        {
            if (selected)
            {
                border.BackgroundColor =
                    Colors.Black;

                border.Stroke =
                    Colors.Black;
            }
            else
            {
                bool isDarkTheme =
                    Application.Current?.RequestedTheme ==
                    AppTheme.Dark;

                border.BackgroundColor =
                    isDarkTheme
                        ? Color.FromArgb("#1E1E1E")
                        : Colors.White;

                border.Stroke =
                    isDarkTheme
                        ? Color.FromArgb("#555555")
                        : Color.FromArgb("#D7D7D7");
            }
        }



        // =====================================================
        // DATE SELECTED
        // =====================================================

        private void SubscriptionDatePicker_DateSelected(
         object sender,
         DateChangedEventArgs e)
        {
            // =====================================================
            // GET MINIMUM ALLOWED DATE
            // =====================================================

            DateTime minimumDate =
                DeliveryHelper.GetMinimumEditableDeliveryDate();


            // =====================================================
            // GET USER SELECTED DATE
            // =====================================================

            DateTime newDate =
                e.NewDate ?? selectedDate;


            // =====================================================
            // REJECT DATE BEFORE MINIMUM
            // =====================================================

            if (newDate.Date < minimumDate.Date)
            {
                SubscriptionDatePicker.Date =
                    selectedDate;

                return;
            }


            // =====================================================
            // ACCEPT DATE
            // =====================================================

            selectedDate =
         newDate.Date;

            SubscriptionDatePicker.MinimumDate =
        minimumDate;

            // =====================================================
            // UPDATE DATE PICKER
            // =====================================================

            SubscriptionDatePicker.Date =
                selectedDate;


            // =====================================================
            // UPDATE DISPLAY
            // =====================================================

            DateLabel.Text =
                selectedDate.ToString("dd-M-yyyy");


            // =====================================================
            // IMPORTANT:
            // selectedDate is now the Alternate Start Date
            // =====================================================

            UpdateButtonState();
        }


        // =====================================================
        // DAILY
        // =====================================================

        private void Daily_Tapped(
            object sender,
            TappedEventArgs e)
        {
            selectedFrequency = "Daily";
            UpdateDateTitle();

            ShowDaily();

            UpdateButtonState();
        }


        // =====================================================
        // ALTERNATE
        // =====================================================

        // =====================================================
        // ALTERNATE
        // =====================================================

        private void Alternate_Tapped(
            object sender,
            TappedEventArgs e)
        {
            // =================================================
            // COMMIT DAILY ENTRY FIRST
            // =================================================

            CommitDailyQuantityEdit();


            // =================================================
            // PASS DAILY QUANTITY TO ALTERNATE START QUANTITY
            // =================================================

            alternateStartQuantity =
                dailyQuantity;


            // =================================================
            // UPDATE ALTERNATE UI
            // =================================================

            AlternateStartQuantityLabel.Text =
                alternateStartQuantity.ToString();



            selectedFrequency =
                "Alternate";

            UpdateDateTitle();



            ShowAlternate();


            UpdateButtonState();
        }


        // =====================================================
        // CUSTOM
        // =====================================================

        private void Custom_Tapped(
            object sender,
            TappedEventArgs e)
        {
            selectedFrequency = "Custom";

            UpdateDateTitle();

            ShowCustom();

            UpdateButtonState();
        }


        // =====================================================
        // SHOW DAILY
        // =====================================================

        private void ShowDaily()
        {
            DailySection.IsVisible = true;

            AlternateSection.IsVisible = false;

            CustomSection.IsVisible = false;

            AlternativeCalendarBorder.IsVisible = false;


            SetFrequencySelected(
                DailyBorder,
                DailyLabel,
                true);

            SetFrequencySelected(
                AlternateBorder,
                AlternateLabel,
                false);

            SetFrequencySelected(
                CustomBorder,
                CustomLabel,
                false);
        }


        // =====================================================
        // SHOW ALTERNATE
        // =====================================================

        private void ShowAlternate()
        {
            DailySection.IsVisible = false;

            AlternateSection.IsVisible = true;

            CustomSection.IsVisible = false;


            AlternativeCalendarBorder.IsVisible = true;


            SetFrequencySelected(
                DailyBorder,
                DailyLabel,
                false);

            SetFrequencySelected(
                AlternateBorder,
                AlternateLabel,
                true);

            SetFrequencySelected(
                CustomBorder,
                CustomLabel,
                false);
        }


        // =====================================================
        // SHOW CUSTOM
        // =====================================================

        private void ShowCustom()
        {
            DailySection.IsVisible = false;

            AlternateSection.IsVisible = false;

            CustomSection.IsVisible = true;

            AlternativeCalendarBorder.IsVisible = true;


            SetFrequencySelected(
                DailyBorder,
                DailyLabel,
                false);

            SetFrequencySelected(
                AlternateBorder,
                AlternateLabel,
                false);

            SetFrequencySelected(
                CustomBorder,
                CustomLabel,
                true);
        }


        // =====================================================
        // FREQUENCY STYLE
        // =====================================================

        private void SetFrequencySelected(
            Border border,
            Label label,
            bool selected)
        {
            if (selected)
            {
                border.BackgroundColor =
                    Colors.Black;

                border.Stroke =
                    Colors.Black;

                label.TextColor =
                    Colors.White;
            }
            else
            {
                border.BackgroundColor =
                    Colors.White;

                border.Stroke =
                    Color.FromArgb("#D8D8D8");

                label.TextColor =
                    Color.FromArgb("#666666");
            }
        }

        private void DailyQuantityEntry_TextChanged(
         object sender,
         TextChangedEventArgs e)
        {
            string text =
                e.NewTextValue ?? string.Empty;


            // =================================================
            // EMPTY IS ALLOWED WHILE TYPING
            // =================================================

            if (string.IsNullOrEmpty(text))
                return;


            // =================================================
            // NUMBERS ONLY
            // =================================================

            if (!text.All(
                c => c >= '0' && c <= '9'))
            {
                DailyQuantityEntry.Text =
                    dailyQuantity.ToString();

                return;
            }


            // =================================================
            // UPDATE QUANTITY
            // =================================================

            if (int.TryParse(
                text,
                out int value))
            {
                if (value > 0)
                {
                    dailyQuantity = value;

                    UpdateButtonState();
                }
            }
        }

        // =====================================================
        // DAILY MINUS
        // =====================================================


        private void DailyMinus_Clicked(
        object sender,
        EventArgs e)
        {
            // First commit whatever customer typed
            CommitDailyQuantityEdit();


            if (dailyQuantity <= 1)
                return;


            dailyQuantity--;
            DailyQuantityLabel.Text =
            dailyQuantity.ToString();


            DailyQuantityEntry.Text =
                dailyQuantity.ToString();


            UpdateButtonState();
        }

        // =====================================================
        // DAILY PLUS
        // =====================================================

        private void DailyPlus_Clicked(
        object sender,
        EventArgs e)
        {
            // First commit whatever customer typed
            CommitDailyQuantityEdit();


            dailyQuantity++;

            DailyQuantityLabel.Text =
            dailyQuantity.ToString();

            DailyQuantityEntry.Text =
                dailyQuantity.ToString();


            UpdateButtonState();
        }


        // =====================================================
        // ALTERNATE START MINUS
        // =====================================================

        private void AlternateStartMinus_Clicked(
            object sender,
            EventArgs e)
        {
            if (alternateStartQuantity <= 1)
                return;

            alternateStartQuantity--;

            AlternateStartQuantityLabel.Text =
                alternateStartQuantity.ToString();

            UpdateButtonState();
        }


        // =====================================================
        // ALTERNATE START PLUS
        // =====================================================

        private void AlternateStartPlus_Clicked(
            object sender,
            EventArgs e)
        {
            alternateStartQuantity++;

            AlternateStartQuantityLabel.Text =
                alternateStartQuantity.ToString();

            UpdateButtonState();
        }


        // =====================================================
        // ALTERNATE NEXT MINUS
        // =====================================================

        private void AlternateNextMinus_Clicked(
            object sender,
            EventArgs e)
        {
            if (alternateNextQuantity <= 0)
                return;

            alternateNextQuantity--;

            AlternateNextQuantityLabel.Text =
                alternateNextQuantity.ToString();

            UpdateButtonState();
        }


        // =====================================================
        // ALTERNATE NEXT PLUS
        // =====================================================

        private void AlternateNextPlus_Clicked(
            object sender,
            EventArgs e)
        {
            alternateNextQuantity++;

            AlternateNextQuantityLabel.Text =
                alternateNextQuantity.ToString();

            UpdateButtonState();
        }


        // =====================================================
        // SUNDAY
        // =====================================================

        private void Sunday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Sunday,
                SundayBorder);
        }


        // =====================================================
        // MONDAY
        // =====================================================

        private void Monday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Monday,
                MondayBorder);
        }


        // =====================================================
        // TUESDAY
        // =====================================================

        private void Tuesday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Tuesday,
                TuesdayBorder);
        }


        // =====================================================
        // WEDNESDAY
        // =====================================================

        private void Wednesday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Wednesday,
                WednesdayBorder);
        }


        // =====================================================
        // THURSDAY
        // =====================================================

        private void Thursday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Thursday,
                ThursdayBorder);
        }


        // =====================================================
        // FRIDAY
        // =====================================================

        private void Friday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Friday,
                FridayBorder);
        }


        // =====================================================
        // SATURDAY
        // =====================================================

        private void Saturday_Tapped(
            object sender,
            TappedEventArgs e)
        {
            ToggleDay(
                DayOfWeek.Saturday,
                SaturdayBorder);
        }


        // =====================================================
        // TOGGLE DAY
        // =====================================================

        private void ToggleDay(
            DayOfWeek day,
            Border border)
        {
            if (selectedDays.Contains(day))
            {
                selectedDays.Remove(day);

                border.BackgroundColor =
                    Colors.White;

                border.Stroke =
                    Color.FromArgb("#D7D7D7");
            }
            else
            {
                selectedDays.Add(day);

                border.BackgroundColor =
                    Colors.SandyBrown;

                border.Stroke =
                    Colors.SandyBrown;
            }

            UpdateButtonState();
        }

        private void UpdateDateTitle()
        {
            if (string.Equals(
                selectedFrequency,
                "Daily",
                StringComparison.OrdinalIgnoreCase))
            {
                DateTitleLabel.Text = "Start Date";
            }
            else
            {
                DateTitleLabel.Text = "Select Date";
            }
        }



    private async Task<Guid> GetOrCreateFrequencyIdAsync(
    string frequencyCode,
    string frequencyName,
    short? intervalDays,
    bool isCustomDays)
    {
        string sql = @"
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

BEGIN TRANSACTION;

DECLARE @FrequencyId UNIQUEIDENTIFIER;

SELECT @FrequencyId = FrequencyId
FROM dbo.Subscription_Frequencies WITH (UPDLOCK, HOLDLOCK)
WHERE FrequencyCode = @FrequencyCode;

IF @FrequencyId IS NULL
BEGIN
    SET @FrequencyId = NEWID();

    INSERT INTO dbo.Subscription_Frequencies
    (
        FrequencyId,
        FrequencyCode,
        FrequencyName,
        IntervalDays,
        IsCustomDays,
        IsActive
    )
    VALUES
    (
        @FrequencyId,
        @FrequencyCode,
        @FrequencyName,
        @IntervalDays,
        @IsCustomDays,
        1
    );
END;

COMMIT TRANSACTION;

SELECT @FrequencyId;
";

        Guid frequencyId =
            await _connHelper.QuerySingleOrDefaultAsync<Guid>(
                sql,
                new
                {
                    FrequencyCode = frequencyCode,
                    FrequencyName = frequencyName,
                    IntervalDays = intervalDays,
                    IsCustomDays = isCustomDays
                });

        return frequencyId;
    }


    // =====================================================
    // PAUSE
    // =====================================================

    private async void PauseButton_Clicked(object sender, EventArgs e)
    {
        try
        {

            // Customer-wide Admin pause
            if (_isCustomerAdminPaused)
            {
                await DisplayAlertAsync(
                    "Subscription",
                    $"Your All Subscriptions Are in Hold From " +
                    $"{_customerAdminPausedDate:dd-MM-yyyy}. " +
                    "Please Contact Administrator.",
                    "OK");

                return;
            }
            // =========================================
            // DETERMINE PAUSE OR RESUME
            // =========================================

            bool pause = !isPaused;

            // =========================================
            // CUSTOMER-WIDE ADMIN HOLD
            // =========================================

            if (!pause)
            {
                await CheckCustomerAdminPauseAsync();

                if (_isCustomerAdminPaused)
                {
                    return;
                }
            }

            // =========================================
            // INDIVIDUAL PRODUCT ADMIN HOLD
            // =========================================

            if (!pause && isAdminPaused)
            {
                await DisplayAlertAsync(
                    "Subscription",
                    "Your Subscription Is on Hold. Please Contact Administrator.",
                    "OK");

                return;
            }

            string action = pause ? "pause" : "resume";

            bool confirm = await DisplayAlertAsync(
                pause ? "Pause Subscription" : "Resume Subscription",
                $"Are you sure you want to {action} this product subscription?",
                "Yes",
                "No");

            if (!confirm)
                return;

            // =========================================
            // VALIDATE
            // =========================================

            if (_existingSubscriptionId == null)
            {
                await DisplayAlertAsync(
                    "Error",
                    "Subscription ID not found.",
                    "OK");

                return;
            }

            // =========================================
            // PAUSE / RESUME SQL TRANSACTION
            // =========================================

            string sql = @" 
SET NOCOUNT ON;

BEGIN TRY

    BEGIN TRANSACTION;



IF @Pause = 0
   AND EXISTS
   (
       SELECT 1
       FROM dbo.Subscriptions WITH (UPDLOCK, HOLDLOCK)
       WHERE SubscriptionId = @SubscriptionId
         AND CredentialId = @MasterId
         AND AdminPaused = 1
   )
BEGIN
    COMMIT TRANSACTION;
    SELECT -1 AS Result;
    RETURN;
END;

    IF @Pause = 1
    BEGIN

        -- INSERT NORMAL PAUSE HISTORY
        IF NOT EXISTS
        (
            SELECT 1
            FROM dbo.Subscription_Pause_History
            WHERE SubscriptionId = @SubscriptionId
              AND PauseType = 'Normal'
              AND PauseEndDate IS NULL
        )
        BEGIN

            INSERT INTO dbo.Subscription_Pause_History
            (
                PauseHistoryId,
                SubscriptionId,
                PauseType,
                PauseStartDate,
                PauseEndDate,
                CreatedDate,
                ModifiedDate
            )
            VALUES
            (
                NEWID(),
                @SubscriptionId,
                'Normal',
                SYSDATETIME(),
                NULL,
                SYSDATETIME(),
                NULL
            );

        END;

        -- PAUSE SUBSCRIPTION
        UPDATE dbo.Subscriptions
        SET
            IsPaused = 1,
            Status = 'Paused',
            ModifiedDate = SYSDATETIME()
        WHERE SubscriptionId = @SubscriptionId
          AND CredentialId = @MasterId;

    END
    ELSE
    BEGIN

        -- CHECK ACTIVE NORMAL PAUSE HISTORY
        IF NOT EXISTS
        (
            SELECT 1
            FROM dbo.Subscription_Pause_History
            WHERE SubscriptionId = @SubscriptionId
              AND PauseType = 'Normal'
              AND PauseEndDate IS NULL
        )
        BEGIN
            THROW 50001, 'No active Normal pause history found.', 1;
        END;

        -- CLOSE LATEST NORMAL PAUSE HISTORY
         UPDATE dbo.Subscription_Pause_History
SET
    PauseEndDate = SYSDATETIME(),
    ModifiedDate = SYSDATETIME()
WHERE PauseHistoryId =
(
    SELECT TOP (1) PauseHistoryId
    FROM dbo.Subscription_Pause_History
    WHERE SubscriptionId = @SubscriptionId
      AND PauseType = 'Normal'
      AND PauseEndDate IS NULL
    ORDER BY PauseStartDate DESC
);

        -- RESUME SUBSCRIPTION
        UPDATE dbo.Subscriptions
        SET
            IsPaused = 0,
            Status = 'Active',
            ModifiedDate = SYSDATETIME()
        WHERE SubscriptionId = @SubscriptionId
          AND CredentialId = @MasterId;

    END;

    IF @@ROWCOUNT = 0
    BEGIN
        THROW 50002, 'Subscription record was not updated.', 1;
    END;

    COMMIT TRANSACTION;

    SELECT 1 AS Result;

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;

END CATCH;
";

            int? result = await _connHelper.QuerySingleOrDefaultAsync<int>(
                sql,
                new
                {
                    SubscriptionId = _existingSubscriptionId.Value,
                    MasterId = _masterId,
                    Pause = pause
                });

            if (result == -1)
            {
                isPaused = true;
                isAdminPaused = true;

                UpdatePauseButton();
                UpdateButtonState();

                await DisplayAlertAsync(
                    "Subscription",
                    "Your Subscription Is on Hold Please Contact Administrator",
                    "OK");

                return;
            }

            if (result != 1)
            {
                await DisplayAlertAsync(
                    "Error",
                    "Unable to update subscription status.",
                    "OK");

                return;
            }
            // =========================================
            // UPDATE LOCAL PAGE STATE
            // =========================================

            isPaused = pause;

            // Refresh Pause / Resume icon
            UpdatePauseButton();

            // Refresh Update button state
            UpdateButtonState();

            await DisplayAlertAsync(
                pause ? "Subscription Paused" : "Subscription Resumed",
                pause
                    ? "Your product subscription has been paused."
                    : "Your product subscription has been resumed.",
                "OK");


        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Subscription Error",
                ex.Message,
                "OK");
        }
    }

    // =====================================================
    // DELETE
    // =====================================================



    private async void DeleteButton_Clicked(
        object sender,
        TappedEventArgs e)
    {
        if (!isExistingSubscription || _existingSubscriptionId == null)
        {
            await DisplayAlertAsync(
                "Subscription",
                "No saved SQL subscription was found.",
                "OK");

            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Delete Subscription",
            $"Are you sure you want to delete {productName} subscription?",
            "Delete",
            "Cancel");

        if (!confirm)
            return;

        try
        {
            const string sql = """
        SET NOCOUNT ON;
        SET XACT_ABORT ON;

        BEGIN TRY

            BEGIN TRANSACTION;

            -- 1. Cancel the subscription.
            UPDATE dbo.Subscriptions
            SET
                Status = 'Cancelled',
                IsPaused = 0,
        AdminPaused = 0,
                ModifiedDate = SYSDATETIME()
            WHERE SubscriptionId = @SubscriptionId
              AND CredentialId = @MasterId;

            IF @@ROWCOUNT = 0
                THROW 50001, 'Subscription was not found.', 1;

            -- 2. Stop future schedule generation.
            UPDATE dbo.Subscription_Schedules
            SET IsActive = 0
            WHERE SubscriptionId = @SubscriptionId;

            -- 3. Close any active Normal pause history.
            UPDATE dbo.Subscription_Pause_History
            SET
                PauseEndDate = SYSDATETIME(),
                ModifiedDate = SYSDATETIME()
            WHERE SubscriptionId = @SubscriptionId
              AND PauseType = 'Normal'
              AND PauseEndDate IS NULL;

            COMMIT TRANSACTION;

            SELECT 1 AS Result;

        END TRY
        BEGIN CATCH

            IF @@TRANCOUNT > 0
                ROLLBACK TRANSACTION;

            THROW;

        END CATCH;
        """;

            int? result =
                await _connHelper.QuerySingleOrDefaultAsync<int>(
                    sql,
                    new
                    {
                        SubscriptionId = _existingSubscriptionId.Value,
                        MasterId = _masterId
                    });

            if (result != 1)
            {
                await DisplayAlertAsync(
                    "Delete Subscription Error",
                    "Subscription could not be cancelled.",
                    "OK");

                return;
            }

            await DisplayAlertAsync(
                "Subscription Cancelled",
                $"{productName} subscription has been cancelled successfully.",
                "OK");

            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Delete Subscription Error",
                ex.Message,
                "OK");
        }
    }


    private void RemoveSubscription(string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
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
                    return;

                subscriptions.RemoveAll(
                    x => string.Equals(
                        x.ProductName,
                        productName,
                        StringComparison.OrdinalIgnoreCase));

                App_Dummy_Prop.subscribe_json =
                    JsonSerializer.Serialize(subscriptions);
            }
            catch
            {
                // Keep existing behavior
            }
        }

        private void RemoveSubscriptionOverrides(string productName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.override_json))
                {
                    return;
                }

                List<SubscriptionOverride>? overrides =
                    JsonSerializer.Deserialize<List<SubscriptionOverride>>(
                        App_Dummy_Prop.override_json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                if (overrides == null)
                    return;

                overrides.RemoveAll(
                    x => string.Equals(
                        x.ProductName,
                        productName,
                        StringComparison.OrdinalIgnoreCase));

                App_Dummy_Prop.override_json =
                    JsonSerializer.Serialize(overrides);
            }
            catch
            {
                // Keep existing behavior
            }
        }

    private void UpdatePauseButton()
    {
        if (_isCustomerAdminPaused || isPaused || isAdminPaused)
        {
            PauseIconLabel.Text = "▶";   // Resume icon
        }
        else
        {
            PauseIconLabel.Text = "Ⅱ";   // Pause icon
        }
    }


    // =====================================================
    // BUTTON STATE
    // =====================================================

    // =====================================================
    // BUTTON STATE
    // =====================================================

    private void UpdateButtonState()
        {
            // =====================================================
            // START WITH VALID
            // =====================================================

            bool valid = true;


            // =====================================================
            // DAILY
            // =====================================================

            if (selectedFrequency == "Daily")
            {
                if (dailyQuantity < 1)
                {
                    valid = false;
                }
            }


            // =====================================================
            // ALTERNATE
            // =====================================================

            else if (selectedFrequency == "Alternate")
            {
                // Start date quantity must be at least 1
                if (alternateStartQuantity < 1)
                {
                    valid = false;
                }

                // Succeeding quantity can be 0
                if (alternateNextQuantity < 0)
                {
                    valid = false;
                }
            }


            // =====================================================
            // CUSTOM
            // =====================================================

            else if (selectedFrequency == "Custom")
            {
                // Current custom UI still requires
                // at least one selected day.
                if (dailyQuantity < 1)
                {
                    valid = false;
                }

                if (selectedDays.Count == 0)
                {
                    valid = false;
                }
            }


            // =====================================================
            // PAUSED
            // =====================================================

            if (isPaused)
            {
                valid = false;
            }


            // =====================================================
            // CHECK DAILY QUANTITY CHANGE
            // =====================================================

            bool quantityChanged =
                dailyQuantity != originalDailyQuantity;


            // =====================================================
            // BUTTON TEXT
            // =====================================================

            if (isExistingSubscription)
            {
                UpdateButton.Text =
                    "Update";
            }
            else
            {
                UpdateButton.Text =
                    "Place Order";
            }


            // =====================================================
            // EXISTING SUBSCRIPTION
            // =====================================================

            if (isExistingSubscription)
            {
                bool frequencyChanged =
                    !string.Equals(
                        selectedFrequency,
                        GetExistingFrequency(),
                        StringComparison.OrdinalIgnoreCase);

                bool alternateChanged =
                    selectedFrequency == "Alternate" &&
                    (
                        alternateStartQuantity != GetExistingStartQuantity()
                        ||
                        alternateNextQuantity != GetExistingNextQuantity()
                    );

                bool customDaysChanged =
        selectedFrequency == "Custom" &&
        !selectedDays.SetEquals(originalCustomDays);
           
                UpdateButton.IsEnabled =
                    valid &&
                    (
                        quantityChanged
                        ||
                        frequencyChanged
                        ||
                        alternateChanged
                        ||
                        customDaysChanged
                    );
            }
            else
            {
                // =================================================
                // NEW SUBSCRIPTION
                // =================================================

                UpdateButton.IsEnabled =
                    valid;
            }


            // =====================================================
            // BUTTON UI
            // =====================================================

            if (UpdateButton.IsEnabled)
            {
                UpdateButton.BackgroundColor =
                    Colors.Black;

                UpdateButton.TextColor =
                    Colors.White;
            }
            else
            {
                UpdateButton.BackgroundColor =
                    Color.FromArgb("#EEEEEE");

                UpdateButton.TextColor =
                    Color.FromArgb("#AAAAAA");
            }
        }

    // =====================================================
    // GET EXISTING FREQUENCY
    // =====================================================

    private string GetExistingFrequency()
    {
        return _existingFrequency;
    }



    // =====================================================
    // GET EXISTING ALTERNATE START QUANTITY
    // =====================================================

    private int GetExistingStartQuantity()
    {
        return _existingQuantity;
    }


    // =====================================================
    // GET EXISTING ALTERNATE NEXT QUANTITY
    // =====================================================

    private int GetExistingNextQuantity()
    {
        return _existingSucceedingQuantity;
    }


    // =====================================================
    // SAVE SUBSCRIPTION
    // =====================================================

    private void SaveSubscription(
            string name,
            int SubscriptionQuantity)
        {
            // =====================================================
            // READ EXISTING SUBSCRIPTIONS
            // =====================================================

            List<SubscriptionData> subscriptions;

            if (string.IsNullOrWhiteSpace(
                App_Dummy_Prop.subscribe_json))
            {
                subscriptions =
                    new List<SubscriptionData>();
            }
            else
            {
                try
                {
                    subscriptions =
                        JsonSerializer.Deserialize<
                            List<SubscriptionData>>(
                                App_Dummy_Prop.subscribe_json,
                                new JsonSerializerOptions
                                {
                                    PropertyNameCaseInsensitive = true
                                })
                        ?? new List<SubscriptionData>();
                }
                catch
                {
                    subscriptions =
                        new List<SubscriptionData>();
                }
            }


            // =====================================================
            // FIND EXISTING SUBSCRIPTION
            // =====================================================

            SubscriptionData? existing =
                subscriptions.FirstOrDefault(
                    x =>
                        string.Equals(
                            x.ProductName,
                            name,
                            StringComparison.OrdinalIgnoreCase));


            // =====================================================
            // EXISTING SUBSCRIPTION
            // =====================================================

            if (existing != null)
            {
                // ---------------------------------------------
                // UPDATE FREQUENCY
                // ---------------------------------------------

                existing.Frequency =
                    selectedFrequency;


                // ---------------------------------------------
                // DAILY QUANTITY
                // ---------------------------------------------

                existing.subscribe =
                    selectedFrequency == "Daily"
                        ? SubscriptionQuantity
                        : 0;


                // ---------------------------------------------
                // ALTERNATE START QUANTITY
                // ---------------------------------------------

                existing.StartDateQuantity =
                    selectedFrequency == "Alternate"
                        ? alternateStartQuantity
                        : 0;

                // ---------------------------------------------
                // ALTERNATE NEXT-DAY QUANTITY
                // ---------------------------------------------

                existing.SucceedingDayQuantity =
                    selectedFrequency == "Alternate"
                        ? alternateNextQuantity
                        : 0;

                // ---------------------------------------------
                // CUSTOM DAYS
                // ---------------------------------------------

                existing.CustomDayQuantity =
        selectedFrequency == "Custom"
            ? SubscriptionQuantity
            : 0;


                existing.CustomDays =
                    selectedFrequency == "Custom"
                        ? selectedDays.ToList()
                        : new List<DayOfWeek>();

           


                // ---------------------------------------------
                // KEEP EXISTING START DATE
                // ---------------------------------------------

                // Do NOT change existing.StartDate.


                // ---------------------------------------------
                // KEEP PAUSE STATE
                // ---------------------------------------------

                existing.IsPaused =
                    isPaused;
            }
            else
            {
                // =================================================
                // NEW SUBSCRIPTION
                // =================================================

                subscriptions.Add(
                    new SubscriptionData
                    {
                        ProductName =
                            name,

                        Frequency =
                            selectedFrequency,

                        subscribe =
                            selectedFrequency == "Daily"
                                ? SubscriptionQuantity
                                : 0,

                        StartDateQuantity =
                            selectedFrequency == "Alternate"
                                ? alternateStartQuantity
                                : 0,

                        SucceedingDayQuantity =
                            selectedFrequency == "Alternate"
                                ? alternateNextQuantity
                                : 0,

                        CustomDayQuantity =
                selectedFrequency == "Custom"
                    ? SubscriptionQuantity
                    : 0,



                    

                               CustomDays =
                              selectedFrequency == "Custom"
                                ? selectedDays.ToList()
                                : new List<DayOfWeek>(),

                        StartDate =
                            selectedDate.ToString(
                                "yyyy-MM-dd"),

                        IsPaused =
                            false
                    });
            }


            // =====================================================
            // SAVE JSON
            // =====================================================

            App_Dummy_Prop.subscribe_json =
                JsonSerializer.Serialize(
                    subscriptions,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
        }


        // =====================================================
        // UPDATE SUBSCRIPTION
        // =====================================================
        // =====================================================
        // PLACE ORDER - NEW SUBSCRIPTION
        // =====================================================

        // =====================================================
        // PLACE ORDER - NEW SUBSCRIPTION
        // =====================================================

        // =====================================================
        // PLACE ORDER - NEW SUBSCRIPTION
        // =====================================================

        private async void PlaceOrderButton_Clicked(
            object sender,
            EventArgs e)

        {

        System.Diagnostics.Debug.WriteLine(
        "SUBSCRIBE: PlaceOrderButton_Clicked STARTED");
        // =================================================
        // MAKE SURE DAILY ENTRY IS COMMITTED
        // =================================================

        if (selectedFrequency == "Daily")
            {
                CommitDailyQuantityEdit();
            }


            // =================================================
            // VALIDATE
            // =================================================

            if (selectedFrequency == "Daily" &&
                dailyQuantity < 1)
            {
                await DisplayAlertAsync(
                    "Invalid Quantity",
                    "Please select a valid quantity.",
                    "OK");

                return;
            }


            if (selectedFrequency == "Alternate" &&
                alternateStartQuantity < 1)
            {
                await DisplayAlertAsync(
                    "Invalid Quantity",
                    "Start Date Quantity must be at least 1.",
                    "OK");

                return;
            }


        // =================================================
        // SAVE SUBSCRIPTION
        // =================================================

        bool saved = await SaveSubscriptionToSqlAsync(false);

        if (!saved)
            return;


        // =================================================
        // CREATE FIRST DELIVERY
        // =================================================

        DeliveryHelper.EnsureNextDailyDelivery(
                productName);


            // =================================================
            // CREATE FUTURE DELIVERIES
            // =================================================

            DeliveryHelper.CreateContinuousDeliveries(
                productName);


            // =================================================
            // SAVE CURRENT STATE
            // =================================================

            originalDailyQuantity =
                dailyQuantity;


            // =================================================
            // BUILD DETAILS
            // =================================================

            string details;

            if (selectedFrequency == "Alternate")
            {
                decimal firstDayTotal =
                    productPrice *
                    alternateStartQuantity;

                decimal nextDayTotal =
                    productPrice *
                    alternateNextQuantity;

                details =
                    $"Product: {productName}\n" +
                    $"Unit: {productUnit}\n" +
                    $"Frequency: Alternate\n" +
                    $"Start Date: {selectedDate:dd-M-yyyy}\n" +
                    $"Start Date Quantity: {alternateStartQuantity}\n" +
                    $"Succeeding Day Quantity: {alternateNextQuantity}\n" +
                    $"Start Day Total: ₹{firstDayTotal:0}\n" +
                    $"Next Day Total: ₹{nextDayTotal:0}";
            }
            else
            {
                decimal total =
                    productPrice *
                    dailyQuantity;

                details =
                    $"Product: {productName}\n" +
                    $"Unit: {productUnit}\n" +
                    $"Frequency: Daily\n" +
                    $"Start Date: {selectedDate:dd-M-yyyy}\n" +
                    $"Quantity: {dailyQuantity}\n" +
                    $"Total: ₹{total:0}";
            }


            // =================================================
            // CONFIRMATION
            // =================================================

            await DisplayAlertAsync(
                "Subscription Created",
                details,
                "OK");


            // =================================================
            // RETURN
            // =================================================

            await Navigation.PopAsync();
        }

        // =====================================================
        // UPDATE SUBSCRIPTION
        // =====================================================

        private async void UpdateButton_Clicked(
            object sender,
            EventArgs e)
        {
            // =================================================
            // COMMIT DAILY ENTRY
            // =================================================

            if (selectedFrequency == "Daily")
            {
                CommitDailyQuantityEdit();
            }


            // =================================================
            // VALIDATE DAILY
            // =================================================

            if (selectedFrequency == "Daily" &&
                dailyQuantity < 1)
            {
                await DisplayAlertAsync(
                    "Invalid Quantity",
                    "Please select a valid quantity.",
                    "OK");

                return;
            }


            // =================================================
            // VALIDATE ALTERNATE
            // =================================================

            if (selectedFrequency == "Alternate" &&
                alternateStartQuantity < 1)
            {
                await DisplayAlertAsync(
                    "Invalid Quantity",
                    "Start Date Quantity must be at least 1.",
                    "OK");

                return;
            }


        // =================================================
        // SAVE
        // =================================================

        bool saved = await SaveSubscriptionToSqlAsync(true);

        if (!saved)
            return;


        // =================================================
        // REFRESH NEXT DELIVERY
        // =================================================

        DateTime deliveryDate =
                DeliveryHelper.GetMinimumEditableDeliveryDate();


            DeliveryHelper.RefreshPendingDelivery(
                productName,
                deliveryDate);


            // =================================================
            // REFRESH FUTURE DELIVERIES
            // =================================================

            DeliveryHelper.RefreshFuturePendingDeliveries(
                productName);


            // =================================================
            // ALSO EXTEND CONTINUOUS DELIVERY
            // =================================================

            DeliveryHelper.CreateContinuousDeliveries(
                productName);


            // =================================================
            // SAVE ORIGINAL QUANTITY
            // =================================================

            originalDailyQuantity =
                dailyQuantity;

            originalCustomDays.Clear();

            foreach (DayOfWeek day in selectedDays)
            {
                originalCustomDays.Add(day);
            }

        // =================================================
        // UPDATE BUTTON
        // =================================================


        _existingFrequency = selectedFrequency;

        _existingQuantity =
            selectedFrequency == "Alternate"
                ? alternateStartQuantity
                : dailyQuantity;

        _existingSucceedingQuantity =
            selectedFrequency == "Alternate"
                ? alternateNextQuantity
                : 0;

        originalDailyQuantity = dailyQuantity;

        originalCustomDays.Clear();

        foreach (DayOfWeek day in selectedDays)
        {
            originalCustomDays.Add(day);
        }

        UpdateButtonState();


            // =================================================
            // MESSAGE
            // =================================================

            string details;

            if (selectedFrequency == "Alternate")
            {
                details =
                    $"Product: {productName}\n" +
                    $"Frequency: Alternate\n" +
                    $"Start Date: {selectedDate:dd-M-yyyy}\n" +
                    $"Start Date Quantity: {alternateStartQuantity}\n" +
                    $"Succeeding Day Quantity: {alternateNextQuantity}";
            }
            else
            {
                decimal total =
                    productPrice *
                    dailyQuantity;

                details =
                    $"Product: {productName}\n" +
                    $"Frequency: Daily\n" +
                    $"Start Date: {selectedDate:dd-M-yyyy}\n" +
                    $"Quantity: {dailyQuantity}\n" +
                    $"Total: ₹{total:0}";
            }


            await DisplayAlertAsync(
                "Subscription Updated",
                details,
                "OK");
        }

        // =====================================================
        // GET SELECTED DAYS
        // =====================================================

        private string GetSelectedDaysText()
        {
            List<string> days = new();


            if (selectedDays.Contains(
                DayOfWeek.Sunday))
            {
                days.Add("Sunday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Monday))
            {
                days.Add("Monday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Tuesday))
            {
                days.Add("Tuesday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Wednesday))
            {
                days.Add("Wednesday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Thursday))
            {
                days.Add("Thursday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Friday))
            {
                days.Add("Friday");
            }


            if (selectedDays.Contains(
                DayOfWeek.Saturday))
            {
                days.Add("Saturday");
            }


            return string.Join(
                ", ",
                days);
        }
    }