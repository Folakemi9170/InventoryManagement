using InventoryManagement.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Controllers
{
    public class DashboardController : Controller
    {
        private readonly IDashboardService _dashboardService;
        private readonly ICalculatorService _calculatorService;
        private readonly IDashboardInsightsService _insightsService;

        public DashboardController(IDashboardService dashboardService, ICalculatorService calculatorService, IDashboardInsightsService insightsService)
        {
            _dashboardService = dashboardService;
            _calculatorService = calculatorService;
            _insightsService = insightsService;
        }

        public async Task<IActionResult> Index()
        {
            var dashboard = await _dashboardService.GetDashboardDataAsync();
            return View(dashboard);
        }

        [HttpPost]
        public async Task<IActionResult> RunAnalysis()
        {
            await _calculatorService.RunFullAnalysisAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Insight(string key)
        {
            var result = await _insightsService.GetInsightAsync(key);
            return PartialView("_InsightResult", result);
        }
    }
}