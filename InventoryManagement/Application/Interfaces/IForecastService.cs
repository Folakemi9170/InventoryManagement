using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Interfaces
{
    public interface IForecastService
    {
        Task<IEnumerable<ForecastViewModel>> GetAllForecastsAsync();
        Task<ForecastViewModel> GetForecastByProductAsync(string productId);
        Task RunFullAnalysisAsync();
        Task<ForecastDetailViewModel> GetForecastDetailWithSSAAsync(string productId);

        Task<(int Trained, int Failed, int Skipped, List<TrainingResultItem> TrainedItems, List<TrainingResultItem> SkippedItems, List<TrainingResultItem> FailedItems)> TrainAllSSAModelsAsync();

        Task<(bool Success, string Message)> TrainSingleSSAModelAsync(string productId);
    }
}