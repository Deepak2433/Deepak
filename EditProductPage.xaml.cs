using Dapper;
using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MauiAppMVVMDEMO.AdminPages
{
    public partial class EditProductPage : ContentView
    {
        private readonly Conn_Helper _connHelper = new Conn_Helper();

        private string _productId = "";

        private byte[]? _imageData;
        private string _imageFileName = "";
        private string _imageType = "";

        public event EventHandler? CancelRequested;
        public event EventHandler? ProductUpdated;

        public EditProductPage()
        {
            InitializeComponent();
        }

        // =========================================
        // LOAD PRODUCT FOR EDITING
        // =========================================

        public async Task LoadProductAsync(string productId)
        {
            try
            {
                _productId = productId;

                // LOAD CATEGORIES

                string categoryQuery = @"
                    SELECT CategoryId, CategoryName
                    FROM dbo.ProductCategories
                    WHERE IsActive = 1
                    ORDER BY CategoryName";

                var categories =
                    await _connHelper.QueryAsync<AdminProductCategory>(
                        categoryQuery);

                CategoryPicker.ItemsSource =
                    new List<AdminProductCategory>(categories);


                // LOAD UNITS

                string unitQuery = @"
                    SELECT UnitId, UnitName
                    FROM dbo.ProductUnits
                    ORDER BY UnitName";

                var units =
                    await _connHelper.QueryAsync<AdminProductUnit>(
                        unitQuery);

                UnitPicker.ItemsSource =
                    new List<AdminProductUnit>(units);


                // LOAD PRODUCT DETAILS

                string productQuery = @"
                    SELECT
                        p.ProductId,
                        p.ProductName,
                        p.CategoryId,
                        p.UnitId,
                        p.ShelfLifeDays,
                        p.Caption1,
                        p.Caption2,
                        p.IsActive,
                        p.Description,

                        ISNULL(price.MRP, 0) AS MRP,
                        ISNULL(price.Rate, 0) AS SP,

                        img.ImageData

                    FROM dbo.Products p

                    OUTER APPLY
                    (
                        SELECT TOP 1
                            mer.MRP,
                            mer.Rate
                        FROM dbo.Masters_Effective_Rates mer
                        WHERE mer.Id = p.ProductId
                        ORDER BY mer.WEF DESC, mer.I_Id DESC
                    ) price

                    OUTER APPLY
                    (
                        SELECT TOP 1
                            aid.ImageData
                        FROM dbo.Masters_Images mi
                        INNER JOIN dbo.APP_ImageData aid
                            ON aid.ImageId =
                                TRY_CONVERT(uniqueidentifier, mi.ImageId)
                        WHERE mi.Id = p.ProductId
                        ORDER BY mi.IsPrimary DESC, mi.I_Id DESC
                    ) img

                    WHERE p.ProductId = @ProductId";

                var product =
                    await _connHelper.QuerySingleOrDefaultAsync<EditProductData>(
                        productQuery,
                        new { ProductId = _productId });

                if (product == null)
                {
                    await ShowAlertAsync(
                        "Product Not Found",
                        "The selected product could not be found.");

                    CancelRequested?.Invoke(this, EventArgs.Empty);
                    return;
                }


                // FILL FORM

                ProductNameEntry.Text = product.ProductName;

                CategoryPicker.SelectedItem =
                    categories.FirstOrDefault(
                        x => x.CategoryId == product.CategoryId);

                UnitPicker.SelectedItem =
                    units.FirstOrDefault(
                        x => x.UnitId == product.UnitId);

                ShelfLifeEntry.Text =
                    product.ShelfLifeDays?.ToString() ?? "";

                MRPEntry.Text = product.MRP.ToString("0.##");

                SPEntry.Text = product.SP.ToString("0.##");

                DescriptionEditor.Text = product.Description;

                Caption1Entry.Text = product.Caption1;

                Caption2Entry.Text = product.Caption2;

                IsActiveSwitch.IsToggled = product.IsActive;


                // SHOW EXISTING IMAGE

                _imageData = null;

                if (product.ImageData != null &&
                    product.ImageData.Length > 0)
                {
                    byte[] existingImage = product.ImageData;

                    ProductImagePreview.Source =
                        ImageSource.FromStream(
                            () => new MemoryStream(existingImage));
                }
                else
                {
                    ProductImagePreview.Source =
                        "dotnet_bot.png";
                }
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Load Product Error",
                    ex.Message);
            }
        }


        // =========================================
        // SELECT NEW PRODUCT IMAGE
        // =========================================

        private async void OnSelectImageClicked(
            object sender,
            EventArgs e)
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

                using MemoryStream memoryStream =
                    new MemoryStream();

                await stream.CopyToAsync(memoryStream);

                _imageData = memoryStream.ToArray();

                _imageFileName = file.FileName;

                _imageType = file.ContentType ?? "image/jpeg";

                byte[] selectedImage = _imageData;

                ProductImagePreview.Source =
                    ImageSource.FromStream(
                        () => new MemoryStream(selectedImage));
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Image Error",
                    ex.Message);
            }
        }


        // =========================================
        // UPDATE PRODUCT
        // =========================================

        private async void OnUpdateProductClicked(
            object sender,
            EventArgs e)
        {
            // VALIDATE PRODUCT NAME

            if (string.IsNullOrWhiteSpace(ProductNameEntry.Text))
            {
                await ShowAlertAsync(
                    "Validation",
                    "Enter product name.");

                return;
            }


            // VALIDATE CATEGORY

            if (CategoryPicker.SelectedItem == null)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Select product category.");

                return;
            }


            // VALIDATE UNIT

            if (UnitPicker.SelectedItem == null)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Select product unit.");

                return;
            }


            // VALIDATE SHELF LIFE

            int? shelfLife = null;

            if (!string.IsNullOrWhiteSpace(ShelfLifeEntry.Text))
            {
                if (!int.TryParse(
                    ShelfLifeEntry.Text,
                    out int days) || days < 0)
                {
                    await ShowAlertAsync(
                        "Validation",
                        "Enter a valid shelf life.");

                    return;
                }

                shelfLife = days;
            }


            // VALIDATE MRP

            if (!decimal.TryParse(MRPEntry.Text, out decimal mrp)
                || mrp <= 0)
            {
                await ShowAlertAsync(
                    "Validation",
                    "Enter a valid MRP.");

                return;
            }


            // VALIDATE SELLING PRICE

            if (!decimal.TryParse(
                SPEntry.Text,
                out decimal sellingPrice) || sellingPrice <= 0)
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


            // CALCULATE DISCOUNT

            decimal discount = mrp - sellingPrice;

            decimal discountPercentage =
                Math.Round((discount / mrp) * 100m, 2);

            decimal minRate = sellingPrice - 1m;


            // GET SELECTED CATEGORY AND UNIT

            var category =
                (AdminProductCategory)CategoryPicker.SelectedItem;

            var unit =
                (AdminProductUnit)UnitPicker.SelectedItem;


            UpdateProductButton.IsEnabled = false;

            try
            {
                await _connHelper.ExecuteInTransactionAsync(
                    async (connection, transaction) =>
                    {
                        // =====================================
                        // 1. UPDATE PRODUCT
                        // =====================================

                        string productQuery = @"
                            UPDATE dbo.Products
                            SET
                                ProductName = @ProductName,
                                CategoryId = @CategoryId,
                                UnitId = @UnitId,
                                ShelfLifeDays = @ShelfLifeDays,
                                Caption1 = @Caption1,
                                Caption2 = @Caption2,
                                IsActive = @IsActive,
                                Description = @Description
                            WHERE ProductId = @ProductId;

                            IF @@ROWCOUNT = 0
                                THROW 50001, 'Product was not found.', 1;";

                        await connection.ExecuteAsync(
                            productQuery,
                            new
                            {
                                ProductId = _productId,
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


                        // =====================================
                        // 2. UPDATE LATEST PRODUCT PRICE
                        // =====================================

                        string priceQuery = @"
                            UPDATE dbo.Masters_Effective_Rates
                            SET
                                Unit_Id = @UnitId,
                                Rate = @Rate,
                                MRP = @MRP,
                                Disc_Pct = @Disc_Pct,
                                Disc = @Disc,
                                Min_Rate = @Min_Rate

                            WHERE I_Id =
                            (
                                SELECT TOP 1 I_Id
                                FROM dbo.Masters_Effective_Rates
                                WHERE Id = @ProductId
                                ORDER BY WEF DESC, I_Id DESC
                            );

                            IF @@ROWCOUNT = 0
                            BEGIN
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
                                    @ProductId,
                                    (
                                        SELECT ISNULL(MAX(SNo), 0) + 1
                                        FROM dbo.Masters_Effective_Rates
                                        WITH (UPDLOCK, HOLDLOCK)
                                    ),
                                    @PriceList_Id,
                                    @UnitId,
                                    @WEF,
                                    @Rate,
                                    @MRP,
                                    @Disc_Pct,
                                    @Disc,
                                    @Min_Rate
                                );
                            END;";

                        await connection.ExecuteAsync(
                            priceQuery,
                            new
                            {
                                ProductId = _productId,
                                PriceList_Id = Guid.NewGuid().ToString(),
                                UnitId = unit.UnitId,
                                WEF = DateTime.Today,
                                Rate = sellingPrice,
                                MRP = mrp,
                                Disc_Pct = discountPercentage,
                                Disc = discount,
                                Min_Rate = minRate
                            },
                            transaction);


                        // =====================================
                        // 3. REPLACE IMAGE ONLY IF NEW IMAGE
                        //    WAS SELECTED
                        // =====================================

                        if (_imageData != null)
                        {
                            Guid newImageId = Guid.NewGuid();

                            // Get old image IDs, remove old links,
                            // and delete old image data only if
                            // no other product uses those images.

                            string deleteOldImageQuery = @"
                                DECLARE @OldImageIds TABLE
                                (
                                    ImageId UNIQUEIDENTIFIER PRIMARY KEY
                                );

                                INSERT INTO @OldImageIds (ImageId)
                                SELECT DISTINCT
                                    TRY_CONVERT(UNIQUEIDENTIFIER, ImageId)
                                FROM dbo.Masters_Images
                                WHERE Id = @ProductId
                                  AND TRY_CONVERT(
                                      UNIQUEIDENTIFIER, ImageId
                                  ) IS NOT NULL;

                                DELETE FROM dbo.Masters_Images
                                WHERE Id = @ProductId;

                                DELETE d
                                FROM dbo.APP_ImageDetails d
                                INNER JOIN @OldImageIds old
                                    ON TRY_CONVERT(
                                        UNIQUEIDENTIFIER, d.ImageId
                                    ) = old.ImageId
                                WHERE NOT EXISTS
                                (
                                    SELECT 1
                                    FROM dbo.Masters_Images mi
                                    WHERE TRY_CONVERT(
                                        UNIQUEIDENTIFIER, mi.ImageId
                                    ) = old.ImageId
                                );

                                DELETE aid
                                FROM dbo.APP_ImageData aid
                                INNER JOIN @OldImageIds old
                                    ON aid.ImageId = old.ImageId
                                WHERE NOT EXISTS
                                (
                                    SELECT 1
                                    FROM dbo.Masters_Images mi
                                    WHERE TRY_CONVERT(
                                        UNIQUEIDENTIFIER, mi.ImageId
                                    ) = old.ImageId
                                );";

                            await connection.ExecuteAsync(
                                deleteOldImageQuery,
                                new { ProductId = _productId },
                                transaction);


                            // INSERT IMAGE DATA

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
                                    ImageId = newImageId,
                                    ImageData = _imageData
                                },
                                transaction);


                            // INSERT IMAGE DETAILS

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
                                    ImageId = newImageId.ToString(),
                                    FileName = _imageFileName,
                                    ImageType = _imageType,
                                    ImageSize = (long)_imageData.Length,
                                    UploadStatus = "Completed"
                                },
                                transaction);


                            // INSERT PRODUCT IMAGE LINK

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
                                    ProductId = _productId,
                                    ImageId = newImageId.ToString()
                                },
                                transaction);
                        }
                    });


                await ShowAlertAsync(
                    "Success",
                    "Product updated successfully.");

                ProductUpdated?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                await ShowAlertAsync(
                    "Update Error",
                    ex.Message);
            }
            finally
            {
                UpdateProductButton.IsEnabled = true;
            }
        }


        // =========================================
        // SHOW ALERT
        // =========================================

        private async Task ShowAlertAsync(
            string title,
            string message)
        {
            Page? page =
                Application.Current?.Windows.FirstOrDefault()?.Page;

            if (page != null)
            {
                await page.DisplayAlertAsync(
                    title,
                    message,
                    "OK");
            }
        }


        // =========================================
        // CANCEL
        // =========================================

        private void OnCancelClicked(
            object sender,
            EventArgs e)
        {
            CancelRequested?.Invoke(this, EventArgs.Empty);
        }


        // =========================================
        // PRODUCT DATA MODEL
        // =========================================

        private class EditProductData
        {
            public string ProductId { get; set; } = "";

            public string ProductName { get; set; } = "";

            public string CategoryId { get; set; } = "";

            public string UnitId { get; set; } = "";

            public int? ShelfLifeDays { get; set; }

            public string? Caption1 { get; set; }

            public string? Caption2 { get; set; }

            public bool IsActive { get; set; }

            public string? Description { get; set; }

            public decimal MRP { get; set; }

            public decimal SP { get; set; }

            public byte[]? ImageData { get; set; }
        }
    }
}   