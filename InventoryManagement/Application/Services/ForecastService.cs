using AutoMapper;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Data.Repositories;
using InventoryManagement.Models;
using InventoryManagement.ViewModels;

namespace InventoryManagement.Application.Services
{
    public class ForecastService : IForecastService
    {
        private readonly IRepository<ForecastCalculation> _forecastRepository;
        private readonly IRepository<Product> _productRepository;
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly ICalculatorService _calculatorService;
        private readonly ISSAForecastService _ssaService;
        private readonly IMapper _mapper;

        public ForecastService(IRepository<ForecastCalculation> forecastRepository, IRepository<Product> productRepository, IRepository<InventoryTransaction> transactionRepository, ICalculatorService calculatorService, ISSAForecastService ssaService, IMapper mapper)
        {
            _forecastRepository = forecastRepository;
            _productRepository = productRepository;
            _transactionRepository = transactionRepository;
            _calculatorService = calculatorService;
            _ssaService = ssaService;
            _mapper = mapper;
        }

        #region Classical DSS Methods

        public async Task<IEnumerable<ForecastViewModel>> GetAllForecastsAsync()
        {
            var calculations = await _forecastRepository.GetAllAsync(f => f.Product);
            var transactions = await _transactionRepository.GetAllAsync();

            var latestStockByProduct = transactions
                .GroupBy(t => t.ProductId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(t => t.TransactionDate).FirstOrDefault()?.ClosingStock
                );

            return calculations.Select(c => BuildViewModel(c, latestStockByProduct));
        }

        public async Task<ForecastViewModel> GetForecastByProductAsync(string productId)
        {
            var calc = (await _forecastRepository.FindAsync(
                f => f.ProductId == productId, f => f.Product)).FirstOrDefault();

            if (calc == null) return null;

            var latestTx = (await _transactionRepository.FindAsync(
                t => t.ProductId == productId))
                .OrderByDescending(t => t.TransactionDate)
                .FirstOrDefault();

            return BuildViewModel(calc, latestTx?.ClosingStock);
        }

        public async Task RunFullAnalysisAsync()
        {
            await _calculatorService.RunFullAnalysisAsync();
        }

        #endregion

        #region ML.NET SSA Methods

        public async Task<ForecastDetailViewModel> GetForecastDetailWithSSAAsync(string productId)
        {
            var baseForecast = await GetForecastByProductAsync(productId);
            if (baseForecast == null) return null;

            var detail = _mapper.Map<ForecastDetailViewModel>(baseForecast);

            if (_ssaService.ModelExists(productId))
            {
                try
                {
                    detail.SSAForecast = await _ssaService.PredictAsync(productId);
                    detail.SSAError = null;
                }
                catch (Exception ex)
                {
                    detail.SSAForecast = null;
                    detail.SSAError = ex.Message;
                }
            }

            detail.SSAModelExists = _ssaService.ModelExists(productId);
            return detail;
        }

        public async Task<(int Trained, int Failed, int Skipped, List<TrainingResultItem> TrainedItems, List<TrainingResultItem> SkippedItems, List<TrainingResultItem> FailedItems)> TrainAllSSAModelsAsync()
        {
            var result = await _ssaService.TrainAllModelsAsync();
            await _calculatorService.RunFullAnalysisAsync();
            return result;
        }

        public async Task<(bool Success, string Message)> TrainSingleSSAModelAsync(string productId)
        {
            var result = await _ssaService.TrainAndEvaluateAsync(productId);
            if (result.Success)
            {
                await _calculatorService.RunAnalysisForProductAsync(productId);
            }
            return (result.Success, result.Message);
        }

        #endregion

        #region Private Helpers

        private ForecastViewModel BuildViewModel(ForecastCalculation calc, Dictionary<string, decimal?> stockMap)
        {
            stockMap.TryGetValue(calc.ProductId, out var currentStock);
            return BuildViewModel(calc, currentStock);
        }

        private ForecastViewModel BuildViewModel(ForecastCalculation calc, decimal? currentStock)
        {
            var vm = _mapper.Map<ForecastViewModel>(calc);

            if (calc.Product != null)
            {
                vm.ProductName = calc.Product.ProductName;
                vm.Category = calc.Product.Category;
                vm.Supplier = calc.Product.Supplier;
                vm.LeadTimeDays = calc.Product.LeadTimeDays;
                vm.UnitCost = calc.Product.UnitCost;
            }

            vm.CurrentStock = currentStock;

            vm.IsAlertActive = currentStock.HasValue &&
                               calc.ReorderPoint.HasValue &&
                               currentStock <= calc.ReorderPoint;

            vm.BaselineSafetyStock = calc.BaselineSafetyStock;
            vm.ReorderRationale = calc.ReorderRationale;
            vm.BlendWeightUsed = calc.BlendWeightUsed;
            vm.AdjustedBlendWeight = calc.AdjustedBlendWeight;
            vm.DidStockOutOccur = calc.DidStockOutOccur;
            vm.DidOverstockOccur = calc.DidOverstockOccur;
            vm.LastFeedbackDate = calc.LastFeedbackDate;

            return vm;
        }

        #endregion
    }
}