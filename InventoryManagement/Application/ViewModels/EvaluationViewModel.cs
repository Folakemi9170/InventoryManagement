namespace InventoryManagement.ViewModels
{
    // The three error numbers for one method on one product
    public class ErrorMetrics
    {
        public double MAE { get; set; }
        public double RMSE { get; set; }
        public double MAPE { get; set; }
    }

    // One row per product
    public class ProductEvaluationRow
    {
        public string ProductId { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string Category { get; set; } = "";
        public int Weeks { get; set; }
        public int TrainWeeks { get; set; }
        public int TestSteps { get; set; }

        public ErrorMetrics Ssa { get; set; } = new();
        public ErrorMetrics Sma { get; set; } = new();
        public ErrorMetrics Es { get; set; } = new();
        public ErrorMetrics Naive { get; set; } = new();

        // NEW: SSA again, with larger window sizes (null if that window could not be run)
        public ErrorMetrics? Ssa8 { get; set; }
        public ErrorMetrics? Ssa13 { get; set; }
        public ErrorMetrics? Ssa26 { get; set; }

        // NEW: how often the real demand fell inside SSA's 95% range, and how wide that range was
        public double SsaIntervalCoveragePct { get; set; }
        public double SsaAvgIntervalWidth { get; set; }

        public string BestMethod { get; set; } = "";

        public double ClassicalCoveragePct { get; set; }
        public double DynamicCoveragePct { get; set; }
        public double ClassicalAvgBuffer { get; set; }
        public double DynamicAvgBuffer { get; set; }
        public double BufferChangePct { get; set; }
    }

    // Averages for one method across all products
    public class MethodSummary
    {
        public double MeanMape { get; set; }
        public double MedianMape { get; set; }
        public double MeanRmse { get; set; }
        public int BestCount { get; set; }       // products where this method had the lowest MAPE
        public int SsaBeatsCount { get; set; }   // products where SSA had a lower MAPE than this method
    }

    public class EvaluationSummary
    {
        public int ProductsEvaluated { get; set; }
        public int TotalTestSteps { get; set; }

        public MethodSummary Ssa { get; set; } = new();
        public MethodSummary Sma { get; set; } = new();
        public MethodSummary Es { get; set; } = new();
        public MethodSummary Naive { get; set; } = new();

        // NEW: SSA with larger windows
        public MethodSummary Ssa8 { get; set; } = new();
        public MethodSummary Ssa13 { get; set; } = new();
        public MethodSummary Ssa26 { get; set; } = new();
        public int Ssa8Products { get; set; }
        public int Ssa13Products { get; set; }
        public int Ssa26Products { get; set; }

        // NEW: SSA interval check
        public double MeanSsaIntervalCoveragePct { get; set; }
        public double MeanSsaIntervalWidth { get; set; }

        public double MeanClassicalCoveragePct { get; set; }
        public double MeanDynamicCoveragePct { get; set; }
        public double MeanClassicalBuffer { get; set; }
        public double MeanDynamicBuffer { get; set; }
        public int DynamicBufferSmaller { get; set; }
        public int DynamicCoverageAtLeastClassical { get; set; }
    }

    public class EvaluationViewModel
    {
        public List<ProductEvaluationRow> Rows { get; set; } = new();
        public List<string> Skipped { get; set; } = new();
        public EvaluationSummary Summary { get; set; } = new();
    }
}