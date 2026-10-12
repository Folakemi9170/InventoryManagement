using Microsoft.ML.Data;

namespace InventoryManagement.ML
{
    public class DemandData
    {
        [LoadColumn(0)]
        public float StockOut { get; set; }
    }

    public class DemandForecast
    {
        [VectorType(4)]
        public float[] ForecastedStockOut { get; set; }

        [VectorType(4)]
        public float[] LowerBound { get; set; }

        [VectorType(4)]
        public float[] UpperBound { get; set; }
    }
}