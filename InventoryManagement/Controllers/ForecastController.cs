using InventoryManagement.Application.Interfaces;
using InventoryManagement.Helpers;
using InventoryManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace InventoryManagement.Controllers
{
    public class ForecastController : Controller
    {
        private readonly IForecastService _forecastService;
        private const int PageSize = 15;

        public ForecastController(IForecastService forecastService)
        {
            _forecastService = forecastService;
        }

        //List all forecasts
        public async Task<IActionResult> Index(
            string? abcClass = null,
            string? filter = null,
            int page = 1)
        {
            var all = await _forecastService.GetAllForecastsAsync();
            var filtered = ApplyFilters(all, abcClass, filter).ToList();

            ViewBag.ClassACount = all.Count(f => f.ABCClass == "A");
            ViewBag.ClassBCount = all.Count(f => f.ABCClass == "B");
            ViewBag.ClassCCount = all.Count(f => f.ABCClass == "C");
            ViewBag.ActiveAlertsCount = all.Count(f => f.IsAlertActive);

            var paged = PaginatedList<ForecastViewModel>.Create(
                filtered.OrderBy(f => f.ABCClass).ThenBy(f => f.ProductName),
                page, PageSize);

            ViewBag.AbcClass = abcClass;
            ViewBag.Filter = filter;
            return View(paged);
        }

        //DETAILS: Single product with SSA
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();
            var detail = await _forecastService.GetForecastDetailWithSSAAsync(id);
            if (detail == null) return NotFound();
            return View(detail);
        }

        //RUN ANALYSIS
        [HttpPost]
        public async Task<IActionResult> RunAnalysis()
        {
            await _forecastService.RunFullAnalysisAsync();
            TempData["Success"] = "DSS analysis completed successfully.";
            return RedirectToAction(nameof(Index));
        }

        //TRAIN ALL: Batch ML training
        [HttpPost]
        public async Task<IActionResult> TrainModel()
        {
            var result = await _forecastService.TrainAllSSAModelsAsync();

            TempData["Success"] =
                $"ML training complete: {result.Trained} trained, {result.Skipped} skipped, {result.Failed} failed.";
            TempData["TrainedItemsJson"] = JsonSerializer.Serialize(result.TrainedItems);
            TempData["SkippedItemsJson"] = JsonSerializer.Serialize(result.SkippedItems);
            TempData["FailedItemsJson"] = JsonSerializer.Serialize(result.FailedItems);

            return RedirectToAction(nameof(Index));
        }

        //TRAIN SINGLE: Per-product ML training
        [HttpPost]
        public async Task<IActionResult> TrainSingleModel(string productId)
        {
            var result = await _forecastService.TrainSingleSSAModelAsync(productId);
            if (result.Success)
                TempData["Success"] = result.Message;
            else
                TempData["Error"] = result.Message;
            return RedirectToAction(nameof(Details), new { id = productId });
        }

        //JSON forecast for charts
        [HttpGet]
        public async Task<IActionResult> GetSSAForecast(string productId)
        {
            var detail = await _forecastService.GetForecastDetailWithSSAAsync(productId);
            if (detail?.SSAForecast == null)
                return NotFound(new { error = "No trained model for this product." });

            return Json(new
            {
                productId,
                forecastedDemand = detail.SSAForecast.ForecastedStockOut,
                lowerBound = detail.SSAForecast.LowerBound,
                upperBound = detail.SSAForecast.UpperBound,
                weeks = Enumerable.Range(1, 4).Select(i => $"Week +{i}").ToList()
            });
        }

        //Filtering logic
        private static IEnumerable<ForecastViewModel> ApplyFilters( IEnumerable<ForecastViewModel> source, string? abcClass, string? filter)
        {
            if (!string.IsNullOrEmpty(abcClass))
                source = source.Where(f => f.ABCClass == abcClass);

            return filter switch
            {
                "critical" => source.Where(f => f.CurrentStock.HasValue && f.CurrentStock <= (f.SafetyStock ?? 0)),
                "normal" => source.Where(f => f.CurrentStock.HasValue && f.CurrentStock > (f.SafetyStock ?? 0) && f.CurrentStock <= (f.ReorderPoint ?? 0) + (f.SafetyStock ?? 0)),
                "overstock" => source.Where(f => f.CurrentStock.HasValue && f.CurrentStock > (f.ReorderPoint ?? 0) + (f.SafetyStock ?? 0)),
                _ => source
            };
        }
    }
}