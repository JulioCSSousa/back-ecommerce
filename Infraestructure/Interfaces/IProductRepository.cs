public interface IProductRepository
{
    Task Create(Product product);
    Task<IQueryable<Product>> GetAllAsync();
    Task<IQueryable<Product>> GetAsync(string? txt);
    Task<IQueryable<Product>> GetByCategory(string? category);
    Task<Product?> GetByIdAsync(Guid id);
    Task<IEnumerable<Product>> GetByMultiIdsAsync(List<Guid> ids);
    Task Update(Product product);
    Task Delete(Product product);
    Task<bool> ReserveStockAsync(Guid productId, int quantity);
}