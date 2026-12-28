using Dapper;
using FreshFarm.Database;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;

namespace MauiAppMVVMDEMO.AdminPages.OrderPages
{
    public partial class AdminOrderDetailsPage : ContentView
    {
        private readonly Conn_Helper _connHelper = new Conn_Helper();

        private Guid _orderId;
        private string _currentOrderStatus = "Pending";
        private DateTime _deliveryDate;

        private ObservableCollection<OrderDetailProductModel> _products = new();

        public Action? BackRequested;
        public Action<Guid>? EditRequested;

        public AdminOrderDetailsPage()
        {
            InitializeComponent();

            ProductsCollection.ItemsSource = _products;
        }

        // =====================================================
        // LOAD ORDER DETAILS
        // =====================================================

        public async Task LoadOrderAsync(Guid orderId)
        {
            try
            {
                _orderId = orderId;

                RefreshButton.IsEnabled = false;

                string headerQuery = @"
                    SELECT
                        o.OrderId,
                        o.CredentialId,
                        o.DeliveryDate,
                        o.CreatedDate,
                        o.OrderStatus,

                        COALESCE
                        (
                            NULLIF
                            (
                                LTRIM(RTRIM(
                                    CONCAT(
                                        profile.First_Name,
                                        ' ',
                                        profile.Last_Name
                                    )
                                )),
                                ''
                            ),
                            NULLIF(m.Name, ''),
                            'Customer'
                        ) AS DealerName,

                        ISNULL(profile.Mobile_Number, '') AS MobileNumber,
                        ISNULL(profile.Email_Address, '') AS EmailAddress,

                        COALESCE
                        (
                            NULLIF
                            (
                                LTRIM(RTRIM(
                                    CONCAT(
                                        ISNULL(address.DoorNo, ''),
                                        ' ',
                                        ISNULL(address.House_Name, ''),
                                        ' ',
                                        ISNULL(address.Street_Name, '')
                                    )
                                )),
                                ''
                            ),
                            'Address not available'
                        ) AS DeliveryAddress

                    FROM dbo.Delivery_Orders o

                    OUTER APPLY
                    (
                        SELECT TOP 1
                            mp.First_Name,
                            mp.Last_Name,
                            mp.Mobile_Number,
                            mp.Email_Address
                        FROM dbo.MasterProfileData mp
                        WHERE mp.id = o.CredentialId
                    ) profile

                    LEFT JOIN dbo.Masters m
                        ON m.Id = o.CredentialId

                    OUTER APPLY
                    (
                        SELECT TOP 1
                            ma.DoorNo,
                            ma.House_Name,
                            ma.Street_Name
                        FROM dbo.Masters_Address ma
                        WHERE ma.id = o.CredentialId
                    ) address

                    WHERE o.OrderId = @OrderId;";

                var header =
                    await _connHelper.QuerySingleOrDefaultAsync<OrderDetailHeaderModel>(
                        headerQuery,
                        new { OrderId = _orderId }
                    );

                if (header == null)
                {
                    await Application.Current.MainPage.DisplayAlert(
                        "Order Not Found",
                        "The selected order could not be found.",
                        "OK"
                    );

                    BackRequested?.Invoke();
                    return;
                }

                _currentOrderStatus = header.OrderStatus;
                _deliveryDate = header.DeliveryDate;

                DisplayHeader(header);

                await LoadProductsAsync();

                UpdateActionButtons(header.OrderStatus);
            }
            catch (Exception ex)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "Order Details Error",
                    ex.Message,
                    "OK"
                );
            }
            finally
            {
                RefreshButton.IsEnabled = true;
            }
        }

        // =====================================================
        // DISPLAY HEADER
        // =====================================================

        private void DisplayHeader(OrderDetailHeaderModel header)
        {
            string shortId = header.OrderId
                .ToString()
                .Substring(0, 8)
                .ToUpper();

            string displayId = "#" + shortId;

            OrderIdLabel.Text = displayId;

            OrderDateLabel.Text =
                "Created on " + header.CreatedDate.ToString("dd MMM yyyy");

            DealerNameLabel.Text = header.DealerName;

            DealerIdLabel.Text = header.CredentialId;

            PhoneLabel.Text =
                string.IsNullOrWhiteSpace(header.MobileNumber)
                    ? "Not available"
                    : header.MobileNumber;

            EmailLabel.Text =
                string.IsNullOrWhiteSpace(header.EmailAddress)
                    ? "Not available"
                    : header.EmailAddress;

            AddressLabel.Text = header.DeliveryAddress;

            InfoOrderNumberLabel.Text = displayId;

            InfoOrderDateLabel.Text =
                header.CreatedDate.ToString("dd MMM yyyy");

            InfoDeliveryDateLabel.Text =
                header.DeliveryDate.ToString("dd MMM yyyy");

            OrderStatusLabel.Text = header.OrderStatus;

            InfoOrderStatusLabel.Text = header.OrderStatus;

            SetOrderStatusStyle(header.OrderStatus);
        }

        // =====================================================
        // ORDER STATUS STYLE
        // =====================================================

        private void SetOrderStatusStyle(string status)
        {
            switch (status)
            {
                case "Pending":
                    OrderStatusBorder.BackgroundColor =
                        Color.FromArgb("#FFF2D8");

                    OrderStatusLabel.TextColor =
                        Color.FromArgb("#A66B00");

                    InfoOrderStatusLabel.TextColor =
                        Color.FromArgb("#A66B00");
                    break;

                case "Accepted":
                    OrderStatusBorder.BackgroundColor =
                        Color.FromArgb("#E5F1FF");

                    OrderStatusLabel.TextColor =
                        Color.FromArgb("#2874B8");

                    InfoOrderStatusLabel.TextColor =
                        Color.FromArgb("#2874B8");
                    break;

                case "Rejected":
                case "Cancelled":
                    OrderStatusBorder.BackgroundColor =
                        Color.FromArgb("#FCE8E8");

                    OrderStatusLabel.TextColor =
                        Color.FromArgb("#C0392B");

                    InfoOrderStatusLabel.TextColor =
                        Color.FromArgb("#C0392B");
                    break;

                default:
                    OrderStatusBorder.BackgroundColor =
                        Color.FromArgb("#E9F7EF");

                    OrderStatusLabel.TextColor =
                        Color.FromArgb("#198754");

                    InfoOrderStatusLabel.TextColor =
                        Color.FromArgb("#198754");
                    break;
            }
        }

        // =====================================================
        // LOAD ORDER PRODUCTS
        // =====================================================

        private async Task LoadProductsAsync()
        {
            string query = @"
                SELECT
                    doi.ProductId,
                    ISNULL(p.ProductName, 'Product') AS ProductName,
                    doi.Quantity,
                    doi.DeliveryStatus,
                    r.Rate

                FROM dbo.Delivery_Order_Items doi

                LEFT JOIN dbo.Products p
                    ON p.ProductId = doi.ProductId

                OUTER APPLY
                (
                    SELECT TOP 1
                        mer.Rate

                    FROM dbo.Masters_Effective_Rates mer

                    WHERE mer.Id = doi.ProductId
                      AND mer.WEF <= @DeliveryDate

                    ORDER BY
                        mer.WEF DESC,
                        mer.SNo DESC
                ) r

                WHERE doi.OrderId = @OrderId

                ORDER BY p.ProductName;";

            var result =
                await _connHelper.QueryAsync<OrderDetailProductModel>(
                    query,
                    new
                    {
                        OrderId = _orderId,
                        DeliveryDate = _deliveryDate.Date
                    }
                );

            _products.Clear();

            foreach (var product in result)
            {
                _products.Add(product);
            }

            ProductCountLabel.Text =
                _products.Count +
                (_products.Count == 1 ? " item" : " items");

            decimal total = _products
                .Where(x =>
                    x.Quantity > 0 &&
                    x.DeliveryStatus != "Skipped" &&
                    x.Rate.HasValue
                )
                .Sum(x => x.Quantity * x.Rate.Value);

            OrderTotalLabel.Text = "₹ " + total.ToString("N2");

            InfoDeliveryStatusLabel.Text = GetDeliveryStatus();
        }

        // =====================================================
        // DELIVERY STATUS
        // =====================================================

        private string GetDeliveryStatus()
        {
            var activeProducts = _products
                .Where(x => x.Quantity > 0)
                .ToList();

            if (!activeProducts.Any())
                return "No Delivery";

            if (activeProducts.All(x => x.DeliveryStatus == "Skipped"))
                return "Skipped";

            if (activeProducts.All(x =>
                x.DeliveryStatus == "Delivered" ||
                x.DeliveryStatus == "Skipped"))
            {
                return "Delivered";
            }

            if (activeProducts.Any(x => x.DeliveryStatus == "Delivered"))
                return "In Progress";

            return "Pending";
        }

        // =====================================================
        // BUTTON VISIBILITY
        // =====================================================

        private void UpdateActionButtons(string status)
        {
            bool isPending = status == "Pending";
            bool canEdit = status == "Pending" || status == "Accepted";

            AcceptOrderButton.IsVisible = isPending;
            RejectOrderButton.IsVisible = isPending;

            CancelOrderButton.IsVisible = canEdit;
            EditOrderButton.IsVisible = canEdit;
        }

        // =====================================================
        // ACCEPT ORDER
        // =====================================================

        private async void OnAcceptOrderClicked(
            object sender,
            EventArgs e)
        {
            await UpdateOrderStatusAsync(
                "Accepted",
                "Accept this order?"
            );
        }

        // =====================================================
        // REJECT ORDER
        // =====================================================

        private async void OnRejectOrderClicked(
            object sender,
            EventArgs e)
        {
            await UpdateOrderStatusAsync(
                "Rejected",
                "Are you sure you want to reject this order?"
            );
        }

        // =====================================================
        // CANCEL ORDER
        // =====================================================

        private async void OnCancelOrderClicked(
            object sender,
            EventArgs e)
        {
            await UpdateOrderStatusAsync(
                "Cancelled",
                "Are you sure you want to cancel this order?"
            );
        }

        // =====================================================
        // UPDATE ORDER STATUS
        // =====================================================

        private async Task UpdateOrderStatusAsync(
            string newStatus,
            string confirmationMessage)
        {
            bool confirm =
                await Application.Current.MainPage.DisplayAlert(
                    "Confirm",
                    confirmationMessage,
                    "Yes",
                    "No"
                );

            if (!confirm)
                return;

            try
            {
                SetActionButtonsEnabled(false);

                string query = @"
                    UPDATE dbo.Delivery_Orders

                    SET
                        OrderStatus = @OrderStatus,
                        ModifiedDate = SYSDATETIME()

                    WHERE OrderId = @OrderId
                      AND OrderStatus = @CurrentStatus;";

                int rows = await _connHelper.ExecuteAsync(
                    query,
                    new
                    {
                        OrderStatus = newStatus,
                        OrderId = _orderId,
                        CurrentStatus = _currentOrderStatus
                    }
                );

                if (rows > 0)
                {
                    await Application.Current.MainPage.DisplayAlert(
                        "Success",
                        "Order " + newStatus.ToLower() + " successfully.",
                        "OK"
                    );
                }
                else
                {
                    await Application.Current.MainPage.DisplayAlert(
                        "Order Updated",
                        "The order status has already changed. Loading the latest details.",
                        "OK"
                    );
                }

                await LoadOrderAsync(_orderId);
            }
            catch (Exception ex)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "Update Error",
                    ex.Message,
                    "OK"
                );
            }
            finally
            {
                SetActionButtonsEnabled(true);
            }
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            AcceptOrderButton.IsEnabled = enabled;
            RejectOrderButton.IsEnabled = enabled;
            CancelOrderButton.IsEnabled = enabled;
            EditOrderButton.IsEnabled = enabled;
        }

        // =====================================================
        // EDIT ORDER
        // =====================================================

        private void OnEditOrderClicked(
            object sender,
            EventArgs e)
        {
            EditRequested?.Invoke(_orderId);
        }

        // =====================================================
        // BACK TO ORDERS
        // =====================================================

        private void OnBackClicked(
            object sender,
            EventArgs e)
        {
            BackRequested?.Invoke();
        }

        // =====================================================
        // REFRESH
        // =====================================================

        private async void OnRefreshClicked(
            object sender,
            EventArgs e)
        {
            await LoadOrderAsync(_orderId);
        }
    }

    // =========================================================
    // ORDER HEADER MODEL
    // =========================================================

    public class OrderDetailHeaderModel
    {
        public Guid OrderId { get; set; }

        public string CredentialId { get; set; } = string.Empty;

        public string DealerName { get; set; } = "Customer";

        public string MobileNumber { get; set; } = string.Empty;

        public string EmailAddress { get; set; } = string.Empty;

        public string DeliveryAddress { get; set; } =
            "Address not available";

        public DateTime DeliveryDate { get; set; }

        public DateTime CreatedDate { get; set; }

        public string OrderStatus { get; set; } = "Pending";
    }

    // =========================================================
    // ORDER PRODUCT MODEL
    // =========================================================

    public class OrderDetailProductModel
    {
        public string ProductId { get; set; } = string.Empty;

        public string ProductName { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public string DeliveryStatus { get; set; } = "Pending";

        public decimal? Rate { get; set; }

        public string QuantityText =>
            Quantity.ToString();

        public string RateText =>
            Rate.HasValue
                ? "₹ " + Rate.Value.ToString("N2")
                : "Unavailable";

        public string AmountText =>
            Rate.HasValue && DeliveryStatus != "Skipped"
                ? "₹ " + (Quantity * Rate.Value).ToString("N2")
                : "—";
    }
}