
using FreshFarm.Database;
using Microsoft.Maui.Storage;
using System.Diagnostics;

namespace MauiAppMVVMDEMO.Helper
{
    public class ChangePassword_Helper
    {
        public string? LastError { get; private set; }

        public async Task<bool> ChangePasswordAsync(
            string newPassword,
            string confirmPassword)
        {
            LastError = null;

            // STEP 1: New password validation
            if (string.IsNullOrWhiteSpace(newPassword))
            {
                LastError = "Please enter a new password.";
                return false;
            }

            // STEP 2: Confirm password validation
            if (string.IsNullOrWhiteSpace(confirmPassword))
            {
                LastError = "Please confirm your new password.";
                return false;
            }

            // STEP 3: Password matching validation
            if (!string.Equals(
                newPassword,
                confirmPassword,
                StringComparison.Ordinal))
            {
                LastError =
                    "New password and confirm password do not match.";

                return false;
            }

            // STEP 4: Get logged-in user's CredentialId
            string credentialId =
                Preferences.Get("CredentialId", string.Empty);

            if (string.IsNullOrWhiteSpace(credentialId))
            {
                LastError =
                    "Login session expired. Please login again.";

                return false;
            }

            try
            {
                var connHelper = new Conn_Helper();

                // STEP 5: Retrieve existing password
                const string checkSql = """
                    SELECT TOP (1) Pwd
                    FROM dbo.App_Credentials
                    WHERE Id = @CredentialId
                        AND Status = 1;
                    """;

                string? existingPassword =
                    await connHelper.QuerySingleOrDefaultAsync<string>(
                        checkSql,
                        new
                        {
                            CredentialId = credentialId
                        });

                if (existingPassword == null)
                {
                    LastError =
                        "Unable to find your active account. Please login again.";

                    return false;
                }

                // STEP 6: Check same as existing password
                if (string.Equals(
                    newPassword,
                    existingPassword,
                    StringComparison.Ordinal))
                {
                    LastError =
                        "Please choose a different password.";

                    return false;
                }

                // STEP 7: Update password
                const string updateSql = """
                    UPDATE dbo.App_Credentials
                    SET Pwd = @NewPassword
                    OUTPUT CONVERT(NVARCHAR(50), INSERTED.Id)
                    WHERE Id = @CredentialId
                        AND Status = 1;
                    """;

                string? updatedId =
                    await connHelper.QuerySingleOrDefaultAsync<string>(
                        updateSql,
                        new
                        {
                            CredentialId = credentialId,
                            NewPassword = newPassword
                        });

                if (string.IsNullOrWhiteSpace(updatedId))
                {
                    LastError =
                        "Unable to update password. Please try again later.";

                    return false;
                }

                Debug.WriteLine(
                    "[CHANGE PASSWORD] Password updated successfully.");

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    $"[CHANGE PASSWORD DATABASE ERROR] {ex}");

                LastError =
                    "Unable to update password. Please try again later.";

                return false;
            }
        }
    }
}
