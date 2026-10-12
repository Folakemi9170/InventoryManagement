using InventoryManagement.Application.Interfaces;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;

namespace InventoryManagement.Application.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly IRepository<Product> _productRepository;
        private readonly IRepository<ReorderAlert> _reorderAlertRepository;
        private readonly IRepository<ForecastCalculation> _forecastRepository;

        public DashboardService(
            IRepository<InventoryTransaction> transactionRepository,
            IRepository<Product> productRepository,
            IRepository<ReorderAlert> reorderAlertRepository,
            IRepository<ForecastCalculation> forecastRepository)
        {
            _transactionRepository = transactionRepository;
            _productRepository = productRepository;
            _reorderAlertRepository = reorderAlertRepository;
            _forecastRepository = forecastRepository;
        }

        public async Task<Dashboard> GetDashboardDataAsync()
        {
            var dashboard = new Dashboard();
            var now = DateTime.Now;

            var products = await _productRepository.GetAllAsync();

            var allTransactions = (await _transactionRepository.GetAllAsync())
                .Where(t => t.TransactionDate <= now)
                .ToList();

            var forecasts = await _forecastRepository.GetAllAsync();

            var latestTransactions = allTransactions
                .GroupBy(t => t.ProductId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(t => t.TransactionDate).First()
                );

            var forecastMap = forecasts
                .GroupBy(f => f.ProductId)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var product in products)
            {
                if (!latestTransactions.TryGetValue(product.ProductId, out var latest))
                {
                    dashboard.NormalStockCount++;
                    continue;
                }

                var closing = latest.ClosingStock;

                var safetyStock = forecastMap.TryGetValue(product.ProductId, out var fc)
                    ? fc.SafetyStock ?? 0
                    : 0;

                var reorderPoint = fc?.ReorderPoint ?? 0;

                if (closing <= safetyStock)
                    dashboard.CriticalStockCount++;
                else if (closing > reorderPoint + safetyStock)
                    dashboard.OverstockCount++;
                else
                    dashboard.NormalStockCount++;
            }

            var unresolvedAlerts = await _reorderAlertRepository.FindAsync(
                a => !a.IsResolved,
                a => a.Product);

            dashboard.ReorderCount = unresolvedAlerts.Count();
            dashboard.ReorderAlerts = unresolvedAlerts.Select(a =>
            {
                var currentStock = latestTransactions.TryGetValue(a.ProductId, out var tx)
                    ? tx.ClosingStock
                    : a.CurrentStock ?? 0;

                var reorderPoint = forecastMap.TryGetValue(a.ProductId, out var fc)
                    ? fc.ReorderPoint ?? 0
                    : 0;

                return new Dashboard.ReorderAlertViewModel
                {
                    ProductName = a.Product?.ProductName ?? a.ProductId,
                    CurrentStock = currentStock,
                    ReorderPoint = reorderPoint,
                    RecommendedQty = a.RecommendedQty ?? 0,
                    Status = a.AlertType
                };
            }).ToList();

            dashboard.ExpiryAlerts = products
                .Where(p => p.IsPerishable && p.ShelfLifeDays.HasValue)
                .Select(p => new Dashboard.ExpiryAlertViewModel
                {
                    ProductName = p.ProductName,
                    DaysUntilExpiry = p.ShelfLifeDays.Value
                })
                .Where(e => e.DaysUntilExpiry <= 7)
                .ToList();

            var abcForecasts = forecasts.Where(f => f.ABCClass != null && f.AnnualRevenue.HasValue).ToList();
            var totalRevenue = abcForecasts.Sum(f => f.AnnualRevenue!.Value);

            dashboard.ABC_A_Count = abcForecasts.Count(f => f.ABCClass == "A");
            dashboard.ABC_B_Count = abcForecasts.Count(f => f.ABCClass == "B");
            dashboard.ABC_C_Count = abcForecasts.Count(f => f.ABCClass == "C");

            dashboard.ABC_A_RevenuePct = totalRevenue > 0
                ? Math.Round(abcForecasts.Where(f => f.ABCClass == "A").Sum(f => f.AnnualRevenue!.Value) / totalRevenue * 100, 1)
                : 0;
            dashboard.ABC_B_RevenuePct = totalRevenue > 0
                ? Math.Round(abcForecasts.Where(f => f.ABCClass == "B").Sum(f => f.AnnualRevenue!.Value) / totalRevenue * 100, 1)
                : 0;
            dashboard.ABC_C_RevenuePct = totalRevenue > 0
                ? Math.Round(abcForecasts.Where(f => f.ABCClass == "C").Sum(f => f.AnnualRevenue!.Value) / totalRevenue * 100, 1)
                : 0;

            if (allTransactions.Any())
            {
                var twelveWeeksAgo = now.AddDays(-84);

                var weeklyData = allTransactions
                    .Where(t => t.TransactionDate >= twelveWeeksAgo && t.TransactionDate <= now)
                    .GroupBy(t => new { t.TransactionDate.Year, t.WeekNumber })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.WeekNumber)
                    .Select(g => new
                    {
                        Label = $"Wk {g.Key.WeekNumber}",
                        Sales = g.Sum(t => t.StockOut)
                    })
                    .ToList();

                dashboard.WeekLabels = weeklyData.Select(w => w.Label).ToList();
                dashboard.WeeklySales = weeklyData.Select(w => w.Sales).ToList();
            }
            else
            {
                dashboard.WeekLabels = new List<string>();
                dashboard.WeeklySales = new List<decimal>();
            }

            return dashboard;
        }
    }
}