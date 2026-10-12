using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManagement.Models
{
    public class InventoryTransaction
    {
        [Key]
        public int TransactionId { get; set; }

        [Required(ErrorMessage = "Please select a product")]
        [Display(Name = "Product")]
        public string ProductId { get; set; }
        [ForeignKey("ProductId")]
        public Product Product { get; set; }

        [Range(1, 52, ErrorMessage = "Week number must be between 1 and 52")]
        [Display(Name = "Week Number")]
        public int WeekNumber { get; set; }

        [Required(ErrorMessage = "Week starting date is required")]
        [Display(Name = "Week Starting Date (Monday)")]
        [DataType(DataType.Date)]
        public DateTime TransactionDate { get; set; }

        [Required(ErrorMessage = "Opening stock is required")]
        [Range(0, double.MaxValue, ErrorMessage = "Must be 0 or greater")]
        [Display(Name = "Opening Stock")]
        public decimal OpeningStock { get; set; }

        [Required(ErrorMessage = "Stock in is required")]
        [Range(0, double.MaxValue, ErrorMessage = "Must be 0 or greater")]
        [Display(Name = "Stock In (Received)")]
        public decimal StockIn { get; set; }

        [Required(ErrorMessage = "Stock out is required")]
        [Range(0, double.MaxValue, ErrorMessage = "Must be 0 or greater")]
        [Display(Name = "Stock Out / Sold")]
        public decimal StockOut { get; set; }

        [Display(Name = "Closing Stock")]
        public decimal ClosingStock { get; set; }
        
        [Display(Name = "Stock Out for the Week?")]
        public bool StockoutOccurred { get; set; }

        public string? Notes { get; set; }

        [Display(Name = "Recorded At")]
        public DateTime RecordedAt { get; set; } = DateTime.Now;

        [Display(Name = "Last Modified")]
        public DateTime LastModifiedAt { get; set; } = DateTime.Now;
    }
}
