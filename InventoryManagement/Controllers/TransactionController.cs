using InventoryManagement.Application.Interfaces;
using InventoryManagement.Helpers;
using InventoryManagement.Models;
using InventoryManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Controllers
{
    public class InventoryTransactionController : Controller
    {
        private readonly ITransactionService _service;
        private const int PageSize = 20;

        public InventoryTransactionController(ITransactionService service)
        {
            _service = service;
        }

        public async Task<IActionResult> Index(string period = "all", int page = 1)
        {
            var transactions = await _service.GetAllTransactionsAsync();

            var now = DateTime.Now;

            int daysSinceMonday = ((int)now.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
            var startOfWeek = now.Date.AddDays(-daysSinceMonday);

            var startOfMonth = new DateTime(now.Year, now.Month, 1);

            var startOfYear = new DateTime(now.Year, 1, 1);

            var filtered = period switch
            {
                "weekly" => transactions.Where(t =>
                    t.TransactionDate >= startOfWeek && t.TransactionDate <= now),
                "monthly" => transactions.Where(t =>
                    t.TransactionDate >= startOfMonth && t.TransactionDate <= now),
                "yearly" => transactions.Where(t =>
                    t.TransactionDate >= startOfYear && t.TransactionDate <= now),
                _ => transactions.Where(t => t.TransactionDate <= now)
            };

            var paged = PaginatedList<InventoryTransaction>.Create(
                filtered.OrderByDescending(t => t.TransactionDate),
                page, PageSize);

            ViewBag.Period = period;
            return View(paged);
        }

        public async Task<IActionResult> Create()
        {
            var viewModel = await _service.PrepareCreateViewModelAsync();
            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TransactionCreateViewModel viewModel)
        {
            if (!ModelState.IsValid)
            {
                viewModel.Products = await _service.GetProductSelectListAsync();
                return View(viewModel);
            }
            var result = await _service.CreateTransactionAsync(viewModel);
            if (!result.Success)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error);
                viewModel.Products = await _service.GetProductSelectListAsync();
                return View(viewModel);
            }
            return RedirectToAction(nameof(Index));
        }

        //public async Task<IActionResult> Details(int? id)
        //{
        //    if (id == null) return NotFound();
        //    var transaction = await _service.GetTransactionByIdAsync(id.Value);
        //    if (transaction == null) return NotFound();
        //    return View(transaction);
        //}

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var viewModel = await _service.PrepareEditViewModelAsync(id.Value);
            if (viewModel == null) return NotFound();
            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TransactionCreateViewModel viewModel)
        {
            if (!ModelState.IsValid)
            {
                viewModel.Products = await _service.GetProductSelectListAsync();
                return View(viewModel);
            }
            var result = await _service.UpdateTransactionAsync(id, viewModel);
            if (!result.Success)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error);
                viewModel.Products = await _service.GetProductSelectListAsync();
                return View(viewModel);
            }
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var transaction = await _service.GetTransactionByIdAsync(id.Value);
            if (transaction == null) return NotFound();
            return View(transaction);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            await _service.DeleteTransactionAsync(id);
            return RedirectToAction(nameof(Index));
        }
    }
}