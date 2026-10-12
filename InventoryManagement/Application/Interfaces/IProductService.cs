using InventoryManagement.Models;

namespace InventoryManagement.Application.Interfaces
{
    public interface IProductService
    {
        Task<IEnumerable<Product>> GetAllProductsAsync();
        Task<Product> GetProductByIdAsync(string productId);
        Task<(bool Success, List<string> Errors)> CreateProductAsync(Product product);
        Task<(bool Success, List<string> Errors)> UpdateProductAsync(Product product);
        Task<(bool Success, string Error)> DeleteProductAsync(string productId);
    }
}
