
using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages
{
    public partial class AddProductPage : ContentView
    {
        private readonly Conn_Helper _connHelper = new Conn_Helper();


        
        private byte[]? _imageData;
        private string _imageFileName = "";
        private string _imageType = "";

        public event EventHandler? CancelRequested;
        public event EventHandler? ProductSaved;

        public AddProductPage()
        {
            InitializeComponent();

            LoadCategoriesAsync();
            LoadUnitsAsync();
        }
       


        // =========================================
        // LOAD PRODUCT CATEGORIES
        // =========================================

        private async void LoadCategoriesAsync()
        {
            try
            {
                string query = @"
                    SELECT
                        CategoryId,
                        CategoryName
                    FROM dbo.ProductCategories
                    WHERE IsActive = 1
                    ORDER BY CategoryName";

                var categories =
                    await _connHelper.QueryAsync<AdminProductCategory>(query);

                CategoryPicker.ItemsSource =
                    new List<AdminProductCategory>(categories);
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
    "Validation",
    "Enter product name.");
            }
        }


        // =========================================
        // SHOW ALERT
        // =========================================

        private async Task ShowAlertAsync(string title, string message)
        {
            Page? page = Application.Current?.Windows[0].Page;

            if (page != null)
            {
                await page.DisplayAlertAsync(title, message, "OK");
            }
        }
        // =========================================
        // SHOW ALERT
        // =========================================


        // =========================================
        // LOAD PRODUCT UNITS
        // =========================================

        private async void LoadUnitsAsync()
        {
            try
            {
                string query = @"
                    SELECT
                        UnitId,
                        UnitName
                    FROM dbo.ProductUnits
                    ORDER BY UnitName";

                var units =
                    await _connHelper.QueryAsync<AdminProductUnit>(query);

                UnitPicker.ItemsSource =
                    new List<AdminProductUnit>(units);
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
    "Validation",
    "Enter product name.");
            }
        }

        // =========================================
        // SELECT PRODUCT IMAGE
        // =========================================

        private async void OnSelectImageClicked(
            object sender, EventArgs e)
        {
            try
            {
                var file = await FilePicker.Default.PickAsync(
                    new PickOptions
                    {
                        PickerTitle = "Select Product Image",
                        FileTypes = FilePickerFileType.Images
                    });

                if (file == null)
                    return;

                using Stream stream = await file.OpenReadAsync();
                using MemoryStream memoryStream = new MemoryStream();

                await stream.CopyToAsync(memoryStream);

                _imageData = memoryStream.ToArray();
                _imageFileName = file.FileName;
                _imageType = file.ContentType ?? "image/jpeg";

                ProductImagePreview.Source =
                    ImageSource.FromStream(
                        () => new MemoryStream(_imageData));

            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
    "Validation",
    "Enter product name.");
            }
        }

        // =========================================
        // SAVE PRODUCT
        // =========================================


        private async void OnSaveProductClicked(
            object sender, EventArgs e)
        {
            // =========================================
            // VALIDATE PRODUCT NAME
            // =========================================

            if (string.IsNullOrWhiteSpace(ProductNameEntry.Text))
            {
                await ShowAlertAsync(
                    "Validation",
                    "Enter product name.");
                return;
            }

            // =========================================
            // VALIDATE CATEGORY
            // =========================================

            if (CategoryPicker.SelectedItem == null)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Select product category.");
                return;
            }

            // =========================================
            // VALIDATE UNIT
            // =========================================

            if (UnitPicker.SelectedItem == null)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Select product unit.");
                return;
            }

            // =========================================
            // VALIDATE SHELF LIFE
            // =========================================

            int? shelfLife = null;

            if (!string.IsNullOrWhiteSpace(ShelfLifeEntry.Text))
            {
                if (!int.TryParse(ShelfLifeEntry.Text, out int days)
                    || days < 0)
                {
                    await ShowAlertAsync(
                        "Validation",
                        "Enter a valid shelf life.");
                    return;
                }

                shelfLife = days;
            }

            // =========================================
            // VALIDATE MRP
            // =========================================

            if (!decimal.TryParse(MRPEntry.Text, out decimal mrp)
                || mrp <= 0)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Enter a valid MRP.");
                return;
            }

            // =========================================
            // VALIDATE SELLING PRICE
            // =========================================

            if (!decimal.TryParse(SPEntry.Text, out decimal sellingPrice)
                || sellingPrice <= 0)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Enter a valid Selling Price.");
                return;
            }

            if (sellingPrice > mrp)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Selling Price cannot be greater than MRP.");
                return;
            }

            // =========================================
            // CALCULATE DISCOUNT
            // =========================================

            decimal discount = mrp - sellingPrice;

            decimal discountPercentage =
                Math.Round((discount / mrp) * 100m, 2);

            // Following your existing Min_Rate pattern:
            // Min_Rate = Rate - 1
            decimal minRate = sellingPrice - 1m;

            // =========================================
            // GET SELECTED CATEGORY AND UNIT
            // =========================================

            var category =
                (AdminProductCategory)CategoryPicker.SelectedItem;

            var unit =
                (AdminProductUnit)UnitPicker.SelectedItem;

            // =========================================
            // GENERATE PRODUCT AND IMAGE IDs
            // =========================================

            string productId = Guid.NewGuid().ToString();

            string priceListId = Guid.NewGuid().ToString();

            Guid? imageId = _imageData == null
                ? null
                : Guid.NewGuid();

            byte[]? selectedImageData = _imageData;

            SaveProductButton.IsEnabled = false;

            try
            {
                await _connHelper.ExecuteInTransactionAsync(
                    async (connection, transaction) =>
                    {
                        // =========================================
                        // 1. INSERT PRODUCT
                        // =========================================

                        string productQuery = @"
                    INSERT INTO dbo.Products
                    (
                        ProductId,
                        ProductName,
                        CategoryId,
                        UnitId,
                        ShelfLifeDays,
                        Caption1,
                        Caption2,
                        IsActive,
                        Description
                    )
                    VALUES
                    (
                        @ProductId,
                        @ProductName,
                        @CategoryId,
                        @UnitId,
                        @ShelfLifeDays,
                        @Caption1,
                        @Caption2,
                        @IsActive,
                        @Description
                    )";

                        await connection.ExecuteAsync(
                            productQuery,
                            new
                            {
                                ProductId = productId,
                                ProductName = ProductNameEntry.Text.Trim(),
                                CategoryId = category.CategoryId,
                                UnitId = unit.UnitId,
                                ShelfLifeDays = shelfLife,
                                Caption1 = Caption1Entry.Text,
                                Caption2 = Caption2Entry.Text,
                                IsActive = IsActiveSwitch.IsToggled,
                                Description = DescriptionEditor.Text
                            },
                            transaction);


                        // =========================================
                        // 2. INSERT MRP AND SELLING PRICE
                        // =========================================

                        int priceSNo =
                            await connection.ExecuteScalarAsync<int>(
                                @"
                        SELECT ISNULL(MAX(SNo), 0) + 1
                        FROM dbo.Masters_Effective_Rates
                        WITH (UPDLOCK, HOLDLOCK)",
                                transaction: transaction);

                        string priceQuery = @"
                    INSERT INTO dbo.Masters_Effective_Rates
                    (
                        Id,
                        SNo,
                        PriceList_Id,
                        Unit_Id,
                        WEF,
                        Rate,
                        MRP,
                        Disc_Pct,
                        Disc,
                        Min_Rate
                    )
                    VALUES
                    (
                        @Id,
                        @SNo,
                        @PriceList_Id,
                        @Unit_Id,
                        @WEF,
                        @Rate,
                        @MRP,
                        @Disc_Pct,
                        @Disc,
                        @Min_Rate
                    )";

                        await connection.ExecuteAsync(
                            priceQuery,
                            new
                            {
                                Id = productId,
                                SNo = priceSNo,
                                PriceList_Id = priceListId,
                                Unit_Id = unit.UnitId,
                                WEF = DateTime.Today,
                                Rate = sellingPrice,
                                MRP = mrp,
                                Disc_Pct = discountPercentage,
                                Disc = discount,
                                Min_Rate = minRate
                            },
                            transaction);


                        // =========================================
                        // 3. SAVE IMAGE ONLY WHEN SELECTED
                        // =========================================

                        if (selectedImageData != null && imageId.HasValue)
                        {
                            // -------------------------------------
                            // APP_ImageData
                            // -------------------------------------

                            string imageDataQuery = @"
                        INSERT INTO dbo.APP_ImageData
                        (
                            ImageId,
                            ImageData
                        )
                        VALUES
                        (
                            @ImageId,
                            @ImageData
                        )";

                            await connection.ExecuteAsync(
                                imageDataQuery,
                                new
                                {
                                    ImageId = imageId.Value,
                                    ImageData = selectedImageData
                                },
                                transaction);


                            // -------------------------------------
                            // APP_ImageDetails
                            // -------------------------------------

                            string imageDetailsQuery = @"
                        INSERT INTO dbo.APP_ImageDetails
                        (
                            ImageId,
                            FileName,
                            ImageType,
                            ImageSize,
                            IsTemporary,
                            UploadStatus,
                            CreatedDate
                        )
                        VALUES
                        (
                            @ImageId,
                            @FileName,
                            @ImageType,
                            @ImageSize,
                            0,
                            @UploadStatus,
                            SYSDATETIME()
                        )";

                            await connection.ExecuteAsync(
                                imageDetailsQuery,
                                new
                                {
                                    ImageId = imageId.Value.ToString(),
                                    FileName = _imageFileName,
                                    ImageType = _imageType,
                                    ImageSize = (long)selectedImageData.Length,
                                    UploadStatus = "Completed"
                                },
                                transaction);


                            // -------------------------------------
                            // Masters_Images
                            // -------------------------------------

                            string mastersImagesQuery = @"
                        INSERT INTO dbo.Masters_Images
                        (
                            Id,
                            SNo,
                            ImageId,
                            IsPrimary
                        )
                        VALUES
                        (
                            @ProductId,
                            1,
                            @ImageId,
                            1
                        )";

                            await connection.ExecuteAsync(
                                mastersImagesQuery,
                                new
                                {
                                    ProductId = productId,
                                    ImageId = imageId.Value.ToString()
                                },
                                transaction);
                        }
                    });

                // =========================================
                // SUCCESS
                // =========================================

                await ShowAlertAsync(
                    "Success",
                    "Product added successfully.");

                ProductSaved?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Save Error",
                    ex.Message);
            }
            finally
            {
                SaveProductButton.IsEnabled = true;
            }
        }

        // =========================================
        // CANCEL
        // =========================================

        private void OnCancelClicked(object sender, EventArgs e)
        {
            CancelRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    // =============================================
    // CATEGORY MODEL
    // =============================================

    public class AdminProductCategory
    {
        public string CategoryId { get; set; } = "";
        public string CategoryName { get; set; } = "";
    }

    // =============================================
    // UNIT MODEL
    // =============================================

    public class AdminProductUnit
    {
        public string UnitId { get; set; } = "";
        public string UnitName { get; set; } = "";
    }
}
