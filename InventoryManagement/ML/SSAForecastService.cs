using InventoryManagement.Application.Interfaces;
using InventoryManagement.Data.Repositories;
using InventoryManagement.Models;
using InventoryManagement.ViewModels;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.TimeSeries;

namespace InventoryManagement.ML
{
    public class SSAForecastService : ISSAForecastService
    {
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly IRepository<ForecastCalculation> _forecastRepository;
        private readonly IRepository<Product> _productRepository;
        private readonly MLContext _mlContext;
        private readonly string _modelPath;

        private const int MinTrainingWeeks = 8;
        private const int Horizon = 4;
        private const int WindowSize = 4;

        public SSAForecastService(IRepository<InventoryTransaction> transactionRepository, IRepository<ForecastCalculation> forecastRepository, IRepository<Product> productRepository, IWebHostEnvironment env)
        {
            _transactionRepository = transactionRepository;
            _forecastRepository = forecastRepository;
            _productRepository = productRepository;
            _mlContext = new MLContext(seed: 42);
            _modelPath = Path.Combine(env.ContentRootPath, "MLModels");

            if (!Directory.Exists(_modelPath))
                Directory.CreateDirectory(_modelPath);
        }

        #region Training & Evaluation

        public async Task<(bool Success, string Message, double? MAE, double? RMSE, double? MAPE, float? NextWeekDemand)> TrainAndEvaluateAsync(string productId)
        {
            try
            {
                var transactions = (await _transactionRepository.FindAsync(
                    t => t.ProductId == productId))
                    .OrderBy(t => t.TransactionDate)
                    .ToList();

                if (transactions.Count < MinTrainingWeeks)
                {
                    return (false,
                        $"Insufficient data for {productId}. Need at least {MinTrainingWeeks} weeks, found {transactions.Count}.",
                        null, null, null, null);
                }

                var demandData = transactions.Select(t => new DemandData
                {
                    StockOut = (float)t.StockOut
                }).ToList();

                int trainSize = (int)(demandData.Count * 0.8);
                var trainData = demandData.Take(trainSize).ToList();
                var testData = demandData.Skip(trainSize).ToList();

                var evaluationMetrics = EvaluateWithWalkForward(trainData, testData);

                var productionModelPath = Path.Combine(_modelPath, $"ssa_model_{productId}.zip");
                TrainAndSaveProductionModel(demandData, productionModelPath);

                var allStockOuts = demandData.Select(d => d.StockOut).ToList();
                var (smaMAE, smaRMSE, smaMAPE) = EvaluateSMA(allStockOuts, windowSize: 3);
                var (esMAE, esRMSE, esMAPE) = EvaluateExponentialSmoothing(allStockOuts, alpha: 0.3f);
                var (naiveMAE, naiveRMSE, naiveMAPE) = EvaluateNaive(allStockOuts);

                var latestForecast = await PredictAsync(productId);
                float nextWeekDemand = latestForecast.ForecastedStockOut[0];
                float nextWeekLower = latestForecast.LowerBound[0];
                float nextWeekUpper = latestForecast.UpperBound[0];

                await UpdateForecastCalculation(productId, evaluationMetrics, smaMAPE, esMAPE, naiveMAPE, nextWeekDemand, nextWeekLower, nextWeekUpper);

                return (true,
                    $"SSA model trained for {productId}. " +
                    $"Data: {demandData.Count} weeks (train {trainSize}, test {testData.Count}). " +
                    $"SSA MAPE: {evaluationMetrics.MAPE:F2}%. " +
                    $"Next 4wk forecast: [{string.Join(", ", latestForecast.ForecastedStockOut.Select(f => f.ToString("F1")))}]. " +
                    $"Baseline MAPEs — SMA: {smaMAPE:F2}%, ES: {esMAPE:F2}%, Naive: {naiveMAPE:F2}%",
                    evaluationMetrics.MAE, evaluationMetrics.RMSE, evaluationMetrics.MAPE, nextWeekDemand);
            }
            catch (Exception ex)
            {
                return (false, $"Training failed for {productId}: {ex.Message}", null, null, null, null);
            }
        }

        private (double MAE, double RMSE, double MAPE) EvaluateWithWalkForward(List<DemandData> trainData, List<DemandData> testData)
        {
            var trainDataView = _mlContext.Data.LoadFromEnumerable(trainData);

            var pipeline = _mlContext.Forecasting.ForecastBySsa(
                outputColumnName: nameof(DemandForecast.ForecastedStockOut),
                inputColumnName: nameof(DemandData.StockOut),
                windowSize: Math.Min(WindowSize, trainData.Count / 2),
                seriesLength: trainData.Count,
                trainSize: trainData.Count,
                horizon: 1,
                confidenceLevel: 0.95f,
                confidenceLowerBoundColumn: nameof(DemandForecast.LowerBound),
                confidenceUpperBoundColumn: nameof(DemandForecast.UpperBound));

            var model = pipeline.Fit(trainDataView);
            var engine = model.CreateTimeSeriesEngine<DemandData, DemandForecast>(_mlContext);

            var predictions = new List<float>();
            var actuals = new List<float>();

            for (int i = 0; i < testData.Count - 1; i++)
            {
                var forecast = engine.Predict(testData[i]);
                predictions.Add(forecast.ForecastedStockOut[0]);
                actuals.Add(testData[i + 1].StockOut);
            }

            return (
                CalculateMAE(actuals, predictions),
                CalculateRMSE(actuals, predictions),
                CalculateMAPE(actuals, predictions)
            );
        }

        private void TrainAndSaveProductionModel(List<DemandData> allData, string modelPath)
        {
            var fullDataView = _mlContext.Data.LoadFromEnumerable(allData);

            var pipeline = _mlContext.Forecasting.ForecastBySsa(
                outputColumnName: nameof(DemandForecast.ForecastedStockOut),
                inputColumnName: nameof(DemandData.StockOut),
                windowSize: Math.Min(WindowSize, allData.Count / 2),
                seriesLength: allData.Count,
                trainSize: allData.Count,
                horizon: Horizon,
                confidenceLevel: 0.95f,
                confidenceLowerBoundColumn: nameof(DemandForecast.LowerBound),
                confidenceUpperBoundColumn: nameof(DemandForecast.UpperBound));

            var productionModel = pipeline.Fit(fullDataView);

            using (var fileStream = new FileStream(modelPath, FileMode.Create, FileAccess.Write))
            {
                _mlContext.Model.Save(productionModel, fullDataView.Schema, fileStream);
            }
        }

        #endregion

        #region Prediction

        public async Task<DemandForecast> PredictAsync(string productId)
        {
            var modelPath = Path.Combine(_modelPath, $"ssa_model_{productId}.zip");

            if (!File.Exists(modelPath))
            {
                throw new InvalidOperationException($"No trained SSA model found for product '{productId}'. " + $"Run training first (minimum {MinTrainingWeeks} weeks of data required).");
            }

            ITransformer model;
            using (var fileStream = new FileStream(modelPath, FileMode.Open, FileAccess.Read))
            {
                model = _mlContext.Model.Load(fileStream, out _);
            }

            var engine = model.CreateTimeSeriesEngine<DemandData, DemandForecast>(_mlContext);
            return engine.Predict();
        }

        public bool ModelExists(string productId)
        {
            return File.Exists(Path.Combine(_modelPath, $"ssa_model_{productId}.zip"));
        }

        #endregion

        #region Batch Training

        public async Task<(int Trained, int Failed, int Skipped,
                            List<TrainingResultItem> TrainedItems,
                            List<TrainingResultItem> SkippedItems,
                            List<TrainingResultItem> FailedItems)> TrainAllModelsAsync()
        {
            var products = await _productRepository.GetAllAsync();
            int trained = 0, failed = 0, skipped = 0;
            var trainedItems = new List<TrainingResultItem>();
            var skippedItems = new List<TrainingResultItem>();
            var failedItems = new List<TrainingResultItem>();

            foreach (var product in products)
            {
                var txCount = await _transactionRepository.CountAsync(
                    t => t.ProductId == product.ProductId);

                if (txCount < MinTrainingWeeks)
                {
                    skipped++;
                    skippedItems.Add(new TrainingResultItem
                    {
                        ProductId = product.ProductId,
                        ProductName = product.ProductName,
                        Summary = $"Not enough sales history yet. Only {txCount} week(s) recorded. " +
                                  $"Needs at least {MinTrainingWeeks} weeks before a prediction can be made."
                    });
                    continue;
                }

                var result = await TrainAndEvaluateAsync(product.ProductId);

                if (result.Success)
                {
                    trained++;
                    string accuracyLabel = GetAccuracyLabel(result.MAPE);
                    string demandText = result.NextWeekDemand.HasValue
                        ? $"about {result.NextWeekDemand.Value:N0} units"
                        : "not available";

                    trainedItems.Add(new TrainingResultItem
                    {
                        ProductId = product.ProductId,
                        ProductName = product.ProductName,
                        Summary = $"Predicted demand for next week: {demandText}. Forecast accuracy: {accuracyLabel}."
                    });
                }
                else
                {
                    failed++;
                    failedItems.Add(new TrainingResultItem
                    {
                        ProductId = product.ProductId,
                        ProductName = product.ProductName,
                        Summary = "Training could not complete. Please try again or contact IT support."
                    });
                }
            }

            return (trained, failed, skipped, trainedItems, skippedItems, failedItems);
        }

        private static string GetAccuracyLabel(double? mape)
        {
            if (!mape.HasValue) return "Unknown";
            if (mape < 15) return "Excellent";
            if (mape < 25) return "Good";
            if (mape < 35) return "Fair";
            return "Needs review";
        }

        #endregion

        #region Baseline Comparisons

        public (double MAE, double RMSE, double MAPE) EvaluateSMA(List<float> actuals, int windowSize = 3)
        {
            var predictions = new List<float>();
            for (int i = windowSize; i < actuals.Count; i++)
            {
                float sma = actuals.Skip(i - windowSize).Take(windowSize).Average();
                predictions.Add(sma);
            }
            var actualSlice = actuals.Skip(windowSize).ToList();
            return (CalculateMAE(actualSlice, predictions),
                    CalculateRMSE(actualSlice, predictions),
                    CalculateMAPE(actualSlice, predictions));
        }

        public (double MAE, double RMSE, double MAPE) EvaluateExponentialSmoothing(List<float> actuals, float alpha = 0.3f)
        {
            var predictions = new List<float>();
            float smoothed = actuals.First();
            for (int i = 1; i < actuals.Count; i++)
            {
                smoothed = alpha * actuals[i - 1] + (1 - alpha) * smoothed;
                predictions.Add(smoothed);
            }
            var actualSlice = actuals.Skip(1).ToList();
            return (CalculateMAE(actualSlice, predictions),
                    CalculateRMSE(actualSlice, predictions),
                    CalculateMAPE(actualSlice, predictions));
        }

        public (double MAE, double RMSE, double MAPE) EvaluateNaive(List<float> actuals)
        {
            var predictions = actuals.Take(actuals.Count - 1).ToList();
            var actualSlice = actuals.Skip(1).ToList();
            return (CalculateMAE(actualSlice, predictions),
                    CalculateRMSE(actualSlice, predictions),
                    CalculateMAPE(actualSlice, predictions));
        }

        #endregion

        #region Metric Calculations

        private double CalculateMAE(List<float> actuals, List<float> predictions)
        {
            if (actuals.Count == 0 || predictions.Count == 0) return 0;
            int minLen = Math.Min(actuals.Count, predictions.Count);
            return actuals.Take(minLen).Zip(predictions.Take(minLen), (a, p) => Math.Abs(a - p)).Average();
        }

        private double CalculateRMSE(List<float> actuals, List<float> predictions)
        {
            if (actuals.Count == 0 || predictions.Count == 0) return 0;
            int minLen = Math.Min(actuals.Count, predictions.Count);
            return Math.Sqrt(actuals.Take(minLen).Zip(predictions.Take(minLen), (a, p) => Math.Pow(a - p, 2)).Average());
        }

        private double CalculateMAPE(List<float> actuals, List<float> predictions)
        {
            if (actuals.Count == 0 || predictions.Count == 0) return 0;
            int minLen = Math.Min(actuals.Count, predictions.Count);
            var percentages = actuals.Take(minLen).Zip(predictions.Take(minLen), (a, p) =>
                a == 0 ? 0 : Math.Abs((a - p) / a) * 100).ToList();
            return percentages.Count > 0 ? percentages.Average() : 0;
        }

        #endregion

        #region Database Updates

        private async Task UpdateForecastCalculation(string productId, (double MAE, double RMSE, double MAPE) ssaMetrics,double smaMAPE, double esMAPE, double naiveMAPE, float predictedNextWeekDemand, float lowerBoundNextWeek, float upperBoundNextWeek)
        {
            var forecastCalc = (await _forecastRepository.FindAsync(
                f => f.ProductId == productId)).FirstOrDefault();

            if (forecastCalc == null)
            {
                forecastCalc = new ForecastCalculation
                {
                    ProductId = productId,
                    CalculationDate = DateTime.Now
                };
                await _forecastRepository.AddAsync(forecastCalc);
            }

            forecastCalc.SSAPredictedDemand = (decimal?)predictedNextWeekDemand;
            forecastCalc.SSALowerBoundNextWeek = (decimal?)lowerBoundNextWeek;
            forecastCalc.SSAUpperBoundNextWeek = (decimal?)upperBoundNextWeek;
            forecastCalc.SSAMAE = (decimal?)ssaMetrics.MAE;
            forecastCalc.SSARMSE = (decimal?)ssaMetrics.RMSE;
            forecastCalc.SSAMAPE = (decimal?)ssaMetrics.MAPE;
            forecastCalc.SSAModelTrained = true;
            forecastCalc.SSALastTrained = DateTime.Now;
            forecastCalc.ForecastMethod = "ML.NET SSA";

            forecastCalc.SMAMAPE = (decimal?)smaMAPE;
            forecastCalc.ESMAPE = (decimal?)esMAPE;
            forecastCalc.NaiveMAPE = (decimal?)naiveMAPE;

            await _forecastRepository.SaveChangesAsync();
        }

        #endregion
    }
}