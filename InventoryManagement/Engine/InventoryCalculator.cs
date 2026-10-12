using InventoryManagement.Models;

namespace InventoryManagement.Engine
{
    public class InventoryCalculator
    {
        //Moving Average Demand
        public decimal CalculateMovingAverage(List<InventoryTransaction> transactions, int weeks = 12)
        {
            if (transactions == null || transactions.Count == 0)
                return 0;

            var relevant = transactions
                .OrderByDescending(t => t.TransactionDate)
                .Take(weeks)
                .ToList();

            if (!relevant.Any()) return 0;

            return relevant.Average(t => t.StockOut);
        }

        //Historical Demand Standard Deviation
        private decimal CalculateHistoricalStdDev(List<InventoryTransaction> transactions, int weeks = 12)
        {
            if (transactions == null || transactions.Count < 2)
                return 0;

            var weeklyDemand = transactions
                .OrderByDescending(t => t.TransactionDate)
                .Take(weeks)
                .Select(t => t.StockOut)
                .ToList();

            var avg = weeklyDemand.Average();
            var variance = weeklyDemand.Average(d => (d - avg) * (d - avg));
            return (decimal)Math.Sqrt((double)variance);
        }

        //Classical Safety Stock (historical-variance-based)
        public decimal CalculateSafetyStock(List<InventoryTransaction> transactions, int leadTimeDays, decimal zScore = 1.65m)
        {
            var stdDev = CalculateHistoricalStdDev(transactions);
            var leadTimeWeeks = leadTimeDays / 7m;
            if (leadTimeWeeks <= 0) leadTimeWeeks = 1;

            return zScore * stdDev * (decimal)Math.Sqrt((double)leadTimeWeeks);
        }

        //Dynamic, Forecast-Uncertainty-Aware Safety Stock
        public (decimal DynamicSafetyStock, decimal BaselineSafetyStock, decimal? ForecastStdDev, decimal HistoricalStdDev)
            CalculateDynamicSafetyStock(
                List<InventoryTransaction> transactions,
                int leadTimeDays,
                decimal? ssaLowerBoundNextWeek,
                decimal? ssaUpperBoundNextWeek,
                decimal? previousBlendWeight = null,   // From feedback loop
                decimal zScore = 1.65m,
                decimal defaultBlendWeight = 0.5m,
                decimal confidenceZ = 1.96m)
        {
            var historicalStdDev = CalculateHistoricalStdDev(transactions);
            var leadTimeWeeks = leadTimeDays / 7m;
            if (leadTimeWeeks <= 0) leadTimeWeeks = 1;

            var baselineSafetyStock = zScore * historicalStdDev * (decimal)Math.Sqrt((double)leadTimeWeeks);

            // No trained SSA model — fall back to classical
            if (!ssaLowerBoundNextWeek.HasValue || !ssaUpperBoundNextWeek.HasValue)
            {
                return (baselineSafetyStock, baselineSafetyStock, null, historicalStdDev);
            }

            // SSA-implied forecast standard deviation from confidence interval
            var intervalWidth = Math.Abs(ssaUpperBoundNextWeek.Value - ssaLowerBoundNextWeek.Value);
            var forecastStdDev = intervalWidth / (2m * confidenceZ);

            // Use feedback-tuned blend weight if available, else default
            var blendWeight = previousBlendWeight ?? defaultBlendWeight;
            blendWeight = Math.Clamp(blendWeight, 0.1m, 0.9m); // Keep within sensible bounds

            var blendedStdDev = (blendWeight * historicalStdDev) + ((1 - blendWeight) * forecastStdDev);
            var dynamicSafetyStock = zScore * blendedStdDev * (decimal)Math.Sqrt((double)leadTimeWeeks);

            return (dynamicSafetyStock, baselineSafetyStock, forecastStdDev, historicalStdDev);
        }

        // Self-Correcting Feedback Loop
        // After each reorder cycle, compare predicted vs actual and tune the
        // blend weight so the system learns how much to trust its own forecasts.
        public decimal CalculateAdjustedBlendWeight(
            decimal currentBlendWeight,
            decimal? actualDemand,           // What really happened
            decimal? forecastDemand,         // What SSA predicted
            decimal? safetyStockUsed,          // Buffer we held
            decimal? reorderPointUsed,         // ROP that triggered
            decimal? currentStockWhenOrdered)  // Stock level at reorder time
        {
            // Default: no change if we don't have data
            if (!actualDemand.HasValue || !forecastDemand.HasValue || !safetyStockUsed.HasValue)
                return Math.Clamp(currentBlendWeight, 0.1m, 0.9m);

            var forecastError = Math.Abs(actualDemand.Value - forecastDemand.Value);
            var bufferAdequacy = safetyStockUsed.Value > 0
                ? forecastError / safetyStockUsed.Value
                : 0;

            bool stockout = currentStockWhenOrdered.HasValue &&
                           currentStockWhenOrdered.Value <= 0;
            bool overstock = !stockout && bufferAdequacy < 0.3m; // Used < 30% of buffer

            var adjustment = 0m;

            if (stockout)
            {
                // Model was too confident (interval too narrow) — trust it LESS
                // Increase weight on historical variance (more conservative)
                adjustment = +0.15m;
            }
            else if (overstock)
            {
                // Model was too conservative (interval too wide) — trust it MORE
                // Decrease weight on historical variance (leaner buffer)
                adjustment = -0.10m;
            }
            else
            {
                // Buffer was about right — nudge toward center
                adjustment = (0.5m - currentBlendWeight) * 0.1m;
            }

            var newWeight = currentBlendWeight + adjustment;
            return Math.Clamp(newWeight, 0.1m, 0.9m);
        }

        //Reorder Point (ROP)
        public decimal CalculateReorderPoint(decimal avgWeeklyDemand, int leadTimeDays, decimal safetyStock)
        {
            var leadTimeWeeks = leadTimeDays / 7m;
            return (avgWeeklyDemand * leadTimeWeeks) + safetyStock;
        }

        //Economic Order Quantity (EOQ)
        public decimal CalculateEOQ(decimal annualDemand, decimal unitCost, decimal orderingCost = 5000m, decimal holdingRate = 0.25m)
        {
            if (annualDemand <= 0 || unitCost <= 0)
                return 0;

            var holdingCost = unitCost * holdingRate;
            return (decimal)Math.Sqrt((double)((2 * annualDemand * orderingCost) / holdingCost));
        }

        // ABC Analysis (cumulative)
        public List<(Product Product, string Class, decimal CumulativePct, decimal Revenue)> CalculateABCAnalysis(
            List<(Product Product, decimal Revenue)> productRevenues)
        {
            var sorted = productRevenues.OrderByDescending(p => p.Revenue).ToList();
            var totalRevenue = sorted.Sum(p => p.Revenue);
            var result = new List<(Product, string, decimal, decimal)>();
            decimal cumulative = 0;

            foreach (var item in sorted)
            {
                cumulative += item.Revenue;
                var cumulativePct = totalRevenue > 0 ? cumulative / totalRevenue : 0;
                var cls = cumulativePct <= 0.80m ? "A" : cumulativePct <= 0.95m ? "B" : "C";
                result.Add((item.Product, cls, cumulativePct, item.Revenue));
            }

            return result;
        }

        //Explainable Reorder Rationale
        public string GenerateReorderRationale(
            decimal dynamicSafetyStock,
            decimal baselineSafetyStock,
            decimal? forecastStdDev,
            bool ssaModelAvailable,
            decimal? blendWeightUsed = null,
            decimal? adjustedBlendWeight = null)
        {
            if (!ssaModelAvailable || !forecastStdDev.HasValue)
            {
                return "Safety stock is based on historical demand variability only. " +
                       "No trained forecasting model is yet available for this product.";
            }

            if (baselineSafetyStock <= 0)
            {
                return "Safety stock is based on forecasting model confidence, as insufficient " +
                       "historical variance data was available for this product.";
            }

            var pctChange = ((dynamicSafetyStock - baselineSafetyStock) / baselineSafetyStock) * 100m;

            // Feedback loop active — mention the learning
            if (adjustedBlendWeight.HasValue && blendWeightUsed.HasValue &&
                Math.Abs(adjustedBlendWeight.Value - blendWeightUsed.Value) > 0.05m)
            {
                var direction = adjustedBlendWeight.Value > blendWeightUsed.Value
                    ? "increased reliance on historical variance"
                    : "increased reliance on model confidence";

                if (pctChange > 10m)
                {
                    return $"Safety stock increased {pctChange:F0}% above baseline. " +
                           $"The system {direction} after detecting the previous buffer was insufficient. " +
                           $"Forecast model shows widened confidence for this product.";
                }
                if (pctChange < -10m)
                {
                    return $"Safety stock reduced {Math.Abs(pctChange):F0}% below baseline. " +
                           $"The system {direction} after detecting excess buffer. " +
                           $"Forecast model is more confident in this product's demand pattern.";
                }
                return $"Safety stock adjusted based on learned feedback. " +
                       $"The system {direction} to better match this product's actual demand behavior.";
            }

            // No feedback yet — standard explanation
            if (pctChange > 10m)
            {
                return $"Safety stock set {pctChange:F0}% above historical baseline " +
                       "because the forecasting model's confidence interval has widened  " +
                       "recent demand patterns for this product are harder to predict.";
            }

            if (pctChange < -10m)
            {
                return $"Safety stock set {Math.Abs(pctChange):F0}% below historical baseline " +
                       "because the forecasting model is more confident in this product's " +
                       "demand pattern than historical variability alone would suggest.";
            }

            return "Safety stock is consistent with historical demand variability. " +
                   "The forecasting model shows stable prediction confidence for this product.";
        }
    }
}