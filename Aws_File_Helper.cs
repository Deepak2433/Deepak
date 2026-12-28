using System;
using System.Collections.Generic;
using System.Text;

namespace MauiAppMVVMDEMO.Helper
{
    public static class Aws_File_Helper
    {
        public static async Task<string> Get_Json_Str(string filename)
        {
            string s3Url = "https://glintminds.s3.ap-south-1.amazonaws.com/Dairy/" + filename + ".json";
            return await DownloadJsonAsync(s3Url);
        }

        public static async Task<string> DownloadJsonAsync(string s3Url)
        {
            try
            {
                using var http = new HttpClient();
                http.Timeout = TimeSpan.FromSeconds(30);

                using var response = await http.GetAsync(s3Url);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (Exception ex)
            {
                throw new HttpRequestException("Could not download the online product data.", ex);
            }
        }

    }
}
