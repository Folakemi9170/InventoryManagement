using InventoryManagement.Application.Interfaces;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;
using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Services
{
    public class DashboardInsightsService : IDashboardInsightsService
    {
        private readonly IRepository<ReorderAlert> _alertRepository;
        private readonly IRepository<ForecastCalculation> _forecastRepository;
        private readonly IRepository<InventoryTransaction> _transactionRepository;

        public DashboardInsightsService(
            IRepository<ReorderAlert> alertRepository,
            IRepository<ForecastCalculation> forecastRepository,
            IRepository<InventoryTransaction> transactionRepository)
        {
            _alertRepository = alertRepository;
            _forecastRepository = forecastRepository;
            _transactionRepository = transactionRepository;
        }

        public async Task<InsightResultViewModel> GetInsightAsync(string questionKey)
        {
            return questionKey switch
            {
                "reorder-needed" => await GetReorderNeededAsync(),
                "restock-cost" => await GetRestockCostAsync(),
                "class-a-understocked" => await GetClassAUnderstockedAsync(),
                "recent-stockouts" => await GetRecentStockoutsAsync(),
                "top5-revenue" => await GetTop5RevenueAsync(),
                _ => new InsightResultViewModel
                {
                    Title = "Unknown question",
                    Summary = "That question isn't recognized."
                }
            };
        }

        private async Task<InsightResultViewModel> GetReorderNeededAsync()
        {
            var alerts = await _alertRepository.FindAsync(a => !a.IsResolved, a => a.Product);
            var ordered = alerts.OrderByDescending(a => a.RecommendedQty).ToList();

            return new InsightResultViewModel
            {
                Title = "Products needing reorder this week",
                Summary = ordered.Any()
                    ? $"{ordered.Count} product(s) currently below their reorder point."
                    : "No products are currently below their reorder point.",
                Rows = ordered.Select(a => new InsightRow
                {
                    Label = a.Product?.ProductName ?? a.ProductId,
                    SubLabel = $"Stock: {a.CurrentStock?.ToString("N0") ?? "-"}",
                    Value = $"Order {a.RecommendedQty?.ToString("N0") ?? "-"} units",
                    Badge = "danger"
                }).ToList()
            };
        }

        private async Task<InsightResultViewModel> GetRestockCostAsync()
        {
            var alerts = await _alertRepository.FindAsync(a => !a.IsResolved, a => a.Product);
            var withCost = alerts
                .Where(a => a.Product != null && a.RecommendedQty.HasValue)
                .Select(a => new
                {
                    a.Product.ProductName,
                    Qty = a.RecommendedQty!.Value,
                    UnitCost = a.Product.UnitCost,
                    LineCost = a.RecommendedQty!.Value * a.Product.UnitCost
                })
                .OrderByDescending(x => x.LineCost)
                .ToList();

            var total = withCost.Sum(x => x.LineCost);

            return new InsightResultViewModel
            {
                Title = "Cost to restock everything below ROP",
                Summary = $"Total: \u20a6{total:N0} across {withCost.Count} product(s).",
                Rows = withCost.Select(x => new InsightRow
                {
                    Label = x.ProductName,
                    SubLabel = $"{x.Qty:N0} units @ \u20a6{x.UnitCost:N0}",
                    Value = $"\u20a6{x.LineCost:N0}"
                }).ToList()
            };
        }

        private async Task<InsightResultViewModel> GetClassAUnderstockedAsync()
        {
            var alerts = await _alertRepository.FindAsync(a => !a.IsResolved);
            var alertProductIds = alerts.Select(a => a.ProductId).ToHashSet();

            var forecasts = await _forecastRepository.GetAllAsync(f => f.Product);
            var classA = forecasts
                .Where(f => f.ABCClass == "A" && alertProductIds.Contains(f.ProductId))
                .OrderByDescending(f => f.AnnualRevenue)
                .ToList();

            return new InsightResultViewModel
            {
                Title = "Class A products currently understocked",
                Summary = classA.Any()
                    ? $"{classA.Count} high-revenue product(s) need attention now."
                    : "No Class A products are currently understocked.",
                Rows = classA.Select(f => new InsightRow
                {
                    Label = f.Product?.ProductName ?? f.ProductId,
                    SubLabel = $"Annual revenue: \u20a6{f.AnnualRevenue:N0}",
                    Value = $"ROP {f.ReorderPoint:N0}",
                    Badge = "danger"
                }).ToList()
            };
        }

        private async Task<InsightResultViewModel> GetRecentStockoutsAsync()
        {
            var now = DateTime.Now;
            var thirtyDaysAgo = now.AddDays(-30);

            var transactions = await _transactionRepository.FindAsync(
                t => t.TransactionDate >= thirtyDaysAgo
                     && t.TransactionDate <= now
                     && t.ClosingStock <= 0,
                t => t.Product);

            var ordered = transactions.OrderByDescending(t => t.TransactionDate).ToList();

            return new InsightResultViewModel
            {
                Title = "Recent stockouts (last 30 days)",
                Summary = ordered.Any()
                    ? $"{ordered.Count} stockout event(s) recorded."
                    : "No stockouts recorded in the last 30 days.",
                Rows = ordered.Select(t => new InsightRow
                {
                    Label = t.Product?.ProductName ?? t.ProductId,
                    SubLabel = t.TransactionDate.ToString("dd MMM yyyy"),
                    Value = "Closing stock: 0",
                    Badge = "danger"
                }).ToList()
            };
        }

        private async Task<InsightResultViewModel> GetTop5RevenueAsync()
        {
            var forecasts = await _forecastRepository.GetAllAsync(f => f.Product);
            var top5 = forecasts
                .Where(f => f.AnnualRevenue.HasValue)
                .OrderByDescending(f => f.AnnualRevenue)
                .Take(5)
                .ToList();

            return new InsightResultViewModel
            {
                Title = "Top 5 revenue-generating products",
                Summary = "Ranked by projected annual revenue.",
                Rows = top5.Select(f => new InsightRow
                {
                    Label = f.Product?.ProductName ?? f.ProductId,
                    SubLabel = $"Class {f.ABCClass ?? "-"}",
                    Value = $"\u20a6{f.AnnualRevenue:N0}/yr"
                }).ToList()
            };
        }
    }
}