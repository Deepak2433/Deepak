using FreshFarm.Database;
using Microsoft.Data.SqlClient;
using Microsoft.Maui.Storage;
using System.Diagnostics;

namespace MauiAppMVVMDEMO.Helper
{
    public class Login_Helper
    {
        public string? LastError { get; private set; }

        // Stores the authenticated user's application role
        public int? LoggedInAppRoleId { get; private set; }

        private class LoginRecord
        {
            public string? Id { get; set; }
            public string? Name { get; set; }
            public string? Password { get; set; }
            public int? Status { get; set; }
            public string? RoleId { get; set; }
            public string? RoleName { get; set; }
            public int? AppRoleId { get; set; }
        }

        // Validate username and password
        public bool User_Validation(
            string? username,
            string? password)
        {
            LastError = null;

            if (string.IsNullOrWhiteSpace(username))
            {
                LastError = "Please enter your username.";
                return false;
            }

            if (string.IsNullOrEmpty(password))
            {
                LastError = "Please enter your password.";
                return false;
            }

            return true;
        }

        // Authenticate user
        public async Task<bool> ValidateUserAsync(
            string? username,
            string? password)
        {
            LastError = null;
            LoggedInAppRoleId = null;

            if (!User_Validation(username, password))
                return false;

            const string sql = """
                SELECT TOP (1)
                    m.Id,
                    m.Name,
                    ac.Pwd AS Password,
                    TRY_CONVERT(INT, ac.Status) AS Status,
                    ac.RoleId,
                    r.RoleName,
                    ac.AppRoleId
                FROM dbo.Masters AS m
                INNER JOIN dbo.App_Credentials AS ac
                    ON ac.Id = m.Id
                LEFT JOIN dbo.Roles AS r
                    ON r.RoleId = TRY_CONVERT(INT, ac.RoleId)
                WHERE m.Name COLLATE Latin1_General_100_CS_AS = @Username;
                """;

            try
            {
                var result = await new Conn_Helper()
                    .QuerySingleOrDefaultAsync<LoginRecord>(
                        sql,
                        new
                        {
                            Username = username
                        });

                // Check username
                if (result == null)
                {
                    LastError = "Username not found. Please check your username.";
                    return false;
                }

                // Check password
                if (!string.Equals(
                    result.Password,
                    password,
                    StringComparison.Ordinal))
                {
                    LastError = "Incorrect password. Please try again.";
                    return false;
                }

                // Check account status
                if (result.Status != 1)
                {
                    LastError = "Your account is inactive. Please contact the administrator.";
                    return false;
                }

                // Check application role
                if (result.AppRoleId != 1 && result.AppRoleId != 2)
                {
                    LastError = "Your account does not have a valid application role.";
                    return false;
                }

                // Save authenticated role
                LoggedInAppRoleId = result.AppRoleId;

                // Save login session
                string masterId = result.Id ?? string.Empty;
                string userName = result.Name ?? string.Empty;
                string roleId = result.RoleId ?? string.Empty;
                string roleName = result.RoleName ?? string.Empty;

                string sessionId = Guid.NewGuid().ToString();

                Preferences.Set("IsLoggedIn", true);
                Preferences.Set("CredentialId", masterId);
                Preferences.Set("UserName", userName);
                Preferences.Set("RoleId", roleId);
                Preferences.Set("UserRole", roleName);
                Preferences.Set("SessionId", sessionId);
                Preferences.Set("AppRoleId", result.AppRoleId.Value);

                Debug.WriteLine("[LOGIN] Login successful.");
                Debug.WriteLine($"[LOGIN] CredentialId: {masterId}");
                Debug.WriteLine($"[LOGIN] UserName: {userName}");
                Debug.WriteLine($"[LOGIN] AppRoleId: {result.AppRoleId}");

                return true;
            }
            catch (SqlException ex)
            {
                LastError = "Unable to connect to the database. Please try again later.";

                Debug.WriteLine($"[LOGIN SQL ERROR] {ex}");

                return false;
            }
            catch (Exception ex)
            {
                LastError = "Something went wrong during login. Please try again.";

                Debug.WriteLine($"[LOGIN ERROR] {ex}");

                return false;
            }
        }

        // Check login status
        public bool IsUserLoggedIn()
        {
            return Preferences.Get("IsLoggedIn", false);
        }

        // Logout
        public void Logout()
        {
            Preferences.Remove("IsLoggedIn");
            Preferences.Remove("CredentialId");
            Preferences.Remove("UserName");
            Preferences.Remove("RoleId");
            Preferences.Remove("UserRole");
            Preferences.Remove("SessionId");
            Preferences.Remove("AppRoleId");

            LoggedInAppRoleId = null;
        }
    }
}