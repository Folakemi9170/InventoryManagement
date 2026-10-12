using System.ComponentModel.DataAnnotations;

namespace InventoryManagement.ViewModels
{
    public class ForecastViewModel
    {
        public string ProductId { get; set; }
        public string ProductName { get; set; }
        public string Category { get; set; }
        public string Supplier { get; set; }
        public int LeadTimeDays { get; set; }
        public decimal UnitCost { get; set; }

        public decimal? AverageWeeklyDemand { get; set; }
        public decimal? AverageDailyDemand { get; set; }
        public decimal? SafetyStock { get; set; }
        public decimal? ReorderPoint { get; set; }
        public decimal? RecommendedOrderQty { get; set; }
        public string? ForecastMethod { get; set; }

        public decimal? CurrentStock { get; set; }
        public bool IsAlertActive { get; set; }
        public string StockStatusBadge => IsAlertActive ? "danger" : "success";

        public string? ABCClass { get; set; }
        public decimal? AnnualRevenue { get; set; }
        public decimal? RevenuePercentage { get; set; }

        // SSA fields
        public decimal? SSAPredictedDemand { get; set; }
        public decimal? SSAMAE { get; set; }
        public decimal? SSARMSE { get; set; }
        public decimal? SSAMAPE { get; set; }
        public bool? SSAModelTrained { get; set; }
        public DateTime? SSALastTrained { get; set; }

        // Baseline comparisons
        public decimal? SMAMAPE { get; set; }
        public decimal? ESMAPE { get; set; }
        public decimal? NaiveMAPE { get; set; }

        // NEW — Dynamic Safety Stock & Explainability
        public decimal? BaselineSafetyStock { get; set; }
        public string? ReorderRationale { get; set; }

        // NEW — Self-Correcting Feedback Loop
        public decimal? BlendWeightUsed { get; set; }
        public decimal? AdjustedBlendWeight { get; set; }
        public bool? DidStockOutOccur { get; set; }
        public bool? DidOverstockOccur { get; set; }
        public DateTime? LastFeedbackDate { get; set; }
    }
}