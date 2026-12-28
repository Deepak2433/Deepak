using MauiAppMVVMDEMO.Common;
using MauiAppMVVMDEMO.Pages.ProductPages;
using Microsoft.Maui.Controls.Shapes;
using System.Text.Json;
using System.Text.Json.Nodes;
using FreshFarm.Database;

namespace MauiAppMVVMDEMO.Pages;

public partial class MySubscriptionsPage : ContentPage
{
    // ============================================================
    // CONSTRUCTOR
    // ============================================================

    private readonly Conn_Helper _connHelper = new();

    private class SubscriptionRow
    {
        public Guid SubscriptionId { get; set; }

        public string ProductId { get; set; } = "";

        public string ProductName { get; set; } = "";

        public string FrequencyCode { get; set; } = "";

        public string FrequencyName { get; set; } = "";

        public int Quantity { get; set; }

        public int SucceedingDayQuantity { get; set; }

        public bool IsPaused { get; set; }

        public string Status { get; set; } = "";
    }

    public MySubscriptionsPage()
    {
        InitializeComponent();

        ShowActive();

        
    }


    // ============================================================
    // PAGE APPEARING
    // ============================================================

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        ShowActive();

        await LoadSubscriptionsAsync();
    }

    // ============================================================
    // LOAD SUBSCRIPTIONS
    // ============================================================

    private async Task LoadSubscriptionsAsync()
    {
        try
        {
            ActiveContent.Children.Clear();
            PausedContent.Children.Clear();

            string credentialId =
                Preferences.Get("CredentialId", string.Empty);

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                await DisplayAlert(
                    "Error",
                    "Customer ID was not found.",
                    "OK");

                return;
            }

            const string sql = """
            SELECT
                s.SubscriptionId,
                s.ProductId,
                p.ProductName,
                f.FrequencyCode,
                f.FrequencyName,
                s.Quantity,
                s.SucceedingDayQuantity,
                s.IsPaused,
                s.Status
            FROM dbo.Subscriptions AS s
            INNER JOIN dbo.Products AS p
                ON p.ProductId = s.ProductId
            INNER JOIN dbo.Subscription_Frequencies AS f
                ON f.FrequencyId = s.FrequencyId
            WHERE s.CredentialId = @CredentialId
              AND ISNULL(s.Status, '') <> 'Cancelled'
            ORDER BY s.CreatedDate DESC;
            """;

            List<SubscriptionRow> subscriptions =
                (await _connHelper.QueryAsync<SubscriptionRow>(
                    sql,
                    new { CredentialId = credentialId }))
                .ToList();

            int activeCount = 0;
            int pausedCount = 0;

            foreach (SubscriptionRow subscription in subscriptions)
            {
                Border card = CreateSubscriptionCard(
                    subscription);

                if (subscription.IsPaused)
                {
                    pausedCount++;
                    PausedContent.Children.Add(card);
                }
                else
                {
                    activeCount++;
                    ActiveContent.Children.Add(card);
                }
            }

            UpdateTabCounts(activeCount, pausedCount);

            if (activeCount == 0)
                ShowEmptyActiveMessage();

            if (pausedCount == 0)
                ShowEmptyPausedMessage();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"LoadSubscriptionsAsync Error: {ex}");

            await DisplayAlert(
                "Subscription Error",
                ex.Message,
                "OK");
        }
    }

    // ============================================================
    // CREATE SUBSCRIPTION CARD
    // ============================================================


    private Border CreateSubscriptionCard(
    SubscriptionRow subscription)
    {
        string productName = subscription.ProductName;

        string frequency = subscription.FrequencyName;

        int quantity = subscription.Quantity;

        bool isPaused = subscription.IsPaused;
        // --------------------------------------------------------
        // PRODUCT IMAGE
        // --------------------------------------------------------

        // --------------------------------------------------------
        // PRODUCT IMAGE
        // --------------------------------------------------------

        Product? product = GetProduct(productName);

        System.Diagnostics.Debug.WriteLine(
            $"Product Name: {productName}");

        System.Diagnostics.Debug.WriteLine(
            $"Product Found: {product != null}");

        System.Diagnostics.Debug.WriteLine(
            $"ImageData Length: {product?.ImageData?.Length ?? 0}");

        ImageSource? imageSource = null;

        if (product?.ImageData != null &&
            product.ImageData.Length > 0)
        {
            byte[] imageBytes = product.ImageData;

            imageSource = ImageSource.FromStream(
                () => new MemoryStream(imageBytes));
        }

        Border imageBorder =
            new Border
            {
                WidthRequest = 40,
                HeightRequest = 40,

                StrokeThickness = 0,

                BackgroundColor =
                    Color.FromArgb("#F5F5F5"),

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(15)
                    },

                HorizontalOptions =
                    LayoutOptions.Start,

                VerticalOptions =
                    LayoutOptions.Center
            };


        Image productImage =
            new Image
            {
                Source = imageSource,

                WidthRequest = 35,
                HeightRequest = 35,

                Aspect = Aspect.AspectFit,

                HorizontalOptions =
                    LayoutOptions.Center,

                VerticalOptions =
                    LayoutOptions.Center
            };


        imageBorder.Content =
            productImage;


        // --------------------------------------------------------
        // PRODUCT NAME
        // --------------------------------------------------------

        Label nameLabel =
            new Label
            {
                Text = productName,

                FontSize = 14,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Color.FromArgb("#171717")
            };


        // --------------------------------------------------------
        // FREQUENCY + QUANTITY
        // --------------------------------------------------------

        Label quantityLabel =
            new Label
            {
                Text =
                    $"{frequency} | x{quantity}",

                FontSize = 14,

                TextColor =
                    Color.FromArgb("#A0A0A0")
            };


        VerticalStackLayout productText =
            new VerticalStackLayout
            {
                Spacing = 5,

                VerticalOptions =
                    LayoutOptions.Center,

                Children =
                {
                nameLabel,
                quantityLabel
                }
            };


        // --------------------------------------------------------
        // EDIT IMAGE
        // --------------------------------------------------------

        Image editImage =
            new Image
            {
                Source = "compose.png",

                WidthRequest = 20,
                HeightRequest = 20,

                BackgroundColor =
                    Colors.Transparent,

                HorizontalOptions =
                    LayoutOptions.End,

                VerticalOptions =
                    LayoutOptions.Center
            };


        editImage.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command =
                    new Command(
                        async () =>
                        {
                            await OnEditSubscription(

                                productName);
                        })
            });


        // --------------------------------------------------------
        // PRODUCT GRID
        // --------------------------------------------------------

        Grid productGrid =
            new Grid
            {
                Padding = 10,

                ColumnDefinitions =
                {
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                },

                new ColumnDefinition
                {
                    Width = GridLength.Auto
                },

                new ColumnDefinition
                {
                    Width = GridLength.Star
                }
                },

                ColumnSpacing = 10
            };


        Grid.SetColumn(imageBorder, 0);
        Grid.SetColumn(productText, 1);
        Grid.SetColumn(editImage, 2);


        productGrid.Children.Add(imageBorder);
        productGrid.Children.Add(productText);
        productGrid.Children.Add(editImage);


        // --------------------------------------------------------
        // DELETE BUTTON
        // --------------------------------------------------------

        Button deleteButton =
            new Button
            {
                Text = "Delete",

                FontSize = 15,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Color.FromArgb("#B85F52"),

                BackgroundColor =
                    Colors.Transparent,

                CornerRadius = 0,

                BorderWidth = 0
            };


        deleteButton.Clicked +=
            async (sender, e) =>
            {
                await DeleteSubscription(
                    productName);
            };


        // --------------------------------------------------------
        // PAUSE / RESUME BUTTON
        // --------------------------------------------------------

        Button pauseResumeButton =
            new Button
            {
                Text =
                    isPaused
                        ? "Resume"
                        : "Pause",

                FontSize = 15,

                FontAttributes =
                    FontAttributes.Bold,

                TextColor =
                    Color.FromArgb("#111111"),

                BackgroundColor =
                    Colors.Transparent,

                CornerRadius = 0,

                BorderWidth = 0
            };


        pauseResumeButton.Clicked +=
            async (sender, e) =>
            {
                if (isPaused)
                {
                    await ResumeSubscription(
                        subscription.SubscriptionId);
                }
                else
                {
                    await PauseSubscription(
                        subscription.SubscriptionId);
                }
            };


        // --------------------------------------------------------
        // ACTION GRID
        // --------------------------------------------------------

        Grid actionGrid =
            new Grid
            {
                ColumnDefinitions =
                {
                new ColumnDefinition
                {
                    Width = GridLength.Star
                },

                new ColumnDefinition
                {
                    Width = 1
                },

                new ColumnDefinition
                {
                    Width = GridLength.Star
                }
                },

                BackgroundColor =
                    Color.FromArgb("#EAE8EB")
            };


        BoxView divider =
            new BoxView
            {
                WidthRequest = 1,

                BackgroundColor =
                    Colors.White,

                VerticalOptions =
                    LayoutOptions.Fill
            };


        Grid.SetColumn(deleteButton, 0);
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(pauseResumeButton, 2);


        actionGrid.Children.Add(deleteButton);
        actionGrid.Children.Add(divider);
        actionGrid.Children.Add(pauseResumeButton);


        // --------------------------------------------------------
        // CARD GRID
        // --------------------------------------------------------

        Grid cardGrid =
            new Grid
            {
                RowDefinitions =
                {
                new RowDefinition
                {
                    Height = 90
                },

                new RowDefinition
                {
                    Height = 40
                }
                }
            };


        Grid.SetRow(productGrid, 0);
        Grid.SetRow(actionGrid, 1);


        cardGrid.Children.Add(productGrid);
        cardGrid.Children.Add(actionGrid);


        // --------------------------------------------------------
        // CARD
        // --------------------------------------------------------

        Border card =
            new Border
            {
                Margin =
                    new Thickness(20, 0, 20, 0),

                Stroke =
                    Color.FromArgb("#E5E5E5"),

                StrokeThickness = 1,

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(18)
                    },

                BackgroundColor =
                    Color.FromArgb("#F8F8F8"),

                Padding = 0,

                VerticalOptions =
                    LayoutOptions.Start,

                Content = cardGrid
            };


        return card;
    }


    // ============================================================
    // UPDATE TAB COUNTS
    // ============================================================

    private void UpdateTabCounts(
        int activeCount,
        int pausedCount)
    {
        ActiveTabLabel.Text =
            $"Active ({activeCount})";

        PausedTabLabel.Text =
            $"Paused ({pausedCount})";

        UpcomingTabLabel.Text =
            "Upcoming (0)";
    }


    // ============================================================
    // PAUSE SUBSCRIPTION
    // ============================================================


    private async Task PauseSubscription(Guid subscriptionId)
    {
        bool result = await DisplayAlert(
            "Pause Subscription",
            "Do you want to pause this subscription?",
            "Yes",
            "No");

        if (!result)
            return;

        try
        {
            const string sql = """
            UPDATE dbo.Subscriptions
            SET IsPaused = 1,
                Status = 'Paused',
                ModifiedDate = SYSDATETIME()
            WHERE SubscriptionId = @SubscriptionId
              AND CredentialId = @CredentialId
              AND Status <> 'Cancelled';
            """;

            string credentialId =
                Preferences.Get("CredentialId", string.Empty);

            int rows = await _connHelper.ExecuteAsync(
                sql,
                new
                {
                    SubscriptionId = subscriptionId,
                    CredentialId = credentialId
                });

            if (rows == 0)
            {
                await DisplayAlert(
                    "Error",
                    "Subscription was not found.",
                    "OK");

                return;
            }

            await LoadSubscriptionsAsync();
            ShowPaused();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Pause Error", ex.Message, "OK");
        }
    }



    // ============================================================
    // RESUME SUBSCRIPTION
    // ============================================================


    private async Task ResumeSubscription(Guid subscriptionId)
    {
        bool result = await DisplayAlert(
            "Resume Subscription",
            "Do you want to resume this subscription?",
            "Yes",
            "No");

        if (!result)
            return;

        try
        {
            const string sql = """
            UPDATE dbo.Subscriptions
            SET IsPaused = 0,
                Status = 'Active',
                ModifiedDate = SYSDATETIME()
            WHERE SubscriptionId = @SubscriptionId
              AND CredentialId = @CredentialId
              AND Status <> 'Cancelled';
            """;

            string credentialId =
                Preferences.Get("CredentialId", string.Empty);

            int rows = await _connHelper.ExecuteAsync(
                sql,
                new
                {
                    SubscriptionId = subscriptionId,
                    CredentialId = credentialId
                });

            if (rows == 0)
            {
                await DisplayAlert(
                    "Error",
                    "Subscription was not found.",
                    "OK");

                return;
            }

            await LoadSubscriptionsAsync();
            ShowActive();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Resume Error", ex.Message, "OK");
        }
    }



    // ============================================================
    // DELETE SUBSCRIPTION
    // ============================================================

    private async Task DeleteSubscription(
        string productName)
    {
        bool result =
            await DisplayAlert(
                "Delete Subscription",
                $"Are you sure you want to delete {productName}?",
                "Yes",
                "No");


        if (!result)
            return;


        try
        {
            JsonArray? subscriptions =
                JsonNode.Parse(
                    App_Dummy_Prop.subscribe_json)
                as JsonArray;


            if (subscriptions == null)
                return;


            for (int i = subscriptions.Count - 1;
                 i >= 0;
                 i--)
            {
                if (subscriptions[i] is not JsonObject subscription)
                    continue;


                string name =
                    subscription["ProductName"]?.ToString()
                    ?? "";


                if (name.Equals(
                    productName,
                    StringComparison.OrdinalIgnoreCase))
                {
                    subscriptions.RemoveAt(i);

                    break;
                }
            }


            DeliveryHelper.RemovePendingDeliveries(
                productName);


            App_Dummy_Prop.subscribe_json =
                subscriptions.ToJsonString();


            await LoadSubscriptionsAsync();

            ShowActive();
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Error",
                ex.Message,
                "OK");
        }
    }


    // ============================================================
    // EDIT SUBSCRIPTION
    // ============================================================

    private async Task OnEditSubscription(
        string productName)
    {
        try
        {
            Product? product =
                GetProduct(productName);


            if (product == null)
            {
                await DisplayAlert(
                    "Error",
                    $"Product details not found for {productName}.",
                    "OK");

                return;
            }


            await Navigation.PushAsync(
                new SubscriptionPage(
                    product.ProductId,
                    product.Name,
                    product.Unit,
                   product.ProductImage,
                    product.MRP));
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Error",
                ex.Message,
                "OK");
        }
    }


    // ============================================================
    // EMPTY ACTIVE MESSAGE
    // ============================================================

    private void ShowEmptyActiveMessage()
    {
        ActiveContent.Children.Add(
            new Border
            {
                HeightRequest = 130,

                StrokeThickness = 0,

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(28)
                    },

                BackgroundColor =
                    Color.FromArgb("#F8F8F8"),

                Content =
                    new Label
                    {
                        Text =
                            "No Active Subscriptions",

                        FontSize = 18,

                        TextColor =
                            Color.FromArgb("#C7C7C7"),

                        HorizontalOptions =
                            LayoutOptions.Center,

                        VerticalOptions =
                            LayoutOptions.Center
                    }
            });
    }


    // ============================================================
    // EMPTY PAUSED MESSAGE
    // ============================================================

    private void ShowEmptyPausedMessage()
    {
        PausedContent.Children.Add(
            new Border
            {
                HeightRequest = 130,

                StrokeThickness = 0,

                StrokeShape =
                    new RoundRectangle
                    {
                        CornerRadius =
                            new CornerRadius(28)
                    },

                BackgroundColor =
                    Color.FromArgb("#F8F8F8"),

                Content =
                    new Label
                    {
                        Text =
                            "No Paused Subscriptions",

                        FontSize = 18,

                        TextColor =
                            Color.FromArgb("#C7C7C7"),

                        HorizontalOptions =
                            LayoutOptions.Center,

                        VerticalOptions =
                            LayoutOptions.Center
                    }
            });
    }


   


    // ============================================================
    // GET PRODUCT
    // ============================================================

    private Product? GetProduct(
        string productName)
    {
        try
        {
            string json =
                App_Dummy_Prop.product_json;


            if (string.IsNullOrWhiteSpace(json))
                return null;


            List<Product>? products =
                JsonSerializer.Deserialize<List<Product>>(
                    json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });


            if (products == null)
                return null;


            return products.FirstOrDefault(
                x => string.Equals(
                    x.Name,
                    productName,
                    StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"GetProduct Error: {ex}");

            return null;
        }
    }


    // ============================================================
    // ACTIVE TAB
    // ============================================================

    private void OnActiveTabClicked(
        object sender,
        TappedEventArgs e)
    {
        ShowActive();
    }


    private void ShowActive()
    {
        PageRefreshView.IsVisible = true;

        ActiveContent.IsVisible = true;
        PausedContent.IsVisible = false;
        UpcomingContent.IsVisible = false;


        ActiveTab.BackgroundColor =
            Color.FromArgb("#FFD978");

        PausedTab.BackgroundColor =
            Colors.White;

        UpcomingTab.BackgroundColor =
            Colors.White;
    }


    // ============================================================
    // PAUSED TAB
    // ============================================================

    private void OnPausedTabClicked(
        object sender,
        TappedEventArgs e)
    {
        ShowPaused();
    }


    private void ShowPaused()
    {
        PageRefreshView.IsVisible = true;

        ActiveContent.IsVisible = false;
        PausedContent.IsVisible = true;
        UpcomingContent.IsVisible = false;


        ActiveTab.BackgroundColor =
            Colors.White;

        PausedTab.BackgroundColor =
            Color.FromArgb("#FFD978");

        UpcomingTab.BackgroundColor =
            Colors.White;
    }


    // ============================================================
    // UPCOMING TAB
    // ============================================================

    private void OnUpcomingTabClicked(
        object sender,
        TappedEventArgs e)
    {
        ShowUpcoming();
    }


    private void ShowUpcoming()
    {
        PageRefreshView.IsVisible = true;

        ActiveContent.IsVisible = false;
        PausedContent.IsVisible = false;
        UpcomingContent.IsVisible = true;


        ActiveTab.BackgroundColor =
            Colors.White;

        PausedTab.BackgroundColor =
            Colors.White;

        UpcomingTab.BackgroundColor =
            Color.FromArgb("#FFD978");
    }


    // ============================================================
    // REFRESH VIEW
    // ============================================================

    private async void PageRefreshView_Refreshing(
        object sender,
        EventArgs e)
    {
        try
        {
            // Reload the latest subscription JSON.
            await LoadSubscriptionsAsync();

            // Allow the UI to finish rendering.
            await Task.Yield();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Page Refresh Error: {ex}");
        }
        finally
        {
            // Always stop the RefreshView animation.
            if (PageRefreshView != null)
            {
                PageRefreshView.IsRefreshing = false;
            }
        }
    }


    // ============================================================
    // BACK
    // ============================================================

    private async void OnBackWardClicked(
        object sender,
        EventArgs e)
    {
        await Navigation.PopAsync();
    }


}
