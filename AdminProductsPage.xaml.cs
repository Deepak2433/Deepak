using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages
{
    public partial class AdminProductsPage : ContentView
    {
        private readonly Conn_Helper _connHelper;

        // Event to request Add Product page
        public event EventHandler? AddProductRequested;

        public event Action<string>? EditProductRequested;  



        // Keep the complete SQL result for searching.
        private List<AdminProductRow> allProducts =
            new List<AdminProductRow>();

        public ObservableCollection<AdminProductRow> Products { get; set; }
            = new ObservableCollection<AdminProductRow>();

        public AdminProductsPage()
        {
            InitializeComponent();

            _connHelper = new Conn_Helper();

            BindingContext = this;
        }

        private void OnAddProductClicked(object sender, EventArgs e)
        {
            AddProductRequested?.Invoke(this, EventArgs.Empty);
        }

        // =====================================================
        // LOAD PRODUCTS FROM SQL SERVER
        // =====================================================

        public async Task LoadProductsAsync()
        {
            try
            {
                string query = @"
    SELECT
        p.ProductId,
        p.ProductName,

        ISNULL(pc.CategoryName, '') AS CategoryName,
        ISNULL(pu.UnitName, '') AS UnitName,

        ISNULL(p.ShelfLifeDays, 0) AS ShelfLifeDays,
        p.IsActive,

        ISNULL(p.Description, '') AS Description,
        ISNULL(p.Caption1, '') AS Caption1,
        ISNULL(p.Caption2, '') AS Caption2,

        -- MRP AND SELLING PRICE
        ISNULL(price.MRP, 0) AS MRP,
        ISNULL(price.Rate, 0) AS SP,

        -- PRODUCT IMAGE
        img.ImageData

    FROM dbo.Products AS p

    LEFT JOIN dbo.ProductCategories AS pc
        ON p.CategoryId = pc.CategoryId

    LEFT JOIN dbo.ProductUnits AS pu
        ON p.UnitId = pu.UnitId

    -- PRODUCT IMAGE
    OUTER APPLY
    (
        SELECT TOP 1
            aid.ImageData
        FROM dbo.Masters_Images AS mi
        INNER JOIN dbo.APP_ImageData AS aid
            ON aid.ImageId =
                TRY_CONVERT(uniqueidentifier, mi.ImageId)
        WHERE mi.Id = p.ProductId
        ORDER BY mi.IsPrimary DESC, mi.I_Id DESC
    ) AS img

    -- PRODUCT PRICING
    OUTER APPLY
    (
        SELECT TOP 1
            mer.MRP,
            mer.Rate
        FROM dbo.Masters_Effective_Rates AS mer
        WHERE mer.Id = p.ProductId
          AND mer.Unit_Id = p.UnitId
        ORDER BY mer.WEF DESC, mer.I_Id DESC
    ) AS price

    ORDER BY p.I_Id DESC";

                var result =
                    await _connHelper.QueryAsync<AdminProductRow>(query);

                allProducts = result.ToList();

                DisplayProducts(allProducts);
            }
            catch (Exception ex)
            {
                ProductCountLabel.Text = "Unable to load products";

                await Application.Current!.MainPage!.DisplayAlert(
                    "Products Loading Error",
                    ex.Message,
                    "OK");
            }
        }


        private async void OnDeleteProductClicked(object sender, EventArgs e)
        {
            if (sender is not Button button ||
                button.CommandParameter is not AdminProductRow product)
                return;

            Page? page = Application.Current?.Windows.FirstOrDefault()?.Page;

            if (page == null)
                return;

            // =========================================
            // CONFIRM PERMANENT DELETE
            // =========================================

            bool confirm = await page.DisplayAlertAsync(
                "Delete Product",
                $"Are you sure you want to permanently delete {product.ProductName} and its product details?",
                "Delete",
                "Cancel");

            if (!confirm)
                return;

            try
            {
                // =========================================
                // DELETE PRODUCT AND RELATED DETAILS
                // =========================================

                await _connHelper.ExecuteInTransactionAsync(
                    async (connection, transaction) =>
                    {
                        string deleteQuery = @"

                    -- STORE PRODUCT IMAGE IDS
                    DECLARE @ImageIds TABLE
                    (
                        ImageId UNIQUEIDENTIFIER PRIMARY KEY
                    );

                    INSERT INTO @ImageIds (ImageId)
                    SELECT DISTINCT
                        TRY_CONVERT(UNIQUEIDENTIFIER, mi.ImageId)
                    FROM dbo.Masters_Images mi
                    WHERE mi.Id = @ProductId
                      AND TRY_CONVERT(
                          UNIQUEIDENTIFIER, mi.ImageId
                      ) IS NOT NULL;


                    -- 1. DELETE PRODUCT PRICES
                    DELETE FROM dbo.Masters_Effective_Rates
                    WHERE Id = @ProductId;


                    -- 2. DELETE PRODUCT IMAGE LINKS
                    DELETE FROM dbo.Masters_Images
                    WHERE Id = @ProductId;


                    -- 3. DELETE IMAGE DETAILS
                    -- Only when no other record uses the image
                    DELETE d
                    FROM dbo.APP_ImageDetails d
                    INNER JOIN @ImageIds img
                        ON TRY_CONVERT(
                            UNIQUEIDENTIFIER, d.ImageId
                        ) = img.ImageId
                    WHERE NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.Masters_Images mi
                        WHERE TRY_CONVERT(
                            UNIQUEIDENTIFIER, mi.ImageId
                        ) = img.ImageId
                    );


                    -- 4. DELETE IMAGE BYTES
                    -- Only when no other record uses the image
                    DELETE aid
                    FROM dbo.APP_ImageData aid
                    INNER JOIN @ImageIds img
                        ON aid.ImageId = img.ImageId
                    WHERE NOT EXISTS
                    (
                        SELECT 1
                        FROM dbo.Masters_Images mi
                        WHERE TRY_CONVERT(
                            UNIQUEIDENTIFIER, mi.ImageId
                        ) = img.ImageId
                    );


                    -- 5. DELETE PRODUCT
                    DELETE FROM dbo.Products
                    WHERE ProductId = @ProductId;

                    IF @@ROWCOUNT = 0
                    BEGIN
                        THROW 50001, 'Product was not found.', 1;
                    END;
                ";

                        await connection.ExecuteAsync(
                            deleteQuery,
                            new
                            {
                                ProductId = product.ProductId
                            },
                            transaction);
                    });

                // =========================================
                // SUCCESS
                // =========================================

                await page.DisplayAlertAsync(
                    "Deleted",
                    "Product and its related product details were permanently deleted.",
                    "OK");

                // Refresh product list
                await LoadProductsAsync();
            }
            catch (Exception ex)
            {
                await page.DisplayAlertAsync(
                    "Delete Error",
                    ex.Message,
                    "OK");
            }
        }


        // =====================================================
        // DISPLAY PRODUCTS
        // =====================================================

        private void DisplayProducts(
            IEnumerable<AdminProductRow> productList)
        {
            Products.Clear();

            foreach (AdminProductRow product in productList)
            {
                Products.Add(product);
            }

            ProductCountLabel.Text =
                "Products Available: " + Products.Count;
        }

        // =====================================================
        // SEARCH PRODUCTS
        // =====================================================

        private void OnSearchTextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            string searchText =
                e.NewTextValue?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(searchText))
            {
                DisplayProducts(allProducts);
                return;
            }

            var filteredProducts = allProducts
                .Where(p =>
                    p.ProductName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    p.CategoryName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    p.UnitName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            DisplayProducts(filteredProducts);
        }

        // =====================================================
        // ADD PRODUCT
        // =====================================================

        private void OnEditProductClicked(object sender, EventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.CommandParameter is not AdminProductRow product)
                return;

            EditProductRequested?.Invoke(product.ProductId);
        }
        // =====================================================
        // DELETE PRODUCT
        // =====================================================



    }



    // =========================================================
    // PRODUCT MODEL
    // =========================================================

    public class AdminProductRow
    {
        public string ProductId { get; set; } = "";

        public byte[]? ImageData { get; set; }

        public ImageSource? ProductImage =>
            ImageData != null && ImageData.Length > 0
                ? ImageSource.FromStream(
                    () => new MemoryStream(ImageData))
                : null;
        public string ProductName { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public string UnitName { get; set; } = "";
        public int ShelfLifeDays { get; set; }
        public bool IsActive { get; set; }
        public string Description { get; set; } = "";
        public string Caption1 { get; set; } = "";
        public string Caption2 { get; set; } = "";

        public decimal MRP { get; set; }

        public decimal SP { get; set; }

        public string StatusText =>
            IsActive ? "Active" : "Inactive";

        public Color StatusColor =>
            IsActive ? Colors.Green : Colors.Red;

        public Color StatusBackgroundColor =>
            IsActive
                ? Color.FromArgb("#E8F5E9")
                : Color.FromArgb("#FDECEC");
    }
}
 