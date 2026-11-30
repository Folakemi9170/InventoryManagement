using InventoryManagement.Application.Interfaces;
using InventoryManagement.Data.Repositories;
using InventoryManagement.ML;
using InventoryManagement.Models;
using InventoryManagement.ViewModels;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.TimeSeries;

namespace InventoryManagement.Application.Services
{
    public class EvaluationService : IEvaluationService
    {
        private const int MinWeeks = 8;
        private const int SsaWindow = 4;
        private const int SmaWindow = 3;
        private const int RecentWeeks = 12;
        private const double EsAlpha = 0.3;
        private const double ZService = 1.65;
        private const double ZConfidence = 1.96;
        private const double BlendWeight = 0.5;

        private readonly IRepository<InventoryTransaction> _transactions;
        private readonly IRepository<Product> _products;
        private readonly MLContext _mlContext = new MLContext(seed: 42);

        public EvaluationService(IRepository<InventoryTransaction> transactions, IRepository<Product> products)
        {
            _transactions = transactions;
            _products = products;
        }

        public async Task<EvaluationViewModel> EvaluateAllAsync()
        {
            var vm = new EvaluationViewModel();
            var products = (await _products.GetAllAsync()).OrderBy(p => p.ProductId).ToList();

            foreach (var product in products)
            {
                var series = (await _transactions.FindAsync(t => t.ProductId == product.ProductId))
                    .OrderBy(t => t.TransactionDate)
                    .Select(t => (double)t.StockOut)
                    .ToList();

                if (series.Count < MinWeeks)
                {
                    vm.Skipped.Add($"{product.ProductId} {product.ProductName}: only {series.Count} weeks");
                    continue;
                }

                try
                {
                    vm.Rows.Add(EvaluateProduct(product, series));
                }
                catch (Exception ex)
                {
                    vm.Skipped.Add($"{product.ProductId} {product.ProductName}: {ex.Message}");
                }
            }

            vm.Summary = BuildSummary(vm.Rows);
            return vm;
        }

        // Trains SSA on the training weeks, then walks through the test weeks one at a time.
        // Returns the forecast, lower bound and upper bound for each week being forecast.
        private (List<double> Pred, List<double> Lower, List<double> Upper) RunSsa(
            List<DemandData> train, List<DemandData> test, int window)
        {
            var pipeline = _mlContext.Forecasting.ForecastBySsa(
                outputColumnName: nameof(DemandForecast.ForecastedStockOut),
                inputColumnName: nameof(DemandData.StockOut),
                windowSize: Math.Min(window, train.Count / 2),
                seriesLength: train.Count,
                trainSize: train.Count,
                horizon: 1,
                confidenceLevel: 0.95f,
                confidenceLowerBoundColumn: nameof(DemandForecast.LowerBound),
                confidenceUpperBoundColumn: nameof(DemandForecast.UpperBound));

            var model = pipeline.Fit(_mlContext.Data.LoadFromEnumerable(train));
            var engine = model.CreateTimeSeriesEngine<DemandData, DemandForecast>(_mlContext);

            var pred = new List<double>();
            var lower = new List<double>();
            var upper = new List<double>();

            for (int i = 0; i < test.Count - 1; i++)
            {
                var f = engine.Predict(test[i]);
                pred.Add(f.ForecastedStockOut[0]);
                lower.Add(f.LowerBound[0]);
                upper.Add(f.UpperBound[0]);
            }
            return (pred, lower, upper);
        }

        // Same as RunSsa but returns only the error numbers, or null if this window size fails
        private ErrorMetrics? TryWindow(List<DemandData> train, List<DemandData> test, int window, List<double> actuals)
        {
            try
            {
                var r = RunSsa(train, test, window);
                return Metrics(actuals, r.Pred);
            }
            catch
            {
                return null;
            }
        }

        private ProductEvaluationRow EvaluateProduct(Product product, List<double> series)
        {
            int n = series.Count;
            int trainSize = (int)(n * 0.8);

            var train = series.Take(trainSize).Select(v => new DemandData { StockOut = (float)v }).ToList();
            var test = series.Skip(trainSize).Select(v => new DemandData { StockOut = (float)v }).ToList();

            // SSA with the system's own window of 4
            var main = RunSsa(train, test, SsaWindow);
            var ssaPred = main.Pred;
            var lower = main.Lower;
            var upper = main.Upper;

            int steps = ssaPred.Count;
            if (steps == 0) throw new InvalidOperationException("no test steps");

            // Index of the week each forecast is for
            var targetIdx = Enumerable.Range(0, steps).Select(i => trainSize + i + 1).ToList();

            // Baselines: forecast for every week using only the weeks before it
            var naiveAll = new double[n];
            var smaAll = new double[n];
            var esAll = new double[n];
            double smoothed = series[0];
            for (int j = 1; j < n; j++)
            {
                naiveAll[j] = series[j - 1];
                smoothed = EsAlpha * series[j - 1] + (1 - EsAlpha) * smoothed;
                esAll[j] = smoothed;
                smaAll[j] = j >= SmaWindow ? series.Skip(j - SmaWindow).Take(SmaWindow).Average() : series[j - 1];
            }

            // The same test weeks for every method
            var actuals = targetIdx.Select(j => series[j]).ToList();

            var row = new ProductEvaluationRow
            {
                ProductId = product.ProductId,
                ProductName = product.ProductName,
                Category = product.Category,
                Weeks = n,
                TrainWeeks = trainSize,
                TestSteps = steps,
                Ssa = Metrics(actuals, ssaPred),
                Sma = Metrics(actuals, targetIdx.Select(j => smaAll[j]).ToList()),
                Es = Metrics(actuals, targetIdx.Select(j => esAll[j]).ToList()),
                Naive = Metrics(actuals, targetIdx.Select(j => naiveAll[j]).ToList())
            };

            // SSA again with larger windows
            row.Ssa8 = TryWindow(train, test, 8, actuals);
            row.Ssa13 = TryWindow(train, test, 13, actuals);
            row.Ssa26 = TryWindow(train, test, 26, actuals);

            // How often did real demand fall inside SSA's 95% range, and how wide was the range?
            int inside = 0;
            double widthSum = 0;
            for (int k = 0; k < steps; k++)
            {
                if (actuals[k] >= lower[k] && actuals[k] <= upper[k]) inside++;
                widthSum += upper[k] - lower[k];
            }
            row.SsaIntervalCoveragePct = 100.0 * inside / steps;
            row.SsaAvgIntervalWidth = widthSum / steps;

            // Safety stock backtest on the same weeks
            int clsCovered = 0, dynCovered = 0;
            double clsBufferSum = 0, dynBufferSum = 0;
            for (int k = 0; k < steps; k++)
            {
                int j = targetIdx[k];
                var recent = series.Skip(Math.Max(0, j - RecentWeeks)).Take(Math.Min(RecentWeeks, j)).ToList();
                double mean = recent.Average();
                double sd = recent.Count >= 2 ? Math.Sqrt(recent.Average(d => (d - mean) * (d - mean))) : 0;

                double sigmaForecast = Math.Abs(upper[k] - lower[k]) / (2 * ZConfidence);
                double sigmaBlend = BlendWeight * sd + (1 - BlendWeight) * sigmaForecast;

                double clsBuffer = ZService * sd;
                double dynBuffer = ZService * sigmaBlend;

                clsBufferSum += clsBuffer;
                dynBufferSum += dynBuffer;
                if (actuals[k] <= mean + clsBuffer) clsCovered++;
                if (actuals[k] <= mean + dynBuffer) dynCovered++;
            }

            double clsAvg = clsBufferSum / steps;
            double dynAvg = dynBufferSum / steps;

            row.ClassicalCoveragePct = 100.0 * clsCovered / steps;
            row.DynamicCoveragePct = 100.0 * dynCovered / steps;
            row.ClassicalAvgBuffer = clsAvg;
            row.DynamicAvgBuffer = dynAvg;
            row.BufferChangePct = clsAvg > 0 ? (dynAvg - clsAvg) / clsAvg * 100.0 : 0;

            // Best method by MAPE among the four main methods (ties go to the earlier one)
            var candidates = new (string Name, double Mape)[]
            {
                ("SSA", row.Ssa.MAPE), ("SMA", row.Sma.MAPE), ("ES", row.Es.MAPE), ("Naive", row.Naive.MAPE)
            };
            row.BestMethod = candidates.OrderBy(c => c.Mape).First().Name;
            return row;
        }

        // MAE, RMSE and MAPE. A week with zero actual demand adds zero to MAPE (same rule as the live system).
        private static ErrorMetrics Metrics(List<double> actuals, List<double> preds)
        {
            int n = Math.Min(actuals.Count, preds.Count);
            if (n == 0) return new ErrorMetrics();

            double mae = 0, mse = 0, mape = 0;
            for (int i = 0; i < n; i++)
            {
                double err = actuals[i] - preds[i];
                mae += Math.Abs(err);
                mse += err * err;
                mape += actuals[i] == 0 ? 0 : Math.Abs(err / actuals[i]) * 100.0;
            }
            return new ErrorMetrics { MAE = mae / n, RMSE = Math.Sqrt(mse / n), MAPE = mape / n };
        }

        private static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            if (sorted.Count == 0) return 0;
            int mid = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
        }

        // Averages for one method across all products
        private static MethodSummary SummariseMethod(
            List<ProductEvaluationRow> rows, Func<ProductEvaluationRow, ErrorMetrics> pick, string name)
        {
            if (rows.Count == 0) return new MethodSummary();

            return new MethodSummary
            {
                MeanMape = rows.Average(r => pick(r).MAPE),
                MedianMape = Median(rows.Select(r => pick(r).MAPE)),
                MeanRmse = rows.Average(r => pick(r).RMSE),
                BestCount = rows.Count(r => r.BestMethod == name)
            };
        }

        private static EvaluationSummary BuildSummary(List<ProductEvaluationRow> rows)
        {
            var s = new EvaluationSummary { ProductsEvaluated = rows.Count };
            if (rows.Count == 0) return s;

            s.TotalTestSteps = rows.Sum(r => r.TestSteps);

            s.Ssa = SummariseMethod(rows, r => r.Ssa, "SSA");
            s.Sma = SummariseMethod(rows, r => r.Sma, "SMA");
            s.Es = SummariseMethod(rows, r => r.Es, "ES");
            s.Naive = SummariseMethod(rows, r => r.Naive, "Naive");

            s.Sma.SsaBeatsCount = rows.Count(r => r.Ssa.MAPE < r.Sma.MAPE);
            s.Es.SsaBeatsCount = rows.Count(r => r.Ssa.MAPE < r.Es.MAPE);
            s.Naive.SsaBeatsCount = rows.Count(r => r.Ssa.MAPE < r.Naive.MAPE);

            // SSA with larger windows (only products where that window ran)
            var with8 = rows.Where(r => r.Ssa8 != null).ToList();
            var with13 = rows.Where(r => r.Ssa13 != null).ToList();
            var with26 = rows.Where(r => r.Ssa26 != null).ToList();
            s.Ssa8 = SummariseMethod(with8, r => r.Ssa8!, "SSA8");
            s.Ssa13 = SummariseMethod(with13, r => r.Ssa13!, "SSA13");
            s.Ssa26 = SummariseMethod(with26, r => r.Ssa26!, "SSA26");
            s.Ssa8Products = with8.Count;
            s.Ssa13Products = with13.Count;
            s.Ssa26Products = with26.Count;

            s.MeanSsaIntervalCoveragePct = rows.Average(r => r.SsaIntervalCoveragePct);
            s.MeanSsaIntervalWidth = rows.Average(r => r.SsaAvgIntervalWidth);

            s.MeanClassicalCoveragePct = rows.Average(r => r.ClassicalCoveragePct);
            s.MeanDynamicCoveragePct = rows.Average(r => r.DynamicCoveragePct);
            s.MeanClassicalBuffer = rows.Average(r => r.ClassicalAvgBuffer);
            s.MeanDynamicBuffer = rows.Average(r => r.DynamicAvgBuffer);
            s.DynamicBufferSmaller = rows.Count(r => r.DynamicAvgBuffer < r.ClassicalAvgBuffer);
            s.DynamicCoverageAtLeastClassical = rows.Count(r => r.DynamicCoveragePct >= r.ClassicalCoveragePct);
            return s;
        }
    }
}