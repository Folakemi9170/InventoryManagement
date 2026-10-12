using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Interfaces
{
    public interface IDashboardInsightsService
    {
        Task<InsightResultViewModel> GetInsightAsync(string questionKey);
    }
}