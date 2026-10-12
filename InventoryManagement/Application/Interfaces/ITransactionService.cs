using InventoryManagement.Models;
using InventoryManagement.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Application.Interfaces
{
    public interface ITransactionService
    {
        Task<IEnumerable<InventoryTransaction>> GetAllTransactionsAsync();
        Task<InventoryTransaction> GetTransactionByIdAsync(int id);
        Task<TransactionCreateViewModel> PrepareCreateViewModelAsync();
        Task<TransactionCreateViewModel> PrepareEditViewModelAsync(int id);
        Task<(bool Success, List<string> Errors)> CreateTransactionAsync(TransactionCreateViewModel viewModel);
        Task<(bool Success, List<string> Errors)> UpdateTransactionAsync(int id, TransactionCreateViewModel viewModel);
        Task DeleteTransactionAsync(int id);
        Task<List<SelectListItem>> GetProductSelectListAsync();
    }
}