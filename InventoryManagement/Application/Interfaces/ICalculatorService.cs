namespace InventoryManagement.Application.Interfaces
{
    public interface ICalculatorService
    {
        Task RunAnalysisForProductAsync(string productId);
        Task RunFullAnalysisAsync();
        Task<(int ProductsAnalyzed, int AlertsGenerated, string Message)> GetLastRunSummaryAsync();
    }
}