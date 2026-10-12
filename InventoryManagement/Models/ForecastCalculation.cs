using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManagement.Models
{
    public class ForecastCalculation
    {
        [Key]
        public int CalculationId { get; set; }

        public string ProductId { get; set; }
        [ForeignKey("ProductId")]
        public Product Product { get; set; }

        public DateTime CalculationDate { get; set; } = DateTime.Now;
        public decimal? AverageWeeklyDemand { get; set; }
        public decimal? AverageDailyDemand { get; set; }
        public decimal? ReorderPoint { get; set; }
        public decimal? RecommendedOrderQty { get; set; }
        public decimal? SafetyStock { get; set; }
        public string? ForecastMethod { get; set; }
        public string? ABCClass { get; set; }
        public decimal? AnnualRevenue { get; set; }
        public decimal? RevenuePercentage { get; set; }

        public decimal? SSAPredictedDemand { get; set; }
        public decimal? SSAMAE { get; set; }
        public decimal? SSARMSE { get; set; }
        public decimal? SSAMAPE { get; set; }
        public bool? SSAModelTrained { get; set; }
        public DateTime? SSALastTrained { get; set; }

        public decimal? SMAMAPE { get; set; }
        public decimal? ESMAPE { get; set; }
        public decimal? NaiveMAPE { get; set; }

        //Forecast-Uncertainty-Aware Reorder Engine
        public decimal? SSALowerBoundNextWeek { get; set; }
        public decimal? SSAUpperBoundNextWeek { get; set; }
        public decimal? BaselineSafetyStock { get; set; }
        public string? ReorderRationale { get; set; }

        //Self-Correcting Feedback Loop
        public decimal? BlendWeightUsed { get; set; }        // What weight was used last time
        public decimal? ForecastStdDevUsed { get; set; }     // The model's implied std dev
        public bool? DidStockOutOccur { get; set; }          // True if we ran out before reorder
        public bool? DidOverstockOccur { get; set; }         // True if we had excess inventory
        public decimal? ActualDemandVsForecast { get; set; } // Real demand minus forecast
        public decimal? AdjustedBlendWeight { get; set; }    // Auto-tuned weight for next cycle
        public DateTime? LastFeedbackDate { get; set; }      // When feedback was last applied
    }
}