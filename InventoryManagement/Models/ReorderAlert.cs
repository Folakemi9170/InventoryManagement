using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManagement.Models
{
    public class ReorderAlert
    {
        [Key]
        public int AlertId { get; set; }

        public string ProductId { get; set; }
        [ForeignKey("ProductId")]
        public Product Product { get; set; }

        public DateTime AlertDate { get; set; } = DateTime.Now;
        public string AlertType { get; set; }
        public decimal? CurrentStock { get; set; }
        public decimal? RecommendedQty { get; set; }
        public string Message { get; set; }
        public bool IsResolved { get; set; } = false;
    }
}
