using AutoMapper;
using InventoryManagement.Helpers;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Application.Services
{
    public class TransactionService : ITransactionService
    {
        private readonly IRepository<InventoryTransaction> _transactionRepository;
        private readonly IRepository<Product> _productRepository;
        private readonly IMapper _mapper;
        private readonly ICalculatorService _calculatorService;


        public TransactionService(IRepository<InventoryTransaction> transactionRepository, IRepository<Product> productRepository, IMapper mapper, ICalculatorService calculatorService)
        {
            _transactionRepository = transactionRepository;
            _productRepository = productRepository;
            _mapper = mapper;
            _calculatorService = calculatorService;
        }

        private List<string> ValidateViewModel(TransactionCreateViewModel vm)
        {
            var errors = new List<string>();

            if (vm.TransactionDate.DayOfWeek != DayOfWeek.Monday)
                errors.Add("The starting date must be a Monday.");

            if (vm.StockOut > vm.OpeningStock + vm.StockIn)
                errors.Add("Stock out cannot exceed Opening Stock + Stock In.");

            return errors;
        }

        public async Task<IEnumerable<InventoryTransaction>> GetAllTransactionsAsync()
        {
            return await _transactionRepository.GetAllAsync(t => t.Product);
        }

        public async Task<InventoryTransaction> GetTransactionByIdAsync(int id)
        {
            return await _transactionRepository.GetByIdAsync(id, t => t.Product);
        }

        public async Task<TransactionCreateViewModel> PrepareCreateViewModelAsync()
        {
            var nextMonday = DateHelper.GetNextMonday(DateTime.Now);

            return new TransactionCreateViewModel
            {
                TransactionDate = nextMonday,
                WeekNumber = DateHelper.GetWeekNumber(nextMonday),
                Products = await GetProductSelectListAsync()
            };
        }

        public async Task<TransactionCreateViewModel> PrepareEditViewModelAsync(int id)
        {
            var transaction = await _transactionRepository.GetByIdAsync(id);
            if (transaction == null) return null;

            var viewModel = _mapper.Map<TransactionCreateViewModel>(transaction);
            viewModel.Products = await GetProductSelectListAsync();

            return viewModel;
        }

        public async Task<List<SelectListItem>> GetProductSelectListAsync()
        {
            var products = await _productRepository.GetAllAsync();
            return products
                .OrderBy(p => p.ProductName)
                .Select(p => new SelectListItem
                {
                    Value = p.ProductId,
                    Text = $"{p.ProductId} - {p.ProductName}"
                })
                .ToList();
        }

        public async Task<(bool Success, List<string> Errors)> CreateTransactionAsync(TransactionCreateViewModel viewModel)
        {
            var errors = ValidateViewModel(viewModel);

            var existing = await _transactionRepository.ExistsAsync(t =>
                t.ProductId == viewModel.ProductId
                && t.WeekNumber == viewModel.WeekNumber
                && t.TransactionDate.Year == viewModel.TransactionDate.Year);

            if (existing)
                errors.Add("A record already exists for this product in this week.");

            if (errors.Any())
                return (false, errors);

            var transaction = _mapper.Map<InventoryTransaction>(viewModel);
            transaction.ClosingStock = viewModel.OpeningStock + viewModel.StockIn - viewModel.StockOut;
            transaction.RecordedAt = DateTime.Now;
            transaction.LastModifiedAt = DateTime.Now;

            await _transactionRepository.AddAsync(transaction);
            await _transactionRepository.SaveChangesAsync();

            await _calculatorService.RunAnalysisForProductAsync(transaction.ProductId);

            return (true, new List<string>());
        }

        public async Task<(bool Success, List<string> Errors)> UpdateTransactionAsync(int id, TransactionCreateViewModel viewModel)
        {
            var errors = new List<string>();

            var transaction = await _transactionRepository.GetByIdAsync(id);
            if (transaction == null)
            {
                errors.Add("Transaction not found.");
                return (false, errors);
            }

            errors = ValidateViewModel(viewModel);

            var duplicate = await _transactionRepository.ExistsAsync(t =>
                t.ProductId == viewModel.ProductId
                && t.WeekNumber == viewModel.WeekNumber
                && t.TransactionDate.Year == viewModel.TransactionDate.Year
                && t.TransactionId != id);

            if (duplicate)
                errors.Add("A record already exists for this product in this week.");

            if (errors.Any())
                return (false, errors);

            _mapper.Map(viewModel, transaction);
            transaction.ClosingStock = viewModel.OpeningStock + viewModel.StockIn - viewModel.StockOut; // ← ADD THIS

            transaction.LastModifiedAt = DateTime.Now;

            await _transactionRepository.SaveChangesAsync();

            return (true, new List<string>());
        }

        public async Task DeleteTransactionAsync(int id)
        {
            await _transactionRepository.DeleteAsync(id);
            await _transactionRepository.SaveChangesAsync();
        }
    }
}