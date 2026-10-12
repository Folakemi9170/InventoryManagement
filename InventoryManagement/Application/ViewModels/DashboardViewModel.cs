namespace InventoryManagement.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalProducts { get; set; }
        public int LowStockCount { get; set; }
        public int StockoutsThisWeek { get; set; }
        public int TotalTransactions { get; set; }

        public List<string> ProductNames { get; set; } = new();
        public List<decimal> ClosingStocks { get; set; } = new();
        public List<int> StockoutCounts { get; set; } = new();
        public List<decimal> TotalStockOut { get; set; } = new();

        public List<ReorderAlertViewModel> ReorderAlerts { get; set; } = new();
    }

    public class ReorderAlertViewModel
    {
        public string ProductName { get; set; }
        public decimal CurrentStock { get; set; }
        public decimal ReorderPoint { get; set; }
        public decimal RecommendedOrderQty { get; set; }
    }
}