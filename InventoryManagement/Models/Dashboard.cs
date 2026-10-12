namespace InventoryManagement.Models
{
    public class Dashboard
    {
        public int CriticalStockCount { get; set; }
        public int ReorderCount { get; set; }
        public int NormalStockCount { get; set; }
        public int OverstockCount { get; set; }

        public List<ReorderAlertViewModel> ReorderAlerts { get; set; }
        public List<ExpiryAlertViewModel> ExpiryAlerts { get; set; }

        public int ABC_A_Count { get; set; }
        public int ABC_B_Count { get; set; }
        public int ABC_C_Count { get; set; }
        public decimal ABC_A_RevenuePct { get; set; }
        public decimal ABC_B_RevenuePct { get; set; }
        public decimal ABC_C_RevenuePct { get; set; }

        public List<string> WeekLabels { get; set; }
        public List<decimal> WeeklySales { get; set; }

        public class ReorderAlertViewModel
        {
            public string ProductName { get; set; }
            public decimal CurrentStock { get; set; }
            public decimal ReorderPoint { get; set; }
            public decimal RecommendedQty { get; set; }
            public string Status { get; set; }
        }

        public class ExpiryAlertViewModel
        {
            public string ProductName { get; set; }
            public int DaysUntilExpiry { get; set; }
        }
    }
}
