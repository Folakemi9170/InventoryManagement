using InventoryManagement.ML;
using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Interfaces
{
    public interface ISSAForecastService
    {
        Task<(bool Success, string Message, double? MAE, double? RMSE, double? MAPE, float? NextWeekDemand)> TrainAndEvaluateAsync(string productId);
        Task<DemandForecast> PredictAsync(string productId);
        bool ModelExists(string productId);

        Task<(int Trained, int Failed, int Skipped, List<TrainingResultItem> TrainedItems, List<TrainingResultItem> SkippedItems, List<TrainingResultItem> FailedItems)> TrainAllModelsAsync();

        (double MAE, double RMSE, double MAPE) EvaluateSMA(List<float> actuals, int windowSize = 3);
        (double MAE, double RMSE, double MAPE) EvaluateExponentialSmoothing(List<float> actuals, float alpha = 0.3f);
        (double MAE, double RMSE, double MAPE) EvaluateNaive(List<float> actuals);
    }
}