using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Interfaces
{
    public interface IEvaluationService
    {
        Task<EvaluationViewModel> EvaluateAllAsync();
    }
}