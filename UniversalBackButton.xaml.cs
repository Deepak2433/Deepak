using System;

namespace MauiAppMVVMDEMO.Pages.Common.Controls;

public partial class UniversalBackButton : ContentView
{
    public UniversalBackButton()
    {
        InitializeComponent();
    }

    private async void OnBackButton_Clicked(
        object sender,
        EventArgs e)
    {
        try
        {
            // -------------------------------------------------
            // First try normal MAUI navigation.
            // -------------------------------------------------

            if (Navigation.NavigationStack.Count > 1)
            {
                await Navigation.PopAsync();
                return;
            }

            // -------------------------------------------------
            // If this page is being controlled by Shell,
            // go back through Shell navigation.
            // -------------------------------------------------

            if (Shell.Current?.Navigation.NavigationStack.Count > 1)
            {
                await Shell.Current.GoToAsync("..");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Universal back button error: {ex}");
        }
    }
}