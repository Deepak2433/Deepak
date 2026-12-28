using System;
using System.Collections.Generic;
using System.Text;

namespace MauiAppMVVMDEMO.Pages.Common
{
    public class PauseData
    {
        public string ProductName { get; set; } = string.Empty;

        public List<string> PauseDates { get; set; } =
            new List<string>();
    }
}
