
using MauiAppMVVMDEMO.Helper;

namespace MauiAppMVVMDEMO.Pages.AccountPages;

public partial class ChangePasswordPage : ContentPage
{
    private readonly ChangePassword_Helper _passwordHelper;

    private bool _isSaving;

    public ChangePasswordPage()
    {
        InitializeComponent();

        _passwordHelper = new ChangePassword_Helper();
    }

    // Back arrow navigation
    private async void Back_Tapped(
        object sender,
        TappedEventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void OnToggleNewPasswordClicked(
     object sender,
     EventArgs e)
    {
        NewPasswordEntry.IsPassword =
            !NewPasswordEntry.IsPassword;

        if (sender is ImageButton button)
        {
            button.Source = NewPasswordEntry.IsPassword
                ? "eye_off.png"
                : "eye.png";
        }
    }

    // Save new password

    private async void OnSavePasswordClicked(
        object sender,
        EventArgs e)
    {
        if (_isSaving)
            return;

        _isSaving = true;
        SavePasswordButton.IsEnabled = false;

        try
        {
            string newPassword =
                NewPasswordEntry.Text ?? string.Empty;

            string confirmPassword =
                ConfirmPasswordEntry.Text ?? string.Empty;

            bool success =
                await _passwordHelper.ChangePasswordAsync(
                    newPassword,
                    confirmPassword);

            if (!success)
            {
                await DisplayAlert(
                    "Change Password",
                    _passwordHelper.LastError ??
                    "Unable to change password.",
                    "OK");

                return;
            }

            await DisplayAlert(
                "Success",
                "Your password has been changed successfully!",
                "OK");

            NewPasswordEntry.Text = string.Empty;
            ConfirmPasswordEntry.Text = string.Empty;

            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[CHANGE PASSWORD ERROR] {ex}");

            await DisplayAlert(
                "Error",
                "Unable to update password. Please try again later.",
                "OK");
        }
        finally
        {
            _isSaving = false;
            SavePasswordButton.IsEnabled = true;
        }
    }

    private void OnToggleConfirmPasswordClicked(object sender, EventArgs e)
    {
        ConfirmPasswordEntry.IsPassword = !ConfirmPasswordEntry.IsPassword;
        if(sender is ImageButton button)
        {
            button.Source = ConfirmPasswordEntry.IsPassword
                ? "eye_off.png"
                : "eye.png";
        }
    }
}
