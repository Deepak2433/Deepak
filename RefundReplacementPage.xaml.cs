using MauiAppMVVMDEMO.Common;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

using Microsoft.Maui.Controls.Shapes;
using System.Linq;

public partial class RefundReplacementPage : ContentPage
{
    private readonly string _productName;
    private readonly string _unit;
    private readonly int _quantity;
    private readonly string _orderId;
    private readonly string _productImage;

    private string _selectedReason = string.Empty;
    private string _selectedResolution = string.Empty;

    // =========================================================
    // ALL SELECTED IMAGES
    // =========================================================

    private readonly List<string> _selectedImages = new();

    // Current image in full-screen viewer.
    private int _currentImageIndex = 0;

    private RefundReplacementData? _existingRequest;


    // =========================================================
    // CONSTRUCTOR
    // =========================================================

    public RefundReplacementPage(
        string productName,
        string unit,
        int quantity,
        string orderId,
        string productImage)
    {
        InitializeComponent();

        _productName = productName ?? string.Empty;
        _unit = unit ?? string.Empty;
        _quantity = quantity;
        _orderId = orderId ?? string.Empty;
        _productImage = productImage ?? string.Empty;

        LoadProductInformation();

        CheckExistingRequest();

        ApplyReasonSelection();
        ApplyResolutionSelection();
        UpdateSubmitButton();

        UpdateImagesUI();
    }


    // =========================================================
    // PRODUCT INFORMATION
    // =========================================================

    private void LoadProductInformation()
    {
        ProductNameLabel.Text = _productName;

        ProductUnitLabel.Text = _unit;

        ProductQuantityLabel.Text =
            $"Quantity: {_quantity}";

        OrderIdLabel.Text =
            string.IsNullOrWhiteSpace(_orderId)
                ? string.Empty
                : $"Order: {_orderId}";

        if (!string.IsNullOrWhiteSpace(_productImage))
        {
            ProductImage.Source = _productImage;
        }
    }


    // =========================================================
    // EXISTING REQUEST
    // =========================================================

    private void CheckExistingRequest()
    {
        _existingRequest =
            RefundReplacementHelper.GetRequestForProduct(
                _orderId,
                _productName);

        if (_existingRequest == null)
        {
            ShowRequestForm();
        }
        else
        {
            ShowSubmittedRequest(_existingRequest);
        }
    }


    private void ShowRequestForm()
    {
        RequestFormView.IsVisible = true;
        SubmittedRequestView.IsVisible = false;
    }


    private void ShowSubmittedRequest(
        RefundReplacementData request)
    {
        RequestFormView.IsVisible = false;
        SubmittedRequestView.IsVisible = true;

        SubmittedRequestIdLabel.Text =
            request.RequestId;

        SubmittedStatusLabel.Text =
            request.Status;

        string resolution =
            string.IsNullOrWhiteSpace(request.Resolution)
                ? "Refund"
                : request.Resolution;

        SubmittedMessageLabel.Text =
            $"Your {resolution} Request Has Been Submitted Successfully";
    }


    // =========================================================
    // REASON
    // =========================================================

    private void OnDamagedTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectReason(
            RefundReplacementHelper.ProductDamagedReason);
    }


    private void OnSpoiledTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectReason(
            RefundReplacementHelper.ProductSpoiledReason);
    }


    private void OnWrongProductTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectReason(
            RefundReplacementHelper.WrongProductReason);
    }


    private void OnMissingProductTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectReason(
            RefundReplacementHelper.ProductMissingReason);
    }


    private void OnOtherTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectReason(
            RefundReplacementHelper.OtherReason);
    }


    private void SelectReason(string reason)
    {
        _selectedReason = reason;

        ApplyReasonSelection();

        UpdateSubmitButton();
    }


    private void ApplyReasonSelection()
    {
        DamagedCheckBox.IsChecked =
            _selectedReason ==
            RefundReplacementHelper.ProductDamagedReason;

        SpoiledCheckBox.IsChecked =
            _selectedReason ==
            RefundReplacementHelper.ProductSpoiledReason;

        WrongProductCheckBox.IsChecked =
            _selectedReason ==
            RefundReplacementHelper.WrongProductReason;

        MissingProductCheckBox.IsChecked =
            _selectedReason ==
            RefundReplacementHelper.ProductMissingReason;

        OtherCheckBox.IsChecked =
            _selectedReason ==
            RefundReplacementHelper.OtherReason;


        DamagedCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.ProductDamagedReason);

        SpoiledCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.ProductSpoiledReason);

        WrongProductCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.WrongProductReason);

        MissingProductCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.ProductMissingReason);

        OtherCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.OtherReason);
    }


    // =========================================================
    // RESOLUTION
    // =========================================================

    private void OnRefundTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectResolution(
            RefundReplacementHelper.RefundResolution);
    }


    private void OnReplacementTapped(
        object sender,
        TappedEventArgs e)
    {
        SelectResolution(
            RefundReplacementHelper.ReplacementResolution);
    }


    private void SelectResolution(string resolution)
    {
        _selectedResolution = resolution;

        ApplyResolutionSelection();

        UpdateSubmitButton();
    }


    private void ApplyResolutionSelection()
    {
        bool refundSelected =
            _selectedResolution ==
            RefundReplacementHelper.RefundResolution;

        bool replacementSelected =
            _selectedResolution ==
            RefundReplacementHelper.ReplacementResolution;


        RefundCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.RefundResolution);

        ReplacementCard.BackgroundColor =
            GetSelectionColor(
                RefundReplacementHelper.ReplacementResolution);


        RefundCard.StrokeThickness =
            refundSelected ? 2 : 1;

        ReplacementCard.StrokeThickness =
            replacementSelected ? 2 : 1;
    }


    private Color GetSelectionColor(string value)
    {
        bool selected =
            _selectedReason == value ||
            _selectedResolution == value;

        if (selected)
        {
            return Application.Current?.RequestedTheme ==
                   AppTheme.Dark
                ? Color.FromArgb("#2A2A2A")
                : Color.FromArgb("#F2F2F2");
        }

        return Application.Current?.RequestedTheme ==
               AppTheme.Dark
            ? Color.FromArgb("#1E1E1E")
            : Colors.White;
    }


    // =========================================================
    // IMAGE UPLOAD BOX
    // =========================================================

    private async void OnImageUploadBoxTapped(
        object sender,
        TappedEventArgs e)
    {
        await ShowImageOptionsAsync();
    }


    private async Task ShowImageOptionsAsync()
    {
        try
        {
            string? action =
                await DisplayActionSheet(
                    "Add Product Images",
                    "Cancel",
                    null,
                    "📷 Take Photo",
                    "🖼 Choose from Gallery");

            if (string.IsNullOrWhiteSpace(action) ||
                action == "Cancel")
            {
                return;
            }


            if (action == "📷 Take Photo")
            {
                await CapturePhotoAsync();

                return;
            }


            if (action == "🖼 Choose from Gallery")
            {
                await PickMultiplePhotosAsync();

                return;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"IMAGE OPTION ERROR: {ex}");

            await DisplayAlert(
                "Image Error",
                "Unable to select images.",
                "OK");
        }
    }


    // =========================================================
    // CAMERA
    // =========================================================

    private async Task CapturePhotoAsync()
    {
        try
        {
            PermissionStatus permission =
                await Permissions.CheckStatusAsync<Permissions.Camera>();

            if (permission != PermissionStatus.Granted)
            {
                permission =
                    await Permissions.RequestAsync<Permissions.Camera>();
            }


            if (permission != PermissionStatus.Granted)
            {
                await DisplayAlert(
                    "Camera Permission",
                    "Camera permission is required to take a photo.",
                    "OK");

                return;
            }


            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await DisplayAlert(
                    "Camera Not Available",
                    "Camera capture is not supported on this device.",
                    "OK");

                return;
            }


            FileResult? result =
                await MediaPicker.Default.CapturePhotoAsync(
                    new MediaPickerOptions
                    {
                        Title = "Capture product image"
                    });


            if (result == null)
            {
                return;
            }


            string destination =
                await CopyImageToAppStorageAsync(
                    result,
                    "refund_camera_");


            if (!string.IsNullOrWhiteSpace(destination))
            {
                _selectedImages.Add(destination);

                // IMPORTANT:
                // Do NOT automatically open the full-screen viewer.
                UpdateImagesUI();
            }
        }
        catch (PermissionException)
        {
            await DisplayAlert(
                "Permission Required",
                "Please allow camera access to take a product photo.",
                "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"CAMERA ERROR: {ex}");

            await DisplayAlert(
                "Camera Error",
                "Unable to capture the image.",
                "OK");
        }
    }


    // =========================================================
    // MULTIPLE GALLERY SELECTION
    // =========================================================

    private async Task PickMultiplePhotosAsync()
    {
        try
        {
            List<FileResult> results =
                (await FilePicker.Default.PickMultipleAsync(
                    new PickOptions
                    {
                        PickerTitle =
                            "Select product images",

                        FileTypes =
                            FilePickerFileType.Images
                    }))
                .ToList();


            if (results.Count == 0)
            {
                return;
            }


            foreach (FileResult result in results)
            {
                try
                {
                    string destination =
                        await CopyImageToAppStorageAsync(
                            result,
                            "refund_");


                    if (!string.IsNullOrWhiteSpace(destination))
                    {
                        _selectedImages.Add(destination);
                    }
                }
                catch (Exception imageEx)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"SINGLE GALLERY IMAGE ERROR: {imageEx}");
                }
            }


            // IMPORTANT:
            // Gallery selection also does NOT automatically open
            // the full-screen viewer.
            UpdateImagesUI();
        }
        catch (PermissionException)
        {
            await DisplayAlert(
                "Permission Required",
                "Please allow photo access to select product images.",
                "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"MULTIPLE GALLERY ERROR: {ex}");

            await DisplayAlert(
                "Image Error",
                "Unable to select the images.",
                "OK");
        }
    }


    // =========================================================
    // COPY IMAGE INTO APP STORAGE
    // =========================================================

    private async Task<string> CopyImageToAppStorageAsync(
        FileResult result,
        string prefix)
    {
        string extension =
            System.IO.Path.GetExtension(result.FileName);

        if (string.IsNullOrWhiteSpace(extension))
        {
            extension = ".jpg";
        }

        string fileName =
            $"{prefix}{Guid.NewGuid():N}{extension}";

        string destination =
            System.IO.Path.Combine(
                FileSystem.AppDataDirectory,
                fileName);

        await using Stream source =
            await result.OpenReadAsync();

        await using FileStream destinationStream =
            File.Create(destination);

        await source.CopyToAsync(
            destinationStream);

        return destination;
    }


    // =========================================================
    // UPDATE IMAGE UI
    // =========================================================

    private void UpdateImagesUI()
    {
        // Only the uploaded image thumbnails are created here.
        // The Add Photo button is permanently ABOVE this FlexLayout.
        ImagesFlexLayout.Children.Clear();


        // =====================================================
        // CREATE EVERY UPLOADED IMAGE
        // =====================================================

        for (int i = 0; i < _selectedImages.Count; i++)
        {
            string imagePath = _selectedImages[i];

            if (string.IsNullOrWhiteSpace(imagePath))
            {
                continue;
            }

            if (!File.Exists(imagePath))
            {
                continue;
            }


            int imageIndex = i;


            // =================================================
            // IMAGE CONTAINER
            // =================================================

            Border imageBorder =
                new Border
                {
                    WidthRequest = 100,
                    HeightRequest = 100,

                    Margin =
                        new Thickness(
                            0,
                            0,
                            10,
                            10),

                    Stroke =
                        Application.Current?.RequestedTheme ==
                        AppTheme.Dark
                            ? Color.FromArgb("#555555")
                            : Color.FromArgb("#D0D0D0"),

                    StrokeThickness = 1,

                    StrokeShape =
                        new RoundRectangle
                        {
                            CornerRadius = 12
                        },

                    BackgroundColor =
                        Application.Current?.RequestedTheme ==
                        AppTheme.Dark
                            ? Color.FromArgb("#1E1E1E")
                            : Color.FromArgb("#F7F7F7")
                };


            // =================================================
            // THUMBNAIL IMAGE
            // =================================================

            Image image =
                new Image
                {
                    Source =
                        ImageSource.FromFile(imagePath),

                    Aspect =
                        Aspect.AspectFill,

                    WidthRequest = 100,
                    HeightRequest = 100
                };


            // =================================================
            // IMAGE TAP
            // =================================================

            TapGestureRecognizer imageTap =
                new TapGestureRecognizer();

            imageTap.Tapped +=
                (sender, args) =>
                {
                    OpenImageViewer(imageIndex);
                };

            imageBorder.GestureRecognizers.Add(
                imageTap);


            // =================================================
            // IMAGE GRID
            // =================================================

            Grid imageGrid =
                new Grid();

            imageGrid.Children.Add(
                image);

            // =================================================
            // SMALL WHITE CIRCLE X BUTTON
            // =================================================
            Border removeButton =
    new Border
    {
        WidthRequest = 24,
        HeightRequest = 24,

        BackgroundColor = Colors.White,

        Stroke = Colors.White,

        StrokeThickness = 0,

        StrokeShape = new Ellipse(),

        HorizontalOptions =
            LayoutOptions.End,

        VerticalOptions =
            LayoutOptions.Start,

        Margin =
            new Thickness(
                0,
                4,
                4,
                0),

        ZIndex = 10
    };

            Label removeX =
                new Label
                {
                    Text = "×",

                    FontSize = 15,

                    FontAttributes =
                        FontAttributes.Bold,

                    TextColor = Colors.Black,

                    HorizontalOptions =
                        LayoutOptions.Center,

                    VerticalOptions =
                        LayoutOptions.Center,

                    HorizontalTextAlignment =
                        TextAlignment.Center,

                    VerticalTextAlignment =
                        TextAlignment.Center
                };

            removeButton.Content = removeX;

            removeButton.GestureRecognizers.Add(
                new TapGestureRecognizer
                {
                    Command =
                        new Command(
                            async () =>
                            {
                                await RemoveImageAsync(
                                    imageIndex);
                            })
                });

            imageGrid.Children.Add(
                removeButton);





            imageBorder.Content =
                imageGrid;


            // =================================================
            // ADD THUMBNAIL BELOW ADD PHOTO BUTTON
            // =================================================

            ImagesFlexLayout.Children.Add(
                imageBorder);
        }


        // =====================================================
        // IMAGE COUNT
        // =====================================================

        int imageCount =
            _selectedImages.Count(
                x =>
                    !string.IsNullOrWhiteSpace(x) &&
                    File.Exists(x));


        ImagesCountLabel.Text =
            imageCount == 1
                ? "1 Image Uploaded"
                : $"{imageCount} Images Uploaded";


        ImageInfoLabel.Text =
            imageCount == 0
                ? "Add photos of the product. You can select multiple images from Gallery."
                : "Tap any image to view it full screen.";
    }


    // =========================================================
    // REMOVE IMAGE FROM THUMBNAIL
    // =========================================================

    private async Task RemoveImageAsync(
        int imageIndex)
    {
        if (imageIndex < 0 ||
            imageIndex >= _selectedImages.Count)
        {
            return;
        }


        bool confirm =
            await DisplayAlert(
                "Remove Image",
                "Do you want to remove this image?",
                "Remove",
                "Cancel");


        if (!confirm)
        {
            return;
        }


        string imagePath =
            _selectedImages[imageIndex];


        _selectedImages.RemoveAt(
            imageIndex);


        // Delete local image copy.
        try
        {
            if (File.Exists(imagePath))
            {
                File.Delete(imagePath);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"IMAGE FILE DELETE ERROR: {ex}");
        }


        // Refresh thumbnails.
        UpdateImagesUI();


        // If viewer is somehow open, keep its index valid.
        if (FullScreenImageViewer.IsVisible)
        {
            if (_selectedImages.Count == 0)
            {
                CloseImageViewer();

                return;
            }


            if (_currentImageIndex >=
                _selectedImages.Count)
            {
                _currentImageIndex =
                    _selectedImages.Count - 1;
            }


            UpdateFullScreenImage();
        }
    }


    // =========================================================
    // OPEN IMAGE VIEWER
    // =========================================================

    private void OpenImageViewer(
        int index)
    {
        if (_selectedImages.Count == 0)
        {
            return;
        }


        if (index < 0)
        {
            index = 0;
        }


        if (index >= _selectedImages.Count)
        {
            index =
                _selectedImages.Count - 1;
        }


        _currentImageIndex = index;


        FullScreenImageViewer.IsVisible = true;


        UpdateFullScreenImage();
    }


    // =========================================================
    // UPDATE FULL SCREEN IMAGE
    // =========================================================

    private void UpdateFullScreenImage()
    {
        if (_selectedImages.Count == 0)
        {
            CloseImageViewer();

            return;
        }


        if (_currentImageIndex < 0)
        {
            _currentImageIndex = 0;
        }


        if (_currentImageIndex >= _selectedImages.Count)
        {
            _currentImageIndex =
                _selectedImages.Count - 1;
        }


        string imagePath =
            _selectedImages[
                _currentImageIndex];


        if (File.Exists(imagePath))
        {
            FullScreenImage.Source =
                ImageSource.FromFile(
                    imagePath);
        }
        else
        {
            FullScreenImage.Source = null;
        }


        FullScreenImageCountLabel.Text =
            $"{_currentImageIndex + 1} / {_selectedImages.Count}";
    }


    // =========================================================
    // PREVIOUS IMAGE
    // =========================================================

    private void OnPreviousImageClicked(
        object sender,
        EventArgs e)
    {
        ShowPreviousImage();
    }


    private void ShowPreviousImage()
    {
        if (_selectedImages.Count == 0)
        {
            return;
        }


        if (_currentImageIndex > 0)
        {
            _currentImageIndex--;

            UpdateFullScreenImage();
        }
    }


    // =========================================================
    // NEXT IMAGE
    // =========================================================

    private void OnNextImageClicked(
        object sender,
        EventArgs e)
    {
        ShowNextImage();
    }


    private void ShowNextImage()
    {
        if (_selectedImages.Count == 0)
        {
            return;
        }


        if (_currentImageIndex <
            _selectedImages.Count - 1)
        {
            _currentImageIndex++;

            UpdateFullScreenImage();
        }
    }


    // =========================================================
    // CLOSE FULL SCREEN VIEWER
    // =========================================================

    private void OnCloseImageViewerClicked(
        object sender,
        EventArgs e)
    {
        CloseImageViewer();
    }


    private void CloseImageViewer()
    {
        FullScreenImageViewer.IsVisible = false;

        FullScreenImage.Source = null;
    }


    // =========================================================
    // SUBMIT BUTTON
    // =========================================================

    private void UpdateSubmitButton()
    {
        SubmitButton.IsEnabled =
            !string.IsNullOrWhiteSpace(
                _selectedReason)
            &&
            !string.IsNullOrWhiteSpace(
                _selectedResolution);
    }


    // =========================================================
    // SUBMIT REQUEST
    // =========================================================

    private async void OnSubmitClicked(
        object sender,
        EventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(
                _selectedReason))
            {
                await DisplayAlert(
                    "Reason Required",
                    "Please select a reason for your request.",
                    "OK");

                return;
            }


            if (string.IsNullOrWhiteSpace(
                _selectedResolution))
            {
                await DisplayAlert(
                    "Resolution Required",
                    "Please choose Refund or Replacement.",
                    "OK");

                return;
            }


            RefundReplacementData request =
                new RefundReplacementData
                {
                    RequestId =
                        RefundReplacementHelper
                            .GenerateRequestId(),

                    OrderId =
                        _orderId,

                    ProductName =
                        _productName,

                    Unit =
                        _unit,

                    Quantity =
                        _quantity,

                    Reason =
                        _selectedReason,

                    Description =
                        DescriptionEditor.Text?.Trim()
                        ?? string.Empty,

                    Images =
                        _selectedImages
                            .Where(
                                x =>
                                    !string.IsNullOrWhiteSpace(x))
                            .ToList(),

                    Resolution =
                        _selectedResolution,

                    Status =
                        RefundReplacementHelper
                            .UnderReviewStatus,

                    RequestedDate =
                        DateTime.Now.ToString(
                            "yyyy-MM-dd HH:mm:ss"),

                    CompletedDate =
                        string.Empty,

                    RefundAmount =
                        0,

                    ReplacementDeliveryDate =
                        string.Empty
                };


            bool saved =
                RefundReplacementHelper.AddRequest(
                    request);


            if (!saved)
            {
                await DisplayAlert(
                    "Request Failed",
                    "Unable to submit the request. Please try again.",
                    "OK");

                return;
            }


            _existingRequest =
                request;


            ShowSubmittedRequest(
                request);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT SUBMIT ERROR: {ex}");

            await DisplayAlert(
                "Error",
                "Unable to submit the refund/replacement request.",
                "OK");
        }
    }


    // =========================================================
    // DELETE REQUEST
    // =========================================================

    private async void OnDeleteRequestClicked(
        object sender,
        EventArgs e)
    {
        try
        {
            if (_existingRequest == null)
            {
                return;
            }


            bool confirm =
                await DisplayAlert(
                    "Delete Request",
                    "Are you sure you want to delete this refund/replacement request?",
                    "Delete",
                    "Cancel");


            if (!confirm)
            {
                return;
            }


            bool deleted =
                RefundReplacementHelper.DeleteRequest(
                    _existingRequest.RequestId);


            if (!deleted)
            {
                await DisplayAlert(
                    "Delete Failed",
                    "Unable to delete the request.",
                    "OK");

                return;
            }


            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT DELETE ERROR: {ex}");

            await DisplayAlert(
                "Error",
                "Unable to delete the request.",
                "OK");
        }
    }


    // =========================================================
    // BACK BUTTON
    // =========================================================

    private async void OnBackButtonClicked(
        object sender,
        EventArgs e)
    {
        await Navigation.PopAsync();
    }


    // =========================================================
    // ANDROID BACK BUTTON
    // =========================================================

    protected override bool OnBackButtonPressed()
    {
        if (FullScreenImageViewer.IsVisible)
        {
            CloseImageViewer();

            return true;
        }


        return base.OnBackButtonPressed();
    }
}