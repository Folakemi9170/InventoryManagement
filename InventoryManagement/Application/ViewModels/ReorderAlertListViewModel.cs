namespace InventoryManagement.Application.ViewModels
{
    public class ReorderAlertListViewModel
    {
        public int AlertId { get; set; }
        public string ProductId { get; set; }
        public string ProductName { get; set; }
        public string AlertType { get; set; }
        public decimal? CurrentStock { get; set; }
        public decimal? ReorderPoint { get; set; }
        public decimal? RecommendedQty { get; set; }
        public string Message { get; set; }
        public DateTime AlertDate { get; set; }
        public bool IsResolved { get; set; }

        public string StatusBadge => IsResolved ? "success" : "danger";
        public string StatusLabel => IsResolved ? "Resolved" : "Active";
    }
}
