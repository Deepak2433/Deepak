using System;
using System.Collections.Generic;
using System.Text;

namespace MauiAppMVVMDEMO.Pages.ProductPages
{
    public class SubscriptionData
    {
        public string ProductName { get; set; } = string.Empty;

        public int subscribe { get; set; }

        public string StartDate { get; set; } = string.Empty;

        public bool IsPaused { get; set; }

        public bool AdminPaused { get; set; }    

        public int StartDateQuantity { get; set; }

        public string Frequency { get; set; } = "Daily";

        public int SucceedingDayQuantity { get; set; }

        public List<DayOfWeek> CustomDays { get; set; } =
          new List<DayOfWeek>();

        public int CustomDayQuantity { get; set; }



    }
}
