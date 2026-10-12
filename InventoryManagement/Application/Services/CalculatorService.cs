using InventoryManagement.Application.Interfaces;
using InventoryManagement.Engine;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;

namespace InventoryManagement.Application.Services
{
    public class CalculatorService : ICalculatorService
    {
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly IRepository<Product> _productRepository;
        private readonly IRepository<ForecastCalculation> _forecastRepository;
        private readonly IRepository<ReorderAlert> _reorderAlertRepository;
        private readonly InventoryCalculator _calculator;

        public CalculatorService(
            IRepository<InventoryTransaction> transactionRepository,
            IRepository<Product> productRepository,
            IRepository<ForecastCalculation> forecastRepository,
            IRepository<ReorderAlert> reorderAlertRepository)
        {
            _transactionRepository = transactionRepository;
            _productRepository = productRepository;
            _forecastRepository = forecastRepository;
            _reorderAlertRepository = reorderAlertRepository;
            _calculator = new InventoryCalculator();
        }

        #region Alert Management

        private async Task UpdateReorderAlertAsync(
            string productId, InventoryTransaction latest, decimal reorderPoint, decimal eoq)
        {
            var existingAlert = (await _reorderAlertRepository.FindAsync(
                a => a.ProductId == productId))
                .OrderByDescending(a => a.AlertDate)
                .FirstOrDefault();

            bool needsReorder = latest.ClosingStock <= reorderPoint;

            if (needsReorder)
            {
                if (existingAlert == null)
                {
                    await _reorderAlertRepository.AddAsync(new ReorderAlert
                    {
                        ProductId = productId,
                        AlertDate = DateTime.Now,
                        AlertType = "Below Reorder Point",
                        CurrentStock = latest.ClosingStock,
                        RecommendedQty = eoq,
                        Message = $"Stock ({latest.ClosingStock:F0}) below ROP ({reorderPoint:F0}). Order {eoq:F0} units.",
                        IsResolved = false
                    });
                }
                else
                {
                    existingAlert.IsResolved = false;
                    existingAlert.AlertDate = DateTime.Now;
                    existingAlert.CurrentStock = latest.ClosingStock;
                    existingAlert.RecommendedQty = eoq;
                    existingAlert.Message = $"Stock ({latest.ClosingStock:F0}) below ROP ({reorderPoint:F0}). Order {eoq:F0} units.";
                    await _reorderAlertRepository.UpdateAsync(existingAlert);
                }
            }
            else if (existingAlert != null && !existingAlert.IsResolved)
            {
                existingAlert.IsResolved = true;
                await _reorderAlertRepository.UpdateAsync(existingAlert);
            }
        }

        #endregion

        #region Feedback Loop

        private void ApplyFeedbackLoop(ForecastCalculation forecast, List<InventoryTransaction> transactions)
        {
            // Need at least 2 data points to compare: what we predicted vs what happened
            if (!forecast.SSAPredictedDemand.HasValue || transactions.Count < 2)
                return;

            // Get the most recent actual demand (last week's stock out)
            var lastWeekActual = transactions
                .OrderByDescending(t => t.TransactionDate)
                .FirstOrDefault()?.StockOut;

            if (!lastWeekActual.HasValue)
                return;

            // Get stock level when the last reorder would have triggered
            var secondLast = transactions
                .OrderByDescending(t => t.TransactionDate)
                .Skip(1)
                .FirstOrDefault();

            var currentBlend = forecast.BlendWeightUsed ?? 0.5m;

            var adjustedBlend = _calculator.CalculateAdjustedBlendWeight(
                currentBlend,
                (decimal)lastWeekActual.Value,
                forecast.SSAPredictedDemand,
                forecast.SafetyStock,
                forecast.ReorderPoint,
                secondLast?.ClosingStock);

            forecast.AdjustedBlendWeight = adjustedBlend;
            forecast.ActualDemandVsForecast = (decimal)lastWeekActual.Value - forecast.SSAPredictedDemand;
            forecast.DidStockOutOccur = secondLast?.ClosingStock <= 0;
            forecast.DidOverstockOccur = !forecast.DidStockOutOccur.GetValueOrDefault() &&
                forecast.SafetyStock.HasValue &&
                Math.Abs((decimal)lastWeekActual.Value - forecast.SSAPredictedDemand.Value) < forecast.SafetyStock.Value * 0.3m;
            forecast.LastFeedbackDate = DateTime.Now;
        }

        #endregion

        public async Task RunAnalysisForProductAsync(string productId)
        {
            var products = await _productRepository.GetAllAsync();
            var product = products.FirstOrDefault(p => p.ProductId == productId);
            if (product == null) return;

            var transactions = await _transactionRepository.FindAsync(t => t.ProductId == productId);
            if (!transactions.Any()) return;

            var existing = (await _forecastRepository.FindAsync(f => f.ProductId == productId)).FirstOrDefault();

            // Read SSA bounds and feedback state
            decimal? ssaLower = existing?.SSALowerBoundNextWeek;
            decimal? ssaUpper = existing?.SSAUpperBoundNextWeek;
            bool ssaAvailable = existing?.SSAModelTrained == true;
            decimal? previousBlend = existing?.AdjustedBlendWeight ?? existing?.BlendWeightUsed;

            var avgWeeklyDemand = _calculator.CalculateMovingAverage(transactions.ToList());
            var avgDailyDemand = avgWeeklyDemand / 7;

            var (dynamicSafetyStock, baselineSafetyStock, forecastStdDev, _) =
                _calculator.CalculateDynamicSafetyStock(
                    transactions.ToList(),
                    product.LeadTimeDays,
                    ssaLower,
                    ssaUpper,
                    previousBlend);

            var reorderPoint = _calculator.CalculateReorderPoint(avgWeeklyDemand, product.LeadTimeDays, dynamicSafetyStock);
            var annualDemand = avgWeeklyDemand * 52;
            var eoq = _calculator.CalculateEOQ(annualDemand, product.UnitCost);

            var rationale = _calculator.GenerateReorderRationale(
                dynamicSafetyStock,
                baselineSafetyStock,
                forecastStdDev,
                ssaAvailable,
                previousBlend,
                existing?.AdjustedBlendWeight);

            if (existing == null)
            {
                await _forecastRepository.AddAsync(new ForecastCalculation
                {
                    ProductId = productId,
                    AverageWeeklyDemand = avgWeeklyDemand,
                    AverageDailyDemand = avgDailyDemand,
                    SafetyStock = dynamicSafetyStock,
                    BaselineSafetyStock = baselineSafetyStock,
                    ReorderRationale = rationale,
                    ReorderPoint = reorderPoint,
                    RecommendedOrderQty = eoq,
                    ForecastMethod = "Moving Average",
                    BlendWeightUsed = previousBlend ?? 0.5m,
                    ForecastStdDevUsed = forecastStdDev,
                    CalculationDate = DateTime.Now
                });
            }
            else
            {
                existing.AverageWeeklyDemand = avgWeeklyDemand;
                existing.AverageDailyDemand = avgDailyDemand;
                existing.SafetyStock = dynamicSafetyStock;
                existing.BaselineSafetyStock = baselineSafetyStock;
                existing.ReorderRationale = rationale;
                existing.ReorderPoint = reorderPoint;
                existing.RecommendedOrderQty = eoq;
                existing.ForecastMethod = "Moving Average";
                existing.BlendWeightUsed = previousBlend ?? 0.5m;
                existing.ForecastStdDevUsed = forecastStdDev;
                existing.CalculationDate = DateTime.Now;

                // Apply self-correcting feedback from previous cycle
                ApplyFeedbackLoop(existing, transactions.ToList());

                await _forecastRepository.UpdateAsync(existing);
            }

            await _forecastRepository.SaveChangesAsync();

            var latest = transactions.OrderByDescending(t => t.TransactionDate).First();
            await UpdateReorderAlertAsync(productId, latest, reorderPoint, eoq);
            await _reorderAlertRepository.SaveChangesAsync();
        }

        public async Task RunFullAnalysisAsync()
        {
            var products = await _productRepository.GetAllAsync();
            var allTransactions = await _transactionRepository.GetAllAsync();

            foreach (var product in products)
            {
                var transactions = allTransactions.Where(t => t.ProductId == product.ProductId).ToList();
                if (!transactions.Any()) continue;

                var existing = (await _forecastRepository.FindAsync(f => f.ProductId == product.ProductId)).FirstOrDefault();

                decimal? ssaLower = existing?.SSALowerBoundNextWeek;
                decimal? ssaUpper = existing?.SSAUpperBoundNextWeek;
                bool ssaAvailable = existing?.SSAModelTrained == true;
                decimal? previousBlend = existing?.AdjustedBlendWeight ?? existing?.BlendWeightUsed;

                var avgWeeklyDemand = _calculator.CalculateMovingAverage(transactions);
                var avgDailyDemand = avgWeeklyDemand / 7;

                var (dynamicSafetyStock, baselineSafetyStock, forecastStdDev, _) =
                    _calculator.CalculateDynamicSafetyStock(
                        transactions,
                        product.LeadTimeDays,
                        ssaLower,
                        ssaUpper,
                        previousBlend);

                var reorderPoint = _calculator.CalculateReorderPoint(avgWeeklyDemand, product.LeadTimeDays, dynamicSafetyStock);
                var annualDemand = avgWeeklyDemand * 52;
                var eoq = _calculator.CalculateEOQ(annualDemand, product.UnitCost);
                var annualRevenue = annualDemand * product.SellingPrice;

                var rationale = _calculator.GenerateReorderRationale(
                    dynamicSafetyStock,
                    baselineSafetyStock,
                    forecastStdDev,
                    ssaAvailable,
                    previousBlend,
                    existing?.AdjustedBlendWeight);

                if (existing == null)
                {
                    await _forecastRepository.AddAsync(new ForecastCalculation
                    {
                        ProductId = product.ProductId,
                        AverageWeeklyDemand = avgWeeklyDemand,
                        AverageDailyDemand = avgDailyDemand,
                        SafetyStock = dynamicSafetyStock,
                        BaselineSafetyStock = baselineSafetyStock,
                        ReorderRationale = rationale,
                        ReorderPoint = reorderPoint,
                        RecommendedOrderQty = eoq,
                        ForecastMethod = "Moving Average",
                        AnnualRevenue = annualRevenue,
                        BlendWeightUsed = previousBlend ?? 0.5m,
                        ForecastStdDevUsed = forecastStdDev,
                        CalculationDate = DateTime.Now
                    });
                }
                else
                {
                    existing.AverageWeeklyDemand = avgWeeklyDemand;
                    existing.AverageDailyDemand = avgDailyDemand;
                    existing.SafetyStock = dynamicSafetyStock;
                    existing.BaselineSafetyStock = baselineSafetyStock;
                    existing.ReorderRationale = rationale;
                    existing.ReorderPoint = reorderPoint;
                    existing.RecommendedOrderQty = eoq;
                    existing.ForecastMethod = "Moving Average";
                    existing.AnnualRevenue = annualRevenue;
                    existing.BlendWeightUsed = previousBlend ?? 0.5m;
                    existing.ForecastStdDevUsed = forecastStdDev;
                    existing.CalculationDate = DateTime.Now;

                    ApplyFeedbackLoop(existing, transactions);

                    await _forecastRepository.UpdateAsync(existing);
                }

                var latest = transactions.OrderByDescending(t => t.TransactionDate).First();
                await UpdateReorderAlertAsync(product.ProductId, latest, reorderPoint, eoq);
            }

            await _forecastRepository.SaveChangesAsync();
            await _reorderAlertRepository.SaveChangesAsync();

            // ABC Analysis
            var allForecasts = await _forecastRepository.GetAllAsync(f => f.Product);
            var revenueData = allForecasts
                .Where(f => f.AnnualRevenue.HasValue)
                .Select(f => (f.Product, f.AnnualRevenue.Value))
                .ToList();

            var abcResults = _calculator.CalculateABCAnalysis(revenueData);

            foreach (var result in abcResults)
            {
                var forecast = allForecasts.First(f => f.ProductId == result.Product.ProductId);
                forecast.ABCClass = result.Class;
                forecast.RevenuePercentage = result.CumulativePct * 100;
                await _forecastRepository.UpdateAsync(forecast);
            }

            await _forecastRepository.SaveChangesAsync();
        }

        public Task<(int ProductsAnalyzed, int AlertsGenerated, string Message)> GetLastRunSummaryAsync()
        {
            return Task.FromResult((0, 0, "Analysis complete"));
        }
    }
}