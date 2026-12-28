using System;
using System.Collections.Generic;
using System.Text;

namespace MauiAppMVVMDEMO.Pages.ProductPages
{
    public class DeliveryData
    {
        public string ProductName { get; set; } = string.Empty;

        public string DeliveryDate { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public string Status { get; set; } = "Pending";

        public string OrderId { get; set; } = string.Empty;

        public string SubscriptionId { get; set; } = string.Empty;
    }
}
