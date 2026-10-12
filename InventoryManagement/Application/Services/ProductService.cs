using InventoryManagement.Application.Interfaces;
using InventoryManagement.Models;
using InventoryManagement.Data.Repositories;

namespace InventoryManagement.Application.Services
{
    public class ProductService : IProductService
    {
        private readonly IRepository<Product> _productRepository;
        private readonly IRepository<InventoryTransaction> _transactionRepository;

        public ProductService(
            IRepository<Product> productRepository,
            IRepository<InventoryTransaction> transactionRepository)
        {
            _productRepository = productRepository;
            _transactionRepository = transactionRepository;
        }

        public async Task<IEnumerable<Product>> GetAllProductsAsync()
        {
            return await _productRepository.GetAllAsync();
        }

        public async Task<Product> GetProductByIdAsync(string productId)
        {
            var results = await _productRepository.FindAsync(p => p.ProductId == productId);
            return results.FirstOrDefault();
        }

        public async Task<(bool Success, List<string> Errors)> CreateProductAsync(Product product)
        {
            var errors = new List<string>();

            var exists = await _productRepository.ExistsAsync(p => p.ProductId == product.ProductId);
            if (exists)
                errors.Add($"A product with ID '{product.ProductId}' already exists.");

            if (product.UnitCost <= 0)
                errors.Add("Unit cost must be greater than zero.");

            if (product.SellingPrice <= 0)
                errors.Add("Selling price must be greater than zero.");

            if (product.LeadTimeDays <= 0)
                errors.Add("Lead time must be at least 1 day.");

            if (errors.Any())
                return (false, errors);

            product.CreatedDate = DateTime.Now;
            await _productRepository.AddAsync(product);
            await _productRepository.SaveChangesAsync();

            return (true, new List<string>());
        }

        public async Task<(bool Success, List<string> Errors)> UpdateProductAsync(Product product)
        {
            var errors = new List<string>();

            var existing = await GetProductByIdAsync(product.ProductId);
            if (existing == null)
            {
                errors.Add("Product not found.");
                return (false, errors);
            }

            if (product.UnitCost <= 0)
                errors.Add("Unit cost must be greater than zero.");

            if (product.SellingPrice <= 0)
                errors.Add("Selling price must be greater than zero.");

            if (product.LeadTimeDays <= 0)
                errors.Add("Lead time must be at least 1 day.");

            if (errors.Any())
                return (false, errors);

            existing.ProductName = product.ProductName;
            existing.Category = product.Category;
            existing.Unit = product.Unit;
            existing.UnitCost = product.UnitCost;
            existing.SellingPrice = product.SellingPrice;
            existing.Supplier = product.Supplier;
            existing.LeadTimeDays = product.LeadTimeDays;
            existing.ShelfLifeDays = product.ShelfLifeDays;
            existing.IsPerishable = product.IsPerishable;
            existing.ReorderLevel = product.ReorderLevel;
            existing.SafetyStock = product.SafetyStock;

            await _productRepository.SaveChangesAsync();

            return (true, new List<string>());
        }

        public async Task<(bool Success, string Error)> DeleteProductAsync(string productId)
        {
            var hasTransactions = await _transactionRepository.ExistsAsync(
                t => t.ProductId == productId);

            if (hasTransactions)
                return (false, "Cannot delete a product that has stock records. Remove its transactions first.");

            var product = await GetProductByIdAsync(productId);
            if (product == null)
                return (false, "Product not found.");

            await _productRepository.UpdateAsync(product);
            var all = await _productRepository.FindAsync(p => p.ProductId == productId);
            foreach (var p in all)
                await _productRepository.UpdateAsync(p);

            await DeleteProductDirectAsync(productId);

            return (true, string.Empty);
        }

        private async Task DeleteProductDirectAsync(string productId)
        {
            var product = await GetProductByIdAsync(productId);
            if (product != null)
            {
                await _productRepository.DeleteAsync(productId);
            }
        }
    }

}
