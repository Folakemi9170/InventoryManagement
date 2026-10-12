using InventoryManagement.Application.ViewModels; 

namespace InventoryManagement.Application.Interfaces
{
    public interface IReorderAlertService
    {
        Task<IEnumerable<ReorderAlertListViewModel>> GetAllAlertsAsync();
        Task<(bool Success, string Error)> ResolveAlertAsync(int alertId);
    }
}