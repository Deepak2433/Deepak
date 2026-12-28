using System.Text.Json;

namespace MauiAppMVVMDEMO.Common;

public static class RefundReplacementHelper
{
    private const string StorageKey = "refund_replacement_json";

    public const string ProductDamagedReason = "Product Damaged";
    public const string ProductSpoiledReason = "Product Spoiled";
    public const string WrongProductReason = "Wrong Product";
    public const string ProductMissingReason = "Product Missing";
    public const string OtherReason = "Other";

    public const string RefundResolution = "Refund";
    public const string ReplacementResolution = "Replacement";

    public const string UnderReviewStatus = "Under Review";
    public const string ApprovedStatus = "Approved";
    public const string RejectedStatus = "Rejected";
    public const string CompletedStatus = "Completed";

    public static List<RefundReplacementData> GetRequests()
    {
        try
        {
            string json =
                Preferences.Get(
                    StorageKey,
                    string.Empty);

            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<RefundReplacementData>();
            }

            List<RefundReplacementData>? requests =
                JsonSerializer.Deserialize<
                    List<RefundReplacementData>>(
                        json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

            return requests ??
                   new List<RefundReplacementData>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT GET ERROR: {ex}");

            return new List<RefundReplacementData>();
        }
    }

    private static bool SaveRequests(
        List<RefundReplacementData> requests)
    {
        try
        {
            string json =
                JsonSerializer.Serialize(
                    requests,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

            Preferences.Set(
                StorageKey,
                json);

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT SAVE ERROR: {ex}");

            return false;
        }
    }

    public static bool AddRequest(
        RefundReplacementData request)
    {
        try
        {
            List<RefundReplacementData> requests =
                GetRequests();

            requests.Add(request);

            return SaveRequests(requests);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT ADD ERROR: {ex}");

            return false;
        }
    }

    public static RefundReplacementData? GetRequest(
        string requestId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                return null;
            }

            return GetRequests()
                .FirstOrDefault(
                    x =>
                        string.Equals(
                            x.RequestId,
                            requestId,
                            StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT FIND ERROR: {ex}");

            return null;
        }
    }

    public static List<RefundReplacementData>
        GetRequestsForOrder(
            string orderId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(orderId))
            {
                return new List<RefundReplacementData>();
            }

            return GetRequests()
                .Where(
                    x =>
                        string.Equals(
                            x.OrderId,
                            orderId,
                            StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT ORDER ERROR: {ex}");

            return new List<RefundReplacementData>();
        }
    }

    public static RefundReplacementData?
        GetRequestForProduct(
            string orderId,
            string productName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(productName))
            {
                return null;
            }

            return GetRequests()
                .FirstOrDefault(
                    x =>
                        string.Equals(
                            x.OrderId,
                            orderId,
                            StringComparison.OrdinalIgnoreCase)
                        &&
                        string.Equals(
                            x.ProductName,
                            productName,
                            StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT PRODUCT FIND ERROR: {ex}");

            return null;
        }
    }

    public static bool DeleteRequest(
        string requestId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                return false;
            }

            List<RefundReplacementData> requests =
                GetRequests();

            RefundReplacementData? request =
                requests.FirstOrDefault(
                    x =>
                        string.Equals(
                            x.RequestId,
                            requestId,
                            StringComparison.OrdinalIgnoreCase));

            if (request == null)
            {
                return false;
            }

            requests.Remove(request);

            return SaveRequests(requests);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"REFUND/REPLACEMENT DELETE ERROR: {ex}");

            return false;
        }
    }

    public static string GenerateRequestId()
    {
        return
            $"RR{DateTime.Now:yyyyMMddHHmmssfff}";
    }
}

public class RefundReplacementData
{
    public string RequestId { get; set; } =
        string.Empty;

    public string OrderId { get; set; } =
        string.Empty;

    public string ProductName { get; set; } =
        string.Empty;

    public string Unit { get; set; } =
        string.Empty;

    public int Quantity { get; set; }

    public string Reason { get; set; } =
        string.Empty;

    public string Description { get; set; } =
        string.Empty;

    public List<string> Images { get; set; } =
        new();

    public string Resolution { get; set; } =
        string.Empty;

    public string Status { get; set; } =
        RefundReplacementHelper.UnderReviewStatus;

    public string RequestedDate { get; set; } =
        string.Empty;

    public string CompletedDate { get; set; } =
        string.Empty;

    public decimal RefundAmount { get; set; }

    public string ReplacementDeliveryDate { get; set; } =
        string.Empty;
}