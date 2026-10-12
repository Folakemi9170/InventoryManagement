using InventoryManagement.Models;

namespace InventoryManagement.Application.Interfaces
{
    public interface IDashboardService
    {
        Task<Dashboard> GetDashboardDataAsync();
    }
}