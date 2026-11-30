using InventoryManagement.Application.Interfaces;
using InventoryManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Text;

namespace InventoryManagement.Controllers
{
    public class EvaluationController : Controller
    {
        private readonly IEvaluationService _evaluationService;

        public EvaluationController(IEvaluationService evaluationService)
        {
            _evaluationService = evaluationService;
        }

        // Shows the evaluation page
        public async Task<IActionResult> Index()
        {
            var vm = await _evaluationService.EvaluateAllAsync();
            return View(vm);
        }

        // Downloads the per-product results as a CSV file
        public async Task<IActionResult> ExportCsv()
        {
            var vm = await _evaluationService.EvaluateAllAsync();
            var inv = CultureInfo.InvariantCulture;
            string F(double v) => v.ToString("F4", inv);
            string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
            // Three columns (MAE, RMSE, MAPE), or three empty cells if that window did not run
            string M(ErrorMetrics? m) => m == null ? ",," : F(m.MAE) + "," + F(m.RMSE) + "," + F(m.MAPE);

            var sb = new StringBuilder();
            sb.AppendLine("ProductId,ProductName,Category,Weeks,TrainWeeks,TestSteps," +
                          "SSA_MAE,SSA_RMSE,SSA_MAPE,SMA_MAE,SMA_RMSE,SMA_MAPE," +
                          "ES_MAE,ES_RMSE,ES_MAPE,Naive_MAE,Naive_RMSE,Naive_MAPE,BestMethod," +
                          "ClassicalCoveragePct,DynamicCoveragePct,ClassicalAvgBuffer,DynamicAvgBuffer,BufferChangePct," +
                          "SSA8_MAE,SSA8_RMSE,SSA8_MAPE,SSA13_MAE,SSA13_RMSE,SSA13_MAPE,SSA26_MAE,SSA26_RMSE,SSA26_MAPE," +
                          "SsaIntervalCoveragePct,SsaAvgIntervalWidth");

            foreach (var r in vm.Rows)
            {
                sb.AppendLine(string.Join(",",
                    r.ProductId, Q(r.ProductName), Q(r.Category), r.Weeks, r.TrainWeeks, r.TestSteps,
                    F(r.Ssa.MAE), F(r.Ssa.RMSE), F(r.Ssa.MAPE),
                    F(r.Sma.MAE), F(r.Sma.RMSE), F(r.Sma.MAPE),
                    F(r.Es.MAE), F(r.Es.RMSE), F(r.Es.MAPE),
                    F(r.Naive.MAE), F(r.Naive.RMSE), F(r.Naive.MAPE),
                    r.BestMethod,
                    F(r.ClassicalCoveragePct), F(r.DynamicCoveragePct),
                    F(r.ClassicalAvgBuffer), F(r.DynamicAvgBuffer), F(r.BufferChangePct),
                    M(r.Ssa8), M(r.Ssa13), M(r.Ssa26),
                    F(r.SsaIntervalCoveragePct), F(r.SsaAvgIntervalWidth)));
            }

            return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "stocksage_evaluation_results.csv");
        }
    }
}