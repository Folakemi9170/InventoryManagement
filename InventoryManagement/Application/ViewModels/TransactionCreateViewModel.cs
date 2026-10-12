using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace InventoryManagement.ViewModels
{
    public class TransactionCreateViewModel
    {

        [Required(ErrorMessage = "Please select a product")]
        [Display(Name = "Product")]
        public string ProductId { get; set; }

        [Required]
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

        [Required]
        [Display(Name = "Stock Out for the Week?")]
        public bool StockoutOccurred { get; set; }

        [Display(Name = "Notes")]
        public string? Notes { get; set; }

        public List<SelectListItem> Products { get; set; } = new List<SelectListItem>();
        public decimal ClosingStock { get; set; }
    }
}