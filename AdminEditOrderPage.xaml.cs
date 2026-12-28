
using Dapper;
using FreshFarm.Database;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages.OrderPages
{
    public partial class AdminEditOrderPage : ContentView
    {
        private readonly Conn_Helper _connHelper = new Conn_Helper();

        private Guid _orderId;

        private readonly ObservableCollection<EditOrderItemModel> _orderItems
            = new ObservableCollection<EditOrderItemModel>();

        private readonly ObservableCollection<EditProductChoiceModel> _availableProducts
            = new ObservableCollection<EditProductChoiceModel>();

        private bool _isLoading;

        public Func<Task>? BackRequested;

        public Func<Guid, Task>? SavedRequested;

        public AdminEditOrderPage()
        {
            InitializeComponent();

            OrderItemsCollection.ItemsSource = _orderItems;
            ProductPicker.ItemsSource = _availableProducts;

            UpdateTotal();
        }

        // ---------------------------------------------------------
        // LOAD ORDER
        // ---------------------------------------------------------

        public async Task LoadOrderAsync(Guid orderId)
        {
            _orderId = orderId;

            try
            {
                _isLoading = true;
                SetLoading(true);

                _orderItems.Clear();
                _availableProducts.Clear();

                string orderQuery = @"
                    SELECT
                        o.OrderId,
                        o.CredentialId,
                        o.DeliveryDate,
                        o.OrderStatus,
                        COALESCE(
                            NULLIF(
                                LTRIM(RTRIM(
                                    CONCAT(
                                        ISNULL(mp.First_Name, ''),
                                        ' ',
                                        ISNULL(mp.Last_Name, '')
                                    )
                                )),
                                ''
                            ),
                            m.Name,
                            'Customer'
                        ) AS CustomerName
                    FROM dbo.Delivery_Orders o
                    OUTER APPLY
                    (
                        SELECT TOP 1
                            First_Name,
                            Last_Name
                        FROM dbo.MasterProfileData
                        WHERE id = o.CredentialId
                    ) mp
                    LEFT JOIN dbo.Masters m
                        ON m.Id = o.CredentialId
                    WHERE o.OrderId = @OrderId;";

                var order = await _connHelper.QuerySingleOrDefaultAsync<EditOrderHeaderModel>(
                    orderQuery,
                    new { OrderId = _orderId });

                if (order == null)
                {
                    await ShowMessageAsync("Order", "Order not found.");
                    return;
                }

                if (order.OrderStatus != "Pending" &&
                    order.OrderStatus != "Accepted")
                {
                    await ShowMessageAsync(
                        "Cannot Edit",
                        "Only Pending or Accepted orders can be edited.");

                    return;
                }

                OrderNumberLabel.Text = $"Order #{order.OrderId}";
                DeliveryDateLabel.Text = order.DeliveryDate.ToString("dd MMM yyyy");
                OrderStatusLabel.Text = order.OrderStatus;
                CustomerNameLabel.Text = order.CustomerName;

                await LoadOrderItemsAsync();
                await LoadAvailableProductsAsync();

                UpdateTotal();
            }
            catch (Exception ex)
            {
                await ShowMessageAsync("Error", ex.Message);
            }
            finally
            {
                _isLoading = false;
                SetLoading(false);
            }
        }

        // ---------------------------------------------------------
        // LOAD EXISTING ORDER ITEMS
        // ---------------------------------------------------------

        private async Task LoadOrderItemsAsync()
        {
            string query = @"
                SELECT
                    doi.DeliveryId,
                    doi.ProductId,
                    doi.SubscriptionId,
                    p.ProductName,
                    doi.Quantity,
                    doi.DeliveryStatus,
                    ISNULL(rate.Rate, 0) AS Rate
                FROM dbo.Delivery_Order_Items doi
                INNER JOIN dbo.Products p
                    ON p.ProductId = doi.ProductId
                OUTER APPLY
                (
                    SELECT TOP 1
                        mer.Rate
                    FROM dbo.Masters_Effective_Rates mer
                    WHERE mer.Id = doi.ProductId
                      AND mer.WEF <= CAST(GETDATE() AS date)
                    ORDER BY mer.WEF DESC, mer.SNo DESC
                ) rate
                WHERE doi.OrderId = @OrderId
                ORDER BY p.ProductName;";

            var items = await _connHelper.QueryAsync<EditOrderItemModel>(
                query,
                new { OrderId = _orderId });

            foreach (var item in items)
            {
                item.IsNew = false;
                _orderItems.Add(item);
            }

            UpdateTotal();
        }

        // ---------------------------------------------------------
        // LOAD ACTIVE PRODUCTS FOR ADDING
        // ---------------------------------------------------------

        private async Task LoadAvailableProductsAsync()
        {
            string query = @"
                SELECT
                    p.ProductId,
                    p.ProductName,
                    ISNULL(rate.Rate, 0) AS Rate
                FROM dbo.Products p
                OUTER APPLY
                (
                    SELECT TOP 1
                        mer.Rate
                    FROM dbo.Masters_Effective_Rates mer
                    WHERE mer.Id = p.ProductId
                      AND mer.WEF <= CAST(GETDATE() AS date)
                    ORDER BY mer.WEF DESC, mer.SNo DESC
                ) rate
                WHERE p.IsActive = 1
                ORDER BY p.ProductName;";

            var products = await _connHelper.QueryAsync<EditProductChoiceModel>(query);

            foreach (var product in products)
            {
                _availableProducts.Add(product);
            }
        }

        // ---------------------------------------------------------
        // ADD PRODUCT
        // ---------------------------------------------------------

        private async void OnAddProductClicked(object sender, EventArgs e)
        {
            if (ProductPicker.SelectedItem is not EditProductChoiceModel selectedProduct)
            {
                await ShowMessageAsync("Product", "Please select a product.");
                return;
            }

            if (!int.TryParse(NewQuantityEntry.Text, out int quantity) || quantity <= 0)
            {
                await ShowMessageAsync("Quantity", "Enter a quantity greater than zero.");
                return;
            }

            if (selectedProduct.Rate <= 0)
            {
                await ShowMessageAsync(
                    "Rate Missing",
                    "This product does not have a valid selling rate.");

                return;
            }

            bool alreadyExists = _orderItems.Any(
                x => x.ProductId == selectedProduct.ProductId);

            if (alreadyExists)
            {
                await ShowMessageAsync(
                    "Product Exists",
                    "This product is already in the order. Change its existing quantity instead.");

                return;
            }

            var newItem = new EditOrderItemModel
            {
                DeliveryId = Guid.Empty,
                ProductId = selectedProduct.ProductId,
                ProductName = selectedProduct.ProductName,
                SubscriptionId = null,
                Quantity = quantity,
                DeliveryStatus = "Pending",
                Rate = selectedProduct.Rate,
                IsNew = true
            };

            _orderItems.Add(newItem);

            ProductPicker.SelectedItem = null;
            NewQuantityEntry.Text = "1";

            UpdateTotal();
        }

        // ---------------------------------------------------------
        // CHANGE QUANTITY
        // ---------------------------------------------------------

        private void OnQuantityChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoading)
                return;

            if (sender is Entry entry &&
                entry.BindingContext is EditOrderItemModel item)
            {
                if (int.TryParse(e.NewTextValue, out int quantity) && quantity >= 0)
                {
                    item.Quantity = quantity;
                    UpdateTotal();
                }
            }
        }

        // ---------------------------------------------------------
        // REMOVE PRODUCT
        // ---------------------------------------------------------

        private async void OnRemoveItemClicked(object sender, EventArgs e)
        {
            if (sender is not Button button ||
                button.BindingContext is not EditOrderItemModel item)
                return;

            bool confirm = await Application.Current!.MainPage!.DisplayAlert(
                "Remove Product",
                $"Remove {item.ProductName} from this order?",
                "Remove",
                "Keep");

            if (!confirm)
                return;

            _orderItems.Remove(item);
            UpdateTotal();
        }

        // ---------------------------------------------------------
        // UPDATE TOTAL
        // ---------------------------------------------------------

        private void UpdateTotal()
        {
            decimal total = _orderItems
                .Where(x => x.Quantity > 0 &&
                            x.DeliveryStatus != "Skipped")
                .Sum(x => x.Quantity * x.Rate);

            TotalAmountLabel.Text = $"₹{total:N2}";
            ItemCountLabel.Text = $"{_orderItems.Count} Items";
        }

        // ---------------------------------------------------------
        // SAVE ALL CHANGES IN ONE DATABASE TRANSACTION
        // ---------------------------------------------------------

        private async void OnSaveClicked(object sender, EventArgs e)
        {
            if (_orderId == Guid.Empty)
                return;

            if (_orderItems.Any(x => x.Quantity < 0))
            {
                await ShowMessageAsync("Quantity", "Quantity cannot be negative.");
                return;
            }

            if (_orderItems.Any(x => x.Rate <= 0 && x.Quantity > 0))
            {
                await ShowMessageAsync(
                    "Rate Missing",
                    "One or more products have no valid selling rate.");

                return;
            }

            try
            {
                SaveButton.IsEnabled = false;
                SetLoading(true);

                await _connHelper.ExecuteInTransactionAsync(
                    async (SqlConnection connection, SqlTransaction transaction) =>
                    {
                        // Check order status again before saving.
                        string? currentStatus = await connection.ExecuteScalarAsync<string>(
                            @"
                            SELECT OrderStatus
                            FROM dbo.Delivery_Orders
                            WHERE OrderId = @OrderId;",
                            new { OrderId = _orderId },
                            transaction);

                        if (currentStatus != "Pending" &&
                            currentStatus != "Accepted")
                        {
                            throw new InvalidOperationException(
                                "This order can no longer be edited.");
                        }

                        // Read current database item IDs.
                        var databaseItems = (await connection.QueryAsync<Guid>(
                            @"
                            SELECT DeliveryId
                            FROM dbo.Delivery_Order_Items
                            WHERE OrderId = @OrderId;",
                            new { OrderId = _orderId },
                            transaction)).ToHashSet();

                        var screenExistingIds = _orderItems
                            .Where(x => !x.IsNew)
                            .Select(x => x.DeliveryId)
                            .ToHashSet();

                        // Delete items removed from the screen.
                        var removedIds = databaseItems
                            .Where(id => !screenExistingIds.Contains(id))
                            .ToList();

                        foreach (Guid deliveryId in removedIds)
                        {
                            await connection.ExecuteAsync(
                                @"
                                DELETE FROM dbo.Delivery_Order_Items
                                WHERE DeliveryId = @DeliveryId
                                  AND OrderId = @OrderId;",
                                new
                                {
                                    DeliveryId = deliveryId,
                                    OrderId = _orderId
                                },
                                transaction);
                        }

                        // Update existing items.
                        foreach (var item in _orderItems.Where(x => !x.IsNew))
                        {
                            if (!databaseItems.Contains(item.DeliveryId))
                            {
                                throw new InvalidOperationException(
                                    "An order item was changed or removed by another user. Refresh the order and try again.");
                            }

                            await connection.ExecuteAsync(
                                @"
                                UPDATE dbo.Delivery_Order_Items
                                SET
                                    Quantity = @Quantity,
                                    ModifiedDate = SYSDATETIME()
                                WHERE DeliveryId = @DeliveryId
                                  AND OrderId = @OrderId;",
                                new
                                {
                                    item.Quantity,
                                    item.DeliveryId,
                                    OrderId = _orderId
                                },
                                transaction);
                        }

                        // Insert newly added products.
                        foreach (var item in _orderItems.Where(x => x.IsNew))
                        {
                            await connection.ExecuteAsync(
                                @"
                                INSERT INTO dbo.Delivery_Order_Items
                                (
                                    OrderId,
                                    SubscriptionId,
                                    ProductId,
                                    Quantity,
                                    DeliveryStatus,
                                    CreatedDate
                                )
                                VALUES
                                (
                                    @OrderId,
                                    NULL,
                                    @ProductId,
                                    @Quantity,
                                    'Pending',
                                    SYSDATETIME()
                                );",
                                new
                                {
                                    OrderId = _orderId,
                                    item.ProductId,
                                    item.Quantity
                                },
                                transaction);
                        }

                        // Update order modified date.
                        await connection.ExecuteAsync(
                            @"
                            UPDATE dbo.Delivery_Orders
                            SET ModifiedDate = SYSDATETIME()
                            WHERE OrderId = @OrderId;",
                            new { OrderId = _orderId },
                            transaction);
                    });

                await ShowMessageAsync("Success", "Order updated successfully.");

                if (SavedRequested != null)
                    await SavedRequested.Invoke(_orderId);
            }
            catch (Exception ex)
            {
                await ShowMessageAsync("Save Failed", ex.Message);
            }
            finally
            {
                SaveButton.IsEnabled = true;
                SetLoading(false);
            }
        }

        // ---------------------------------------------------------
        // BACK / DISCARD
        // ---------------------------------------------------------

        private async void OnBackClicked(object sender, EventArgs e)
        {
            if (BackRequested != null)
                await BackRequested.Invoke();
        }

        private async void OnRefreshClicked(object sender, EventArgs e)
        {
            await LoadOrderAsync(_orderId);
        }

        // ---------------------------------------------------------
        // COMMON HELPERS
        // ---------------------------------------------------------

        private void SetLoading(bool isLoading)
        {
            LoadingIndicator.IsVisible = isLoading;
            LoadingIndicator.IsRunning = isLoading;
        }

        private async Task ShowMessageAsync(string title, string message)
        {
            if (Application.Current?.MainPage != null)
            {
                await Application.Current.MainPage.DisplayAlert(
                    title,
                    message,
                    "OK");
            }
        }
    }

    // =============================================================
    // ORDER HEADER MODEL
    // =============================================================

    public class EditOrderHeaderModel
    {
        public Guid OrderId { get; set; }
        public string CredentialId { get; set; } = "";
        public DateTime DeliveryDate { get; set; }
        public string OrderStatus { get; set; } = "";
        public string CustomerName { get; set; } = "";
    }

    // =============================================================
    // EXISTING / NEW ORDER ITEM MODEL
    // =============================================================

    public class EditOrderItemModel : INotifyPropertyChanged
    {
        private int _quantity;

        public Guid DeliveryId { get; set; }

        public string ProductId { get; set; } = "";

        public string ProductName { get; set; } = "";

        public Guid? SubscriptionId { get; set; }

        public string DeliveryStatus { get; set; } = "Pending";

        public decimal Rate { get; set; }

        public bool IsNew { get; set; }

        public int Quantity
        {
            get => _quantity;
            set
            {
                if (_quantity != value)
                {
                    _quantity = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(AmountText));
                }
            }
        }

        public string RateText => $"Rate: ₹{Rate:N2}";

        public string AmountText => $"₹{Quantity * Rate:N2}";

        public string ItemTypeText =>
            IsNew
                ? "New product · Pending delivery"
                : SubscriptionId.HasValue
                    ? "Subscription item"
                    : "One-time order item";

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }

    // =============================================================
    // AVAILABLE PRODUCT MODEL
    // =============================================================

    public class EditProductChoiceModel
    {
        public string ProductId { get; set; } = "";
        public string ProductName { get; set; } = "";
        public decimal Rate { get; set; }
    }
}
