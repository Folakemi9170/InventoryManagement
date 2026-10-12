using InventoryManagement.Application.Interfaces;
using InventoryManagement.Application.ViewModels;
using InventoryManagement.Helpers;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Controllers
{
    public class ReorderAlertController : Controller
    {
        private readonly IReorderAlertService _alertService;
        private const int PageSize = 15;

        public ReorderAlertController(IReorderAlertService alertService)
        {
            _alertService = alertService;
        }

        public async Task<IActionResult> Index(int activePage = 1, int resolvedPage = 1)
        {
            var all = await _alertService.GetAllAlertsAsync();

            var active = PaginatedList<ReorderAlertListViewModel>.Create(
                all.Where(a => !a.IsResolved)
                   .OrderByDescending(a => a.AlertDate),
                activePage, PageSize);

            var resolved = PaginatedList<ReorderAlertListViewModel>.Create(
                all.Where(a => a.IsResolved)
                   .OrderByDescending(a => a.AlertDate),
                resolvedPage, PageSize);

            ViewBag.Active = active;
            ViewBag.Resolved = resolved;

            ViewBag.ActiveTotal = all.Count(a => !a.IsResolved);
            ViewBag.ResolvedTotal = all.Count(a => a.IsResolved);

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(int id)
        {
            var result = await _alertService.ResolveAlertAsync(id);
            if (!result.Success)
                TempData["Error"] = result.Error;
            else
                TempData["Success"] = "Alert marked as resolved.";

            return RedirectToAction(nameof(Index));
        }
    }
}
