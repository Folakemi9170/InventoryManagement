using InventoryManagement.Application.Interfaces;
using InventoryManagement.Application.ViewModels;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;

namespace InventoryManagement.Application.Services
{
    public class ReorderAlertService : IReorderAlertService
    {
        private readonly IRepository<ReorderAlert> _alertRepository;
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly IRepository<ForecastCalculation> _forecastRepository;

        public ReorderAlertService(IRepository<ReorderAlert> alertRepository, IRepository<InventoryTransaction> transactionRepository, IRepository<ForecastCalculation> forecastRepository)
        {
            _alertRepository = alertRepository;
            _transactionRepository = transactionRepository;
            _forecastRepository = forecastRepository;
        }

        public async Task<IEnumerable<ReorderAlertListViewModel>> GetAllAlertsAsync()
        {
            var alerts = await _alertRepository.GetAllAsync(a => a.Product);
            var forecasts = await _forecastRepository.GetAllAsync();
            var reorderPointsByProduct = forecasts
                .GroupBy(f => f.ProductId)
                .ToDictionary(g => g.Key, g => g.First().ReorderPoint);


            return alerts
                .OrderBy(a => a.IsResolved)
                .ThenByDescending(a => a.AlertDate)
                .Select(a => new ReorderAlertListViewModel
                {
                    AlertId = a.AlertId,
                    ProductId = a.ProductId,
                    ProductName = a.Product?.ProductName ?? a.ProductId,
                    AlertType = a.AlertType,
                    CurrentStock = a.CurrentStock,
                    ReorderPoint = reorderPointsByProduct.TryGetValue(a.ProductId, out var rop) ? rop : (decimal?)null,
                    RecommendedQty = a.RecommendedQty,
                    Message = a.Message,
                    AlertDate = a.AlertDate,
                    IsResolved = a.IsResolved
                })
                .ToList();
        }

        public async Task<(bool Success, string Error)> ResolveAlertAsync(int alertId)
        {
            var alert = await _alertRepository.GetByIdAsync(alertId);
            if (alert == null)
                return (false, "Alert not found.");

            if (alert.IsResolved)
                return (false, "Alert is already resolved.");

            // Pull the product's latest recorded stock
            var latestTransaction = (await _transactionRepository.FindAsync(
                    t => t.ProductId == alert.ProductId))
                .OrderByDescending(t => t.TransactionDate)
                .FirstOrDefault();

            if (latestTransaction == null)
                return (false, "Cannot verify resolution: no stock records exist for this product.");

            // Pull the current reorder point calculated for this product
            var forecast = (await _forecastRepository.FindAsync(
                    f => f.ProductId == alert.ProductId))
                .FirstOrDefault();

            if (forecast == null)
                return (false, "Cannot verify resolution: no forecast/reorder point on file for this product.");

            //has stock genuinely recovered above the reorder point?
            bool stillNeedsReorder = latestTransaction.ClosingStock <= forecast.ReorderPoint;

            if (stillNeedsReorder)
            {
                return (false,
                    $"Cannot resolve: current stock ({latestTransaction.ClosingStock:F0}) is still at or " +
                    $"below the reorder point ({forecast.ReorderPoint:F0}). Record a stock intake that " +
                    $"brings the product above its reorder point before resolving this alert.");
            }

            alert.IsResolved = true;
            await _alertRepository.UpdateAsync(alert);
            await _alertRepository.SaveChangesAsync();

            return (true, string.Empty);
        }
    }
}