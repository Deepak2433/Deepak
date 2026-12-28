using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Globalization;

namespace MauiAppMVVMDEMO.Pages;

public partial class ProfileDetailsPage : ContentPage
{
    private readonly Conn_Helper _connHelper;

    private readonly string _profileId;

    private bool _isLoaded;
    private bool _birthdayChanged;
    private bool _isSettingBirthday;

    // Profile data returned from SQL Server.
    private sealed class ProfileRecord
    {
        public string? FirstName { get; set; }

        public string? LastName { get; set; }

        public string? MobileNumber { get; set; }

        public string? EmailAddress { get; set; }

        public string? Birthday { get; set; }
    }

    public ProfileDetailsPage()
    {
        InitializeComponent();

        // Initialize database helper.
        _connHelper = new Conn_Helper();

        // Get currently logged-in user's ID.
        _profileId = Preferences.Get(
            "CredentialId",
            string.Empty);

        Loaded += ProfileDetailsPage_Loaded;
    }

    // ==========================================
    // PAGE LOADED
    // ==========================================

    private async void ProfileDetailsPage_Loaded(
        object? sender,
        EventArgs e)
    {
        if (_isLoaded)
            return;

        if (string.IsNullOrWhiteSpace(_profileId))
        {
            await DisplayAlert(
                "Login Required",
                "Please log in again to view your profile.",
                "OK");

            return;
        }

        await LoadProfileDataAsync();
    }

    // ==========================================
    // LOAD PROFILE DETAILS
    // ==========================================

    private async Task LoadProfileDataAsync()
    {
        try
        {
            const string sql = @"
                SELECT TOP (1)
                    [First_Name] AS FirstName,
                    [Last_Name] AS LastName,
                    [Mobile_Number] AS MobileNumber,
                    [Email_Address] AS EmailAddress,
                    [Birthday] AS Birthday
                FROM dbo.MasterProfileData
                WHERE [id] = @ProfileId;";

            // Execute SELECT using Conn_Helper + Dapper.
            ProfileRecord? profile =
                await _connHelper.QuerySingleOrDefaultAsync<ProfileRecord>(
                    sql,
                    new
                    {
                        ProfileId = _profileId
                    });

            if (profile != null)
            {
                FirstNameEntry.Text =
                    profile.FirstName ?? string.Empty;

                LastNameEntry.Text =
                    profile.LastName ?? string.Empty;

                MobileEntry.Text =
                    profile.MobileNumber ?? string.Empty;

                EmailAddressEntry.Text =
                    profile.EmailAddress ?? string.Empty;

                string birthday =
                    profile.Birthday ?? string.Empty;

                _isSettingBirthday = true;

                if (!string.IsNullOrWhiteSpace(birthday))
                {
                    if (DateTime.TryParse(
                        birthday,
                        out DateTime parsedBirthday))
                    {
                        BirthdayPicker.Date =
                            parsedBirthday.Date;

                        _birthdayChanged = true;
                    }
                    else
                    {
                        string[] formats =
                        {
                            "dd/MM/yyyy",
                            "d/M/yyyy",
                            "yyyy-MM-dd",
                            "MM/dd/yyyy"
                        };

                        if (DateTime.TryParseExact(
                            birthday,
                            formats,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out parsedBirthday))
                        {
                            BirthdayPicker.Date =
                                parsedBirthday.Date;

                            _birthdayChanged = true;
                        }
                        else
                        {
                            await DisplayAlert(
                                "Birthday",
                                "The saved birthday could not be " +
                                "recognized. Please select it again.",
                                "OK");
                        }
                    }
                }

                _isSettingBirthday = false;
            }
            else
            {
                // No profile exists yet.
                // Save button will insert a new record.

                FirstNameEntry.Text = string.Empty;
                LastNameEntry.Text = string.Empty;
                MobileEntry.Text = string.Empty;
                EmailAddressEntry.Text = string.Empty;

                _birthdayChanged = false;
            }

            _isLoaded = true;
        }
        catch (Exception ex)
        {
            _isSettingBirthday = false;

            Debug.WriteLine(
                $"[PROFILE LOAD ERROR] {ex}");

            await DisplayAlert(
                "Profile Error",
                $"Could not load profile details: {ex.Message}",
                "OK");
        }
    }

    // ==========================================
    // BIRTHDAY PICKER
    // ==========================================

    private void BirthdayPicker_DateSelected(
        object? sender,
        DateChangedEventArgs e)
    {
        if (!_isSettingBirthday)
            _birthdayChanged = true;
    }

    // ==========================================
    // BACK BUTTON
    // ==========================================

    private async void Back_Tapped(
        object sender,
        EventArgs e)
    {
        await Navigation.PopAsync();
    }

    // ==========================================
    // SAVE PROFILE DETAILS
    // ==========================================

    private async void SavedChanges_Clicked(
        object sender,
        EventArgs e)
    {
        string firstName =
            FirstNameEntry.Text?.Trim() ?? string.Empty;

        string lastName =
            LastNameEntry.Text?.Trim() ?? string.Empty;

        string mobile =
            MobileEntry.Text?.Trim() ?? string.Empty;

        string email =
            EmailAddressEntry.Text?.Trim() ?? string.Empty;

        // First name validation.
        if (string.IsNullOrWhiteSpace(firstName))
        {
            await DisplayAlert(
                "Required",
                "Please enter your first name.",
                "OK");

            return;
        }

        // User ID validation.
        if (string.IsNullOrWhiteSpace(_profileId))
        {
            await DisplayAlert(
                "Login Required",
                "Your account ID is missing. Please log in again.",
                "OK");

            return;
        }

        // Email validation.
        if (!string.IsNullOrWhiteSpace(email) &&
            !Regex.IsMatch(
                email,
                @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            await DisplayAlert(
                "Invalid Email",
                "Please enter a valid email address.",
                "OK");

            return;
        }

        try
        {
            const string sql = @"
                IF EXISTS
                (
                    SELECT 1
                    FROM dbo.MasterProfileData
                    WHERE [id] = @ProfileId
                )
                BEGIN
                    UPDATE dbo.MasterProfileData
                    SET
                        [First_Name] = @FirstName,
                        [Last_Name] = @LastName,
                        [Mobile_Number] = @MobileNumber,
                        [Email_Address] = @EmailAddress,
                        [Birthday] = @Birthday
                    WHERE [id] = @ProfileId;
                END
                ELSE
                BEGIN
                    INSERT INTO dbo.MasterProfileData
                    (
                        [id],
                        [First_Name],
                        [Last_Name],
                        [Mobile_Number],
                        [Email_Address],
                        [Birthday]
                    )
                    VALUES
                    (
                        @ProfileId,
                        @FirstName,
                        @LastName,
                        @MobileNumber,
                        @EmailAddress,
                        @Birthday
                    );
                END;";


            // Preserve the existing birthday format (dd/MM/yyyy).
            DateTime? selectedBirthday = BirthdayPicker.Date;

            string birthdayText = selectedBirthday.HasValue
                ? selectedBirthday.Value.ToString(
                    "dd/MM/yyyy",
                    CultureInfo.InvariantCulture)
                : string.Empty;

            // Execute INSERT or UPDATE through Conn_Helper.
            int affectedRows =
                await _connHelper.ExecuteAsync(
                    sql,
                    new
                    {
                        ProfileId = _profileId,

                        FirstName = firstName,

                        LastName =
                            string.IsNullOrWhiteSpace(lastName)
                                ? null
                                : lastName,

                        MobileNumber =
                            string.IsNullOrWhiteSpace(mobile)
                                ? null
                                : mobile,

                        EmailAddress =
                            string.IsNullOrWhiteSpace(email)
                                ? null
                                : email,

                        Birthday = birthdayText
                    });

            // Update existing application Preferences.
            Preferences.Set("FirstName", firstName);

            Preferences.Set("LastName", lastName);

            await DisplayAlert(
                "Success",
                "Your profile details have been saved.",
                "OK");

            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                $"[PROFILE SAVE ERROR] {ex}");

            await DisplayAlert(
                "Save Failed",
                $"Could not save profile details: {ex.Message}",
                "OK");
        }
    }
}