namespace InventoryManagement.Models
{
    public class Product
    {
        public string ProductId { get; set; }
        public string ProductName { get; set; }
        public string Category { get; set; }
        public string Unit { get; set; }
        public decimal UnitCost { get; set; }
        public decimal SellingPrice { get; set; }
        public string Supplier { get; set; }
        public int LeadTimeDays { get; set; }
        public int? ShelfLifeDays { get; set; }
        public bool IsPerishable { get; set; }
        public decimal? ReorderLevel { get; set; }
        public decimal? SafetyStock { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}
