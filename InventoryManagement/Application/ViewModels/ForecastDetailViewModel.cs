using InventoryManagement.ML;

namespace InventoryManagement.ViewModels
{
    public class ForecastDetailViewModel : ForecastViewModel
    {
        public DemandForecast? SSAForecast { get; set; }
        public string? SSAError { get; set; }
        public bool SSAModelExists { get; set; }
    }
}