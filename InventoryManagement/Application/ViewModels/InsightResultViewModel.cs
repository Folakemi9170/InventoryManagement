namespace InventoryManagement.ViewModels
{
    public class InsightResultViewModel
    {
        public string Title { get; set; }
        public string Summary { get; set; }
        public List<InsightRow> Rows { get; set; } = new();
    }

    public class InsightRow
    {
        public string Label { get; set; }
        public string SubLabel { get; set; }
        public string Value { get; set; }
        public string Badge { get; set; }
    }
}