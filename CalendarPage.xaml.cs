using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Maui.Controls;
using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Pages.ProductPages;
using FreshFarm.Database;



namespace MauiAppMVVMDEMO.Pages.CalendarPages
{
    public partial class CalendarPage : ContentPage
    {
        // =========================================================
        // PRODUCT INFORMATION
        // =========================================================

        private readonly string productName;
        private readonly string productUnit;
        private readonly ImageSource? productImage;
        private readonly decimal productPrice;

        private readonly Conn_Helper _connHelper = new Conn_Helper();


        // =========================================================
        // DATE
        // =========================================================

        private DateTime selectedDate;


        // =========================================================
        // CALLBACK
        // Sends selected/default date back to ProductDynamicPage
        // =========================================================

        private readonly Action<DateTime>? dateSelectedCallback;


        // =========================================================
        // QUANTITY
        // =========================================================

        private int quantity;
        private bool _isEditingQuantity = false;

        // =========================================================
        // SUBSCRIPTION STATE
        // =========================================================

        private bool IsSubscribed =>
            GetSubscribedQuantity() > 0;


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public CalendarPage(
            string name,
            string unit,
            ImageSource? image,
            decimal price,
         
            Action<DateTime>? onDateSelected = null)
        {
            InitializeComponent();
#if ANDROID
            QuantityEntry.HandlerChanged += (s, e) =>
            {
                if (QuantityEntry.Handler?.PlatformView is Android.Widget.EditText editText)
                {
                    editText.Background = null;
                }
            };
#endif


            // ---------------------------------------------------------
            // Store Product Information
            // ---------------------------------------------------------

            productName = name;
            productUnit = unit;
            productImage = image;
            productPrice = price;
            // Initial quantity comes from the normal subscription
         

            // ---------------------------------------------------------
            // Store Callback
            // ---------------------------------------------------------

            dateSelectedCallback = onDateSelected;


            // =========================================================
            // PRODUCT UI
            // =========================================================

            ProductNameLabel.Text = productName;

            ProductUnitLabel.Text = productUnit;

            ProductPriceLabel.Text =
                $"₹{productPrice:0}";

            ProductImage.Source =
                productImage;


            // =========================================================
            // DEFAULT DATE
            // =========================================================
            // Tomorrow's date
            //
            // Example:
            // Today    = 11-08-2026
            // Default  = 12-08-2026
            // =========================================================

            // =========================================================
            // GET EARLIEST ALLOWED DELIVERY DATE
            // =========================================================

            DateTime minimumDate =
                DeliveryHelper.GetMinimumEditableDeliveryDate();
                

            // =========================================================
            // SET MINIMUM DATE IN DATE PICKER
            // =========================================================

          



            // =========================================================
            // SET DEFAULT SELECTED DATE
            // =========================================================

            selectedDate =
                minimumDate;

            HiddenDatePicker.Date =
                selectedDate;


            // =========================================================
            // DISPLAY DATE
            // =========================================================

            DateLabel.Text =
                selectedDate.ToString("dd-MM-yyyy");


            // =========================================================
            // SEND DEFAULT DATE IMMEDIATELY
            // =========================================================
            // This is important.
            //
            // ProductDynamicPage will immediately display:
            //
            // Delivery for 12th Aug
            // =========================================================

            dateSelectedCallback?.Invoke(
                selectedDate);


            // =========================================================
            // QUANTITY
            // =========================================================

            QuantityLabel.Text =
                quantity.ToString();

            QuantityEntry.Text =
                quantity.ToString();

            // =========================================================
            // LOAD EXISTING DATE OVERRIDE
            // =========================================================

            // If this Product + Date already has an override,
            // LoadExistingOverride() will replace the quantity.
            LoadExistingOverride();


            UpdateQuantityMode();


            // =========================================================
            // TOTAL
            // =========================================================

            UpdateTotalPrice();


            // =========================================================
            // PLACE ORDER BUTTON
            // =========================================================

            UpdatePlaceOrderButton();
        }


        // =========================================================
        // GET EFFECTIVE QUANTITY FOR SELECTED DATE
        // =========================================================

        private int GetEffectiveQuantity(
            DateTime date)
        {
            // =====================================================
            // STEP 1: GET NORMAL SUBSCRIPTION QUANTITY
            // =====================================================

            int normalQuantity =
                GetSubscribedQuantity();


            // =====================================================
            // STEP 2: CHECK OVERRIDE JSON
            // =====================================================

            if (string.IsNullOrWhiteSpace(
                App_Dummy_Prop.override_json))
            {
                return normalQuantity;
            }


            try
            {
                // =================================================
                // STEP 3: READ OVERRIDES
                // =================================================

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
                    return normalQuantity;
                }


                // =================================================
                // STEP 4: CONVERT DATE TO STORAGE FORMAT
                // =================================================

                string selectedDate =
                    date.ToString("yyyy-MM-dd");


                // =================================================
                // STEP 5: FIND PRODUCT + DATE OVERRIDE
                // =================================================

                SubscriptionOverride? existing =
                    overrides.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.Date == selectedDate);


                // =================================================
                // STEP 6: NO OVERRIDE
                // =================================================

                if (existing == null)
                {
                    return normalQuantity;
                }


                // =================================================
                // STEP 7: OVERRIDE EXISTS
                // =================================================

                return Math.Max(
                    0,
                    existing.TotalQty);
            }
            catch
            {
                // =================================================
                // IF JSON IS INVALID
                // USE NORMAL SUBSCRIPTION QUANTITY
                // =================================================

                return normalQuantity;
            }
        }

        private int GetSubscribedQuantity()
        {
            try
            {
                // =====================================================
                // CHECK SUBSCRIPTION JSON
                // =====================================================

                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return 0;
                }

                // =====================================================
                // READ SUBSCRIPTIONS
                // =====================================================

                List<SubscriptionData>? subscriptions =
                    JsonSerializer.Deserialize<List<SubscriptionData>>(
                        App_Dummy_Prop.subscribe_json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                if (subscriptions == null)
                {
                    return 0;
                }

                // =====================================================
                // FIND CURRENT PRODUCT
                // =====================================================

                SubscriptionData? subscription =
                    subscriptions.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                // =====================================================
                // NO SUBSCRIPTION
                // =====================================================

                if (subscription == null)
                {
                    return 0;
                }

                // =====================================================
                // RETURN NORMAL SUBSCRIPTION QUANTITY
                // =====================================================

                return Math.Max(
                    0,
                    subscription.subscribe);
            }
            catch
            {
                return 0;
            }
        }

        private void StartQuantityEditing()
        {
            if (_isEditingQuantity)
                return;

            _isEditingQuantity = true;

            QuantityEntry.Text =
                quantity.ToString();

            QuantityLabel.IsVisible = false;

            QuantityEntry.IsVisible = true;

            QuantityEntry.Focus();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                QuantityEntry.CursorPosition =
                    QuantityEntry.Text?.Length ?? 0;
            });
        }
        // =========================================================
        // COMMIT QUANTITY EDIT
        // 0 IS ALLOWED
        // =========================================================

        private void CommitQuantityEdit()
        {
            if (!_isEditingQuantity)
                return;

            string text =
                QuantityEntry.Text?.Trim() ?? string.Empty;


            // =====================================================
            // EMPTY
            // =====================================================

            if (string.IsNullOrWhiteSpace(text))
            {
                quantity = 0;
            }

            // =====================================================
            // VALID NUMBER
            // =====================================================

            else if (int.TryParse(
                text,
                out int value))
            {
                quantity =
                    value < 0 ? 0 : value;
            }

            // =====================================================
            // INVALID
            // =====================================================

            else
            {
                quantity = 0;
            }


            QuantityEntry.Text =
                quantity.ToString();

            QuantityLabel.Text =
                quantity.ToString();


            QuantityEntry.IsVisible = false;

            QuantityLabel.IsVisible = true;

            _isEditingQuantity = false;

            QuantityEntry.Unfocus();


            UpdateTotalPrice();

            UpdatePlaceOrderButton();

            UpdateQuantityMode();


            // =====================================================
            // SAVE NON-SUBSCRIBED QUANTITY
            // =====================================================

            if (!IsSubscribed)
            {
                if (quantity > 0)
                {
                    SaveNonSubscribedDelivery();
                }
                else
                {
                    RemoveNonSubscribedDelivery();
                }
            }

            }

        // =========================================================
        // SAVE NON-SUBSCRIBED DELIVERY
        // =========================================================

        private void SaveNonSubscribedDelivery()
        {
            // =====================================================
            // SAFETY
            // =====================================================

            if (IsSubscribed)
                return;


            if (quantity <= 0)
                return;


            if (selectedDate == default)
                return;


            // =====================================================
            // SAVE THROUGH DELIVERY HELPER
            // =====================================================

            DeliveryHelper.UpdateDeliveryQuantity(
                productName,
                selectedDate,
                quantity);
        }

        // =========================================================
        // REMOVE NON-SUBSCRIBED DELIVERY
        // =========================================================

        private void RemoveNonSubscribedDelivery()
        {
            // =====================================================
            // ONLY NON-SUBSCRIBED PRODUCTS
            // =====================================================

            if (IsSubscribed)
                return;


            // =====================================================
            // REMOVE PRODUCT + DATE
            // =====================================================

            DeliveryHelper.RemoveDelivery(
                productName,
                selectedDate);
        }

        // =========================================================
        // QUANTITY LABEL TAPPED
        // =========================================================


        // =========================================================
        // UPDATE QUANTITY MODE
        // =========================================================

        private void UpdateQuantityMode()
        {
            // =====================================================
            // SUBSCRIBED PRODUCT
            // =====================================================

            if (IsSubscribed)
            {
                QuantityControlBorder.IsVisible = true;
                AddItemButton.IsVisible = false;

                return;
            }


            // =====================================================
            // NON-SUBSCRIBED PRODUCT
            // =====================================================

            if (quantity <= 0)
            {
                QuantityControlBorder.IsVisible = false;
                AddItemButton.IsVisible = true;
            }
            else
            {
                QuantityControlBorder.IsVisible = true;
                AddItemButton.IsVisible = false;
            }
        }

        // =========================================================
        // ADD ITEM BUTTON
        // =========================================================

        private void AddItemButton_Clicked(
            object sender,
            EventArgs e)
        {
            // =====================================================
            // ONLY FOR NON-SUBSCRIBED PRODUCTS
            // =====================================================

            if (IsSubscribed)
                return;


            // =====================================================
            // FIRST QUANTITY
            // =====================================================

            quantity = 1;


            // =====================================================
            // UPDATE UI
            // =====================================================

            QuantityLabel.Text =
                quantity.ToString();

            QuantityEntry.Text =
                quantity.ToString();


            // =====================================================
            // SHOW QUANTITY CONTROLS
            // =====================================================

            UpdateQuantityMode();


            // =====================================================
            // UPDATE TOTAL
            // =====================================================

            UpdateTotalPrice();


            // =====================================================
            // SAVE TO DELIVERY JSON
            // =====================================================

            SaveNonSubscribedDelivery();
        }

        // =========================================================
        // ADD ITEM BUTTON
        // =========================================================

        
        private void QuantityLabel_Tapped(
            object sender,
            TappedEventArgs e)
        {
            StartQuantityEditing();
        }

        // =========================================================
        // QUANTITY ENTRY COMPLETED
        // =========================================================

        private void QuantityEntry_Completed(
            object sender,
            EventArgs e)
        {
            CommitQuantityEdit();
        }

        // =========================================================
        // QUANTITY ENTRY UNFOCUSED
        // =========================================================

        private void QuantityEntry_Unfocused(
            object sender,
            FocusEventArgs e)
        {
            CommitQuantityEdit();
        }


        // =========================================================
        // BACK BUTTON
        // =========================================================

        private async void BackButton_Clicked(
            object sender,
            EventArgs e)
        {
            await Navigation.PopAsync();
        }


        // =========================================================
        // CALENDAR ICON
        // =========================================================

        private void CalendarIcon_Tapped(
            object sender,
            TappedEventArgs e)
        {
            HiddenDatePicker.Focus();
        }


        // =========================================================
        // DATE SELECTED
        // =========================================================

        // =========================================================
        // DATE SELECTED
        // =========================================================

        private void HiddenDatePicker_DateSelected(
            object sender,
            DateChangedEventArgs e)
        {
            // =====================================================
            // STEP 1: GET EARLIEST ALLOWED DELIVERY DATE
            // =====================================================

            DateTime minimumDate =
                DeliveryHelper.GetMinimumEditableDeliveryDate();


            // =====================================================
            // STEP 2: GET USER SELECTED DATE
            // =====================================================

            DateTime newDate =
                e.NewDate ?? selectedDate;


            // =====================================================
            // STEP 3: REJECT PREVIOUS DATE
            // =====================================================

            if (newDate.Date < minimumDate.Date)
            {
                // Restore the previously valid date
                HiddenDatePicker.Date =
                    selectedDate;

                return;
            }


            // =====================================================
            // STEP 4: ACCEPT DATE
            // =====================================================

            selectedDate =
                newDate.Date;


            // =====================================================
            // STEP 5: DISPLAY DATE
            // =====================================================

            DateLabel.Text =
                selectedDate.ToString("dd-MM-yyyy");

            if (Application.Current?.RequestedTheme == AppTheme.Dark)
            {
                DateLabel.TextColor = Colors.White;
                DateBorder.Stroke = Color.FromArgb("#555555");
            }
            else
            {
                DateLabel.TextColor = Colors.Black;
                DateBorder.Stroke = Colors.Black;
            }


            // =====================================================
            // STEP 6: CALLBACK
            // =====================================================

            dateSelectedCallback?.Invoke(
                selectedDate);


            // =====================================================
            // STEP 7: LOAD QUANTITY FOR THIS DATE
            // =====================================================

            LoadExistingOverride();


            // =====================================================
            // STEP 8: UPDATE UI
            // =====================================================

            UpdateQuantityMode();

            UpdateTotalPrice();

            UpdatePlaceOrderButton();
        }

        // =========================================================
        // PLUS BUTTON
        // =========================================================

        private void PlusButton_Clicked(
            object sender,
            EventArgs e)
        {
            CommitQuantityEdit();


            // =====================================================
            // INCREASE
            // =====================================================

            quantity++;


            // =====================================================
            // UPDATE UI
            // =====================================================

            QuantityLabel.Text =
                quantity.ToString();

            QuantityEntry.Text =
                quantity.ToString();


            // =====================================================
            // UPDATE TOTAL
            // =====================================================

            UpdateTotalPrice();

            UpdatePlaceOrderButton();


            // =====================================================
            // NON-SUBSCRIBED
            // =====================================================

            if (!IsSubscribed)
            {
                SaveNonSubscribedDelivery();
            }


            // =====================================================
            // UPDATE ADD ITEM / QUANTITY UI
            // =====================================================

            UpdateQuantityMode();
        }





        // =========================================================
        // MINUS BUTTON
        // =========================================================

        private void MinusButton_Clicked(
            object sender,
            EventArgs e)
        {
            CommitQuantityEdit();


            // =====================================================
            // PREVENT NEGATIVE QUANTITY
            // =====================================================

            if (quantity <= 0)
            {
                quantity = 0;

                UpdateQuantityMode();

                return;
            }


            // =====================================================
            // DECREASE QUANTITY
            // =====================================================

            quantity--;


            // =====================================================
            // UPDATE UI
            // =====================================================

            QuantityLabel.Text =
                quantity.ToString();

            QuantityEntry.Text =
                quantity.ToString();


            // =====================================================
            // UPDATE TOTAL
            // =====================================================

            UpdateTotalPrice();

            UpdatePlaceOrderButton();


            // =====================================================
            // NON-SUBSCRIBED
            // =====================================================

            if (!IsSubscribed)
            {
                if (quantity > 0)
                {
                    SaveNonSubscribedDelivery();
                }
                else
                {
                    RemoveNonSubscribedDelivery();
                }
            }


            // =====================================================
            // UPDATE ADD ITEM / QUANTITY UI
            // =====================================================

            UpdateQuantityMode();
        }


        // =========================================================
        // UPDATE TOTAL PRICE
        // =========================================================

        private void UpdateTotalPrice()
        {
            decimal total =
                productPrice * quantity;


            TotalPriceLabel.Text =
                $"₹{total:0}";
        }


        // =========================================================
        // UPDATE PLACE ORDER BUTTON
        // =========================================================

        private void UpdatePlaceOrderButton()
        {
            bool isValid =
                selectedDate != default &&
                quantity >= 0;


            PlaceOrderButton.IsEnabled =
                isValid;


            if (isValid)
            {
                PlaceOrderButton.BackgroundColor =
                    Colors.Black;

                PlaceOrderButton.TextColor =
                    Colors.White;
            }
            else
            {
                PlaceOrderButton.BackgroundColor =
                    Color.FromArgb("#E9E6E9");

                PlaceOrderButton.TextColor =
                    Color.FromArgb("#AAAAAA");
            }
        }

        // =========================================================
        // SAVE DATE-SPECIFIC OVERRIDE
        // =========================================================

        private async Task<bool> SaveOverrideAsync()
        {
            try
            {
                // =====================================================
                // STEP 1: CHECK DELIVERY DATE
                // =====================================================

                if (!DeliveryHelper.IsDeliveryDateEditable(selectedDate))
                {
                    await DisplayAlertAsync(
                        "Date Not Allowed",
                        "This delivery date can no longer be changed.",
                        "OK");

                    return false;
                }


                // =====================================================
                // STEP 2: GET CUSTOMER CREDENTIAL ID
                // =====================================================

                string credentialId =
                    Preferences.Get("CredentialId", string.Empty);

                if (string.IsNullOrWhiteSpace(credentialId))
                {
                    await DisplayAlertAsync(
                        "Error",
                        "Customer information not found.",
                        "OK");

                    return false;
                }


                // =====================================================
                // STEP 3: GET SUBSCRIPTION ID
                // =====================================================

                string findSubscriptionQuery = @"
            SELECT TOP 1
                S.SubscriptionId
            FROM dbo.Subscriptions S
            INNER JOIN dbo.Products P
                ON P.ProductId = S.ProductId
            WHERE S.CredentialId = @CredentialId
              AND P.ProductName = @ProductName
              AND S.Status <> 'Cancelled'
            ORDER BY S.CreatedDate DESC;
        ";

                Guid? subscriptionId =
                    await _connHelper.QuerySingleOrDefaultAsync<Guid?>(
                        findSubscriptionQuery,
                        new
                        {
                            CredentialId = credentialId,
                            ProductName = productName
                        });


                if (subscriptionId == null)
                {
                    await DisplayAlertAsync(
                        "Subscription Not Found",
                        $"Subscription not found for {productName}.",
                        "OK");

                    return false;
                }


                // =====================================================
                // STEP 4: INSERT OR UPDATE OVERRIDE
                // =====================================================

                string saveOverrideQuery = @"
            IF EXISTS
            (
                SELECT 1
                FROM dbo.Subscription_Overrides
                WHERE SubscriptionId = @SubscriptionId
                  AND OverrideDate = @OverrideDate
            )
            BEGIN
                UPDATE dbo.Subscription_Overrides
                SET
                    OverrideQuantity = @OverrideQuantity,
                    ModifiedDate = SYSDATETIME()
                WHERE SubscriptionId = @SubscriptionId
                  AND OverrideDate = @OverrideDate;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.Subscription_Overrides
                (
                    OverrideId,
                    SubscriptionId,
                    OverrideDate,
                    OverrideQuantity,
                    CreatedDate,
                    ModifiedDate
                )
                VALUES
                (
                    NEWID(),
                    @SubscriptionId,
                    @OverrideDate,
                    @OverrideQuantity,
                    SYSDATETIME(),
                    NULL
                );
            END;

            SELECT 1 AS Result;
        ";


                int result =
                    await _connHelper.QuerySingleOrDefaultAsync<int>(
                        saveOverrideQuery,
                        new
                        {
                            SubscriptionId = subscriptionId.Value,
                            OverrideDate = selectedDate.Date,
                            OverrideQuantity = quantity
                        });


                // =====================================================
                // STEP 5: CHECK SAVE RESULT
                // =====================================================

                if (result != 1)
                {
                    await DisplayAlertAsync(
                        "Save Failed",
                        "Override data could not be saved.",
                        "OK");

                    return false;
                }


                return true;
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync(
                    "Override Error",
                    ex.Message,
                    "OK");

                return false;
            }
        }

        // =========================================================
        // LOAD EXISTING DATE-SPECIFIC OVERRIDE
        // =========================================================


        // =========================================================
        // LOAD EFFECTIVE QUANTITY FOR SELECTED DATE
        // =========================================================


        // =========================================================
        // LOAD EXISTING QUANTITY
        // =========================================================

        private void LoadExistingOverride()
        {
            // =====================================================
            // NON-SUBSCRIBED PRODUCT
            // =====================================================

            if (!IsSubscribed)
            {
                quantity =
                    DeliveryHelper.GetExistingDeliveryQuantity(
                        productName,
                        selectedDate);

                UpdateQuantityUI();

                UpdateQuantityMode();

                return;
            }


            // =====================================================
            // SUBSCRIBED PRODUCT
            // =====================================================

            quantity =
                GetNormalSubscriptionQuantity();


            // =====================================================
            // CHECK OVERRIDE JSON
            // =====================================================

            if (string.IsNullOrWhiteSpace(
                App_Dummy_Prop.override_json))
            {
                UpdateQuantityUI();

                UpdateQuantityMode();

                return;
            }


            try
            {
                List<SubscriptionOverride> overrides =
                    JsonSerializer.Deserialize<
                        List<SubscriptionOverride>>(
                            App_Dummy_Prop.override_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            })
                    ?? new List<SubscriptionOverride>();


                string date =
                    selectedDate.ToString("yyyy-MM-dd");


                SubscriptionOverride? existing =
                    overrides.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.Date == date);


                if (existing != null)
                {
                    quantity =
                        Math.Max(
                            0,
                            existing.TotalQty);
                }


                UpdateQuantityUI();

                UpdateQuantityMode();
            }
            catch
            {
                UpdateQuantityUI();

                UpdateQuantityMode();
            }
        }

        private int GetNormalSubscriptionQuantity()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(
                    App_Dummy_Prop.subscribe_json))
                {
                    return 0;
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
                    return 0;
                }

                SubscriptionData? subscription =
                    subscriptions.FirstOrDefault(
                        x =>
                            string.Equals(
                                x.ProductName,
                                productName,
                                StringComparison.OrdinalIgnoreCase));

                if (subscription == null)
                {
                    return 0;
                }

                return Math.Max(
                    0,
                    subscription.subscribe);
            }
            catch
            {
                return 0;
            }
        }


        private void UpdateQuantityUI()
        {
            QuantityLabel.Text =
                quantity.ToString();

            QuantityEntry.Text =
                quantity.ToString();

            UpdateTotalPrice();

            UpdatePlaceOrderButton();
        }

        // =========================================================
        // QUANTITY TEXT CHANGED
        // =========================================================

        private void QuantityEntry_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            string text =
                e.NewTextValue ?? string.Empty;


            // =====================================================
            // EMPTY WHILE TYPING
            // =====================================================

            if (string.IsNullOrEmpty(text))
                return;


            // =====================================================
            // NUMBERS ONLY
            // =====================================================

            if (!text.All(
                c => c >= '0' && c <= '9'))
            {
                QuantityEntry.Text =
                    quantity.ToString();

                return;
            }


            // =====================================================
            // UPDATE QUANTITY
            // =====================================================

            if (int.TryParse(
                text,
                out int value))
            {
                if (value >= 0)
                {
                    quantity = value;

                    QuantityLabel.Text =
                        quantity.ToString();

                    UpdateTotalPrice();

                    UpdatePlaceOrderButton();
                }
            }
        }
        // =========================================================
        // PLACE ORDER
        // =========================================================


        private void SaveOverrideToJson()
        {
            List<SubscriptionOverride> overrides;

            // Load existing JSON
            if (string.IsNullOrWhiteSpace(App_Dummy_Prop.override_json))
            {
                overrides = new List<SubscriptionOverride>();
            }
            else
            {
                try
                {
                    overrides =
                        JsonSerializer.Deserialize<List<SubscriptionOverride>>(
                            App_Dummy_Prop.override_json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            })
                        ?? new List<SubscriptionOverride>();
                }
                catch
                {
                    overrides = new List<SubscriptionOverride>();
                }
            }

            // Selected date
            string date = selectedDate.ToString("yyyy-MM-dd");

            // Find existing product + date
            SubscriptionOverride? existing =
                overrides.FirstOrDefault(
                    x =>
                        string.Equals(
                            x.ProductName,
                            productName,
                            StringComparison.OrdinalIgnoreCase)
                        && x.Date == date);

            // Update or insert JSON record
            if (existing != null)
            {
                existing.TotalQty = quantity;
            }
            else
            {
                overrides.Add(
                    new SubscriptionOverride
                    {
                        Date = date,
                        ProductName = productName,
                        TotalQty = quantity
                    });
            }

            // Save JSON
            App_Dummy_Prop.override_json =
                JsonSerializer.Serialize(
                    overrides,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
        }
        private async void PlaceOrderButton_Clicked(
    object sender,
    EventArgs e)
        {
            try
            {
                if (selectedDate == default)
                {
                    await DisplayAlertAsync(
                        "Select Date",
                        "Please select a date.",
                        "OK");

                    return;
                }

                // =============================================
                // GET CUSTOMER ID
                // =============================================

                string credentialId =
                    Preferences.Get("CredentialId", string.Empty);

                if (string.IsNullOrWhiteSpace(credentialId))
                {
                    await DisplayAlertAsync(
                        "Error",
                        "Customer information not found.",
                        "OK");

                    return;
                }

                // =============================================
                // CHECK SUBSCRIPTION DIRECTLY IN SQL
                // =============================================

                string checkQuery = @"
            SELECT COUNT(1)
            FROM dbo.Subscriptions S
            INNER JOIN dbo.Products P
                ON P.ProductId = S.ProductId
            WHERE S.CredentialId = @CredentialId
              AND P.ProductName = @ProductName
              AND S.Status <> 'Cancelled';
        ";

                int subscriptionCount =
                    await _connHelper.QuerySingleOrDefaultAsync<int>(
                        checkQuery,
                        new
                        {
                            CredentialId = credentialId,
                            ProductName = productName
                        });

                // =============================================
                // SAVE OVERRIDE OR NON-SUBSCRIBED DELIVERY
                // =============================================

                if (subscriptionCount > 0)
                {
                    bool saved = await SaveOverrideAsync();

                    if (!saved)
                        return;
                }
                else
                {
                    SaveNonSubscribedDelivery();
                }

                // =============================================
                // ORDER DETAILS
                // =============================================

                decimal total = productPrice * quantity;

                string message =
                    $"Product: {productName}\n" +
                    $"Quantity: {quantity}\n" +
                    $"Date: {selectedDate:dd-MM-yyyy}\n" +
                    $"Total: ₹{total:0}";

                await DisplayAlertAsync(
                    "Order Details",
                    message,
                    "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync(
                    "Error",
                    ex.Message,
                    "OK");
            }
        }
    }

}