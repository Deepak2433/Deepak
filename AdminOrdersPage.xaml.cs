
using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages.OrderPages
{
    public partial class AdminOrdersPage : ContentView
    {
        private readonly Conn_Helper _connHelper = new Conn_Helper();

        private readonly List<OrderCardModel> _allOrders =
            new List<OrderCardModel>();

        public ObservableCollection<OrderCardModel> VisibleOrders { get; set; } =
            new ObservableCollection<OrderCardModel>();

        public Action<Guid>? ViewDetailsRequested;
        public Action<Guid>? EditOrderRequested;
        public Action? CreateOrderRequested;

        private int _currentPage = 1;
        private int _pageSize = 10;

        private bool _isLoading;

        private List<OrderCardModel> _filteredOrders =
            new List<OrderCardModel>();

        public AdminOrdersPage()
        {
            InitializeComponent();

            OrdersCollection.ItemsSource = VisibleOrders;

            StatusPicker.Items.Add("All Statuses");
            StatusPicker.Items.Add("Pending");
            StatusPicker.Items.Add("Accepted");
            StatusPicker.Items.Add("Rejected");
            StatusPicker.Items.Add("Cancelled");
            StatusPicker.SelectedIndex = 0;

            PageSizePicker.Items.Add("10 rows");
            PageSizePicker.Items.Add("15 rows");
            PageSizePicker.Items.Add("25 rows");
            PageSizePicker.Items.Add("50 rows");
            PageSizePicker.SelectedIndex = 0;

            FromDatePicker.Date = DateTime.Today.AddDays(-30);
            ToDatePicker.Date = DateTime.Today;

            Loaded += async (sender, args) =>
            {
                await LoadOrdersAsync();
            };
        }

        // --------------------------------------------------
        // LOAD ORDERS FROM DATABASE
        // --------------------------------------------------

        public async Task LoadOrdersAsync()
        {
            if (_isLoading)
                return;

            try
            {
                _isLoading = true;

                const string query = @"
                    WITH ItemDetails AS
                    (
                        SELECT
                            doi.OrderId,
                            p.ProductName,
                            doi.Quantity,
                            doi.DeliveryStatus,
                            rate.Rate

                        FROM dbo.Delivery_Order_Items doi

                        INNER JOIN dbo.Products p
                            ON p.ProductId = doi.ProductId

                        OUTER APPLY
                        (
                            SELECT TOP 1
                                mer.Rate
                            FROM dbo.Masters_Effective_Rates mer
                            WHERE mer.Id = p.ProductId
                              AND mer.Unit_Id = p.UnitId
                              AND mer.WEF <= CAST(GETDATE() AS date)
                            ORDER BY mer.WEF DESC
                        ) rate

                        WHERE doi.Quantity > 0
                          AND ISNULL(doi.DeliveryStatus, 'Pending') <> 'Skipped'
                    ),

                    ItemTotals AS
                    (
                        SELECT
                            OrderId,

                            COUNT(*) AS ProductCount,

                            SUM(
                                CASE
                                    WHEN Rate IS NOT NULL
                                    THEN Quantity * Rate
                                    ELSE 0
                                END
                            ) AS TotalAmount,

                            MAX(
                                CASE
                                    WHEN Rate IS NULL THEN 1
                                    ELSE 0
                                END
                            ) AS HasMissingRate,

                            STRING_AGG(
                                CONCAT(ProductName, ' × ', Quantity),
                                ', '
                            ) AS ProductSummary

                        FROM ItemDetails
                        GROUP BY OrderId
                    )

                    SELECT
                        o.OrderId,

                        CONCAT(
                            '#ORD-',
                            UPPER(LEFT(
                                REPLACE(CONVERT(varchar(36), o.OrderId), '-', ''),
                                8
                            ))
                        ) AS DisplayOrderId,

                        o.CredentialId,

                        COALESCE(
                            NULLIF(
                                LTRIM(RTRIM(
                                    CONCAT(
                                        ISNULL(profile.First_Name, ''),
                                        ' ',
                                        ISNULL(profile.Last_Name, '')
                                    )
                                )),
                                ''
                            ),
                            NULLIF(m.Name, ''),
                            'Customer'
                        ) AS DealerName,

                        o.CreatedDate AS OrderDate,

                        o.DeliveryDate,

                        o.OrderStatus,

                        ISNULL(t.ProductCount, 0) AS ProductCount,

                        ISNULL(t.TotalAmount, 0) AS TotalAmount,

                        ISNULL(t.HasMissingRate, 0) AS HasMissingRate,

                        ISNULL(t.ProductSummary, 'No active items') AS ProductSummary

                    FROM dbo.Delivery_Orders o

                    LEFT JOIN dbo.Masters m
                        ON m.Id = o.CredentialId

                    OUTER APPLY
                    (
                        SELECT TOP 1
                            mp.First_Name,
                            mp.Last_Name
                        FROM dbo.MasterProfileData mp
                        WHERE mp.Id = o.CredentialId
                    ) profile

                    LEFT JOIN ItemTotals t
                        ON t.OrderId = o.OrderId

                    ORDER BY
                        o.CreatedDate DESC;
                ";

                var result =
                    await _connHelper.QueryAsync<OrderCardModel>(query);

                _allOrders.Clear();

                foreach (var order in result)
                {
                    order.CredentialId ??= "";
                    order.DealerName ??= "Customer";
                    order.DisplayOrderId ??= "";
                    order.ProductSummary ??= "No active items";
                    order.OrderStatus ??= "Pending";

                    order.OrderDateText =
                        order.OrderDate.ToString("dd MMM yyyy, hh:mm tt");

                    order.DealerIdText =
                        "ID: " + order.CredentialId;

                    order.TotalAmountText =
                        order.HasMissingRate
                            ? "₹" + order.TotalAmount.ToString("N2") + " *"
                            : "₹" + order.TotalAmount.ToString("N2");

                    order.UpdateStatusAppearance();

                    order.CanCancel =
                        order.OrderStatus.Equals(
                            "Pending",
                            StringComparison.OrdinalIgnoreCase);

                    order.CanEdit =
                        order.OrderStatus.Equals(
                            "Pending",
                            StringComparison.OrdinalIgnoreCase) ||
                        order.OrderStatus.Equals(
                            "Accepted",
                            StringComparison.OrdinalIgnoreCase);

                    _allOrders.Add(order);
                }

                _currentPage = 1;

                ApplyFilters();
            }
            catch (Exception ex)
            {
                await DisplayMessageAsync(
                    "Orders Error",
                    ex.Message);
            }
            finally
            {
                _isLoading = false;
            }
        }

        // --------------------------------------------------
        // SEARCH
        // --------------------------------------------------

        private void OnSearchTextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            _currentPage = 1;
            ApplyFilters();
        }

        // --------------------------------------------------
        // STATUS FILTER
        // --------------------------------------------------

        private void OnStatusChanged(object sender, EventArgs e)
        {
            _currentPage = 1;
            ApplyFilters();
        }

        // --------------------------------------------------
        // DATE FILTER
        // --------------------------------------------------

        private void OnDateRangeChanged(object sender, DateChangedEventArgs e)
        {
            DateTime fromDate =
                (FromDatePicker.Date ?? DateTime.Today).Date;

            DateTime toDate =
                (ToDatePicker.Date ?? DateTime.Today).Date;

            if (fromDate > toDate)
            {
                ToDatePicker.Date = fromDate;
            }

            _currentPage = 1;
            ApplyFilters();
        }

        // --------------------------------------------------
        // APPLY ALL FILTERS
        // --------------------------------------------------

        private void ApplyFilters()
        {
            string searchText = SearchEntry.Text?.Trim() ?? "";

            string selectedStatus =
                StatusPicker.SelectedItem?.ToString() ?? "All Statuses";

            DateTime fromDate =
    (FromDatePicker.Date ?? DateTime.Today).Date;

            DateTime toDateExclusive =
                (ToDatePicker.Date ?? DateTime.Today).Date.AddDays(1);

            _filteredOrders = _allOrders.Where(order =>
            {
                bool matchesSearch =
                    string.IsNullOrWhiteSpace(searchText) ||

                    order.OrderId.ToString().Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase) ||

                    order.DisplayOrderId.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase) ||

                    order.DealerName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase) ||

                    order.CredentialId.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase);

                bool matchesStatus =
                    selectedStatus == "All Statuses" ||
                    order.OrderStatus.Equals(
                        selectedStatus,
                        StringComparison.OrdinalIgnoreCase);

                bool matchesDate =
                    order.OrderDate >= fromDate &&
                    order.OrderDate < toDateExclusive;

                return matchesSearch &&
                       matchesStatus &&
                       matchesDate;

            }).ToList();

            _currentPage = Math.Min(
                _currentPage,
                GetTotalPages());

            if (_currentPage < 1)
                _currentPage = 1;

            DisplayCurrentPage();
        }

        // --------------------------------------------------
        // PAGINATION
        // --------------------------------------------------

        private int GetTotalPages()
        {
            if (_filteredOrders.Count == 0)
                return 1;

            return (int)Math.Ceiling(
                (double)_filteredOrders.Count / _pageSize);
        }

        private void DisplayCurrentPage()
        {
            VisibleOrders.Clear();

            int startIndex = (_currentPage - 1) * _pageSize;

            var pageOrders = _filteredOrders
                .Skip(startIndex)
                .Take(_pageSize)
                .ToList();

            foreach (var order in pageOrders)
            {
                VisibleOrders.Add(order);
            }

            int total = _filteredOrders.Count;

            int showingFrom = total == 0 ? 0 : startIndex + 1;

            int showingTo = Math.Min(
                startIndex + _pageSize,
                total);

            PaginationInfoLabel.Text =
                $"Showing {showingFrom}-{showingTo} of {total}";

            OrdersCountLabel.Text =
                $"{total} orders";

            PreviousPageButton.IsEnabled =
                _currentPage > 1;

            NextPageButton.IsEnabled =
                _currentPage < GetTotalPages();

            PreviousPageButton.Opacity =
                PreviousPageButton.IsEnabled ? 1 : 0.4;

            NextPageButton.Opacity =
                NextPageButton.IsEnabled ? 1 : 0.4;
        }

        private void OnPreviousPageClicked(object sender, EventArgs e)
        {
            if (_currentPage > 1)
            {
                _currentPage--;
                DisplayCurrentPage();
            }
        }

        private void OnNextPageClicked(object sender, EventArgs e)
        {
            if (_currentPage < GetTotalPages())
            {
                _currentPage++;
                DisplayCurrentPage();
            }
        }

        private void OnPageSizeChanged(object sender, EventArgs e)
        {
            if (PageSizePicker.SelectedIndex < 0)
                return;

            int[] pageSizes = { 10, 15, 25, 50 };

            _pageSize = pageSizes[PageSizePicker.SelectedIndex];

            _currentPage = 1;

            DisplayCurrentPage();
        }

        // --------------------------------------------------
        // VIEW ORDER DETAILS
        // --------------------------------------------------

        private void OnViewDetailsClicked(object sender, EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (Guid.TryParse(
                button.CommandParameter?.ToString(),
                out Guid orderId))
            {
                ViewDetailsRequested?.Invoke(orderId);
            }
        }

        // --------------------------------------------------
        // EDIT ORDER
        // --------------------------------------------------

        private void OnEditOrderClicked(object sender, EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (Guid.TryParse(
                button.CommandParameter?.ToString(),
                out Guid orderId))
            {
                EditOrderRequested?.Invoke(orderId);
            }
        }

        // --------------------------------------------------
        // CANCEL ORDER
        // --------------------------------------------------

        private async void OnCancelOrderClicked(object sender, EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (!Guid.TryParse(
                button.CommandParameter?.ToString(),
                out Guid orderId))
                return;

            bool confirm = await Application.Current!.MainPage!.DisplayAlert(
                "Cancel Order",
                "Are you sure you want to cancel this order?",
                "Yes, Cancel",
                "No");

            if (!confirm)
                return;

            try
            {
                const string query = @"
                    UPDATE dbo.Delivery_Orders
                    SET
                        OrderStatus = 'Cancelled',
                        ModifiedDate = GETDATE()
                    WHERE OrderId = @OrderId
                      AND OrderStatus = 'Pending';
                ";

                int rows = await _connHelper.ExecuteAsync(
                    query,
                    new { OrderId = orderId });

                if (rows > 0)
                {
                    await DisplayMessageAsync(
                        "Success",
                        "Order cancelled successfully.");

                    await LoadOrdersAsync();
                }
                else
                {
                    await DisplayMessageAsync(
                        "Cannot Cancel",
                        "Only Pending orders can be cancelled. Refresh the list to see the latest status.");
                }
            }
            catch (Exception ex)
            {
                await DisplayMessageAsync(
                    "Cancel Error",
                    ex.Message);
            }
        }

        // --------------------------------------------------
        // CREATE NEW ORDER
        // --------------------------------------------------

        private void OnCreateOrderClicked(object sender, EventArgs e)
        {
            if (CreateOrderRequested == null)
            {
                _ = DisplayMessageAsync(
                    "Create Order",
                    "Connect this action to your order creation page in AdminDashboardPage.");

                return;
            }

            CreateOrderRequested.Invoke();
        }

        // --------------------------------------------------
        // EXPORT CSV
        // --------------------------------------------------

        private async void OnExportClicked(object sender, EventArgs e)
        {
            try
            {
                if (_filteredOrders.Count == 0)
                {
                    await DisplayMessageAsync(
                        "Export CSV",
                        "There are no orders to export.");

                    return;
                }

                StringBuilder csv = new StringBuilder();

                csv.AppendLine(
                    "Order ID,Customer,Credential ID,Order Date,Delivery Date,Status,Items,Total Amount");

                foreach (var order in _filteredOrders)
                {
                    csv.AppendLine(string.Join(",",
                        CsvValue(order.DisplayOrderId),
                        CsvValue(order.DealerName),
                        CsvValue(order.CredentialId),
                        CsvValue(order.OrderDate.ToString("dd-MM-yyyy hh:mm tt")),
                        CsvValue(order.DeliveryDate.ToString("dd-MM-yyyy")),
                        CsvValue(order.OrderStatus),
                        CsvValue(order.ProductCount.ToString()),
                        CsvValue(order.TotalAmount.ToString("0.00"))
                    ));
                }

                string fileName =
                    "FreshFarm_Orders_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss") +
                    ".csv";

                string filePath =
                    Path.Combine(FileSystem.CacheDirectory, fileName);

                await File.WriteAllTextAsync(
                    filePath,
                    csv.ToString(),
                    Encoding.UTF8);

                await Share.Default.RequestAsync(
                    new ShareFileRequest
                    {
                        Title = "Export FreshFarm Orders",
                        File = new ShareFile(filePath)
                    });
            }
            catch (Exception ex)
            {
                await DisplayMessageAsync(
                    "Export Error",
                    ex.Message);
            }
        }

        private string CsvValue(string? value)
        {
            value ??= "";

            return "\"" +
                   value.Replace("\"", "\"\"") +
                   "\"";
        }

        // --------------------------------------------------
        // DISPLAY MESSAGE
        // --------------------------------------------------

        private async Task DisplayMessageAsync(
            string title,
            string message)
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

    // ------------------------------------------------------
    // ORDER TABLE MODEL
    // ------------------------------------------------------

    public class OrderCardModel
    {
        public Guid OrderId { get; set; }

        public string DisplayOrderId { get; set; } = "";

        public string CredentialId { get; set; } = "";

        public string DealerName { get; set; } = "";

        public string DealerIdText { get; set; } = "";

        public DateTime OrderDate { get; set; }

        public DateTime DeliveryDate { get; set; }

        public string OrderDateText { get; set; } = "";

        public string OrderStatus { get; set; } = "Pending";

        public int ProductCount { get; set; }

        public decimal TotalAmount { get; set; }

        public bool HasMissingRate { get; set; }

        public string ProductSummary { get; set; } = "";

        public string TotalAmountText { get; set; } = "";

        public bool CanCancel { get; set; }

        public bool CanEdit { get; set; }

        public Color StatusBackground { get; set; } = Colors.LightGray;

        public Color StatusForeground { get; set; } = Colors.Black;

        public void UpdateStatusAppearance()
        {
            switch (OrderStatus.Trim().ToLowerInvariant())
            {
                case "pending":
                    StatusBackground = Color.FromArgb("#FFF3CD");
                    StatusForeground = Color.FromArgb("#856404");
                    break;

                case "accepted":
                    StatusBackground = Color.FromArgb("#D1E7DD");
                    StatusForeground = Color.FromArgb("#0F5132");
                    break;

                case "rejected":
                    StatusBackground = Color.FromArgb("#F8D7DA");
                    StatusForeground = Color.FromArgb("#842029");
                    break;

                case "cancelled":
                    StatusBackground = Color.FromArgb("#E2E3E5");
                    StatusForeground = Color.FromArgb("#41464B");
                    break;

                default:
                    StatusBackground = Color.FromArgb("#E2E3E5");
                    StatusForeground = Color.FromArgb("#41464B");
                    break;
            }
        }
    }
}
