
using Microsoft.EntityFrameworkCore;

public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _context;
    public ProductRepository(AppDbContext context){
        _context = context;
    }

    public Task Create(Product product)
    {
        if(product == null){
            throw new ArgumentNullException(nameof(product), "Product not found");
        }
        _context.Products.Add(product);
        return Task.CompletedTask;
    }

    public Task Delete(Product product)
    {
        if (product == null){
            throw new ArgumentNullException(nameof(product), "Product not found");
        }
        _context.Products.Remove(product);
        return Task.CompletedTask;
    }

    public Task<IQueryable<Product>> GetAllAsync()
    {
        return Task.FromResult<IQueryable<Product>>(_context.Products.AsQueryable());
    }

    public Task<IQueryable<Product>> GetAsync(string? txt)
    {
        var query = _context.Products.Where(p => p.IsActive);
        if (!string.IsNullOrEmpty(txt))
        {
            query = query.Where(p => p.Name.Contains(txt) || (p.Description != null && p.Description.Contains(txt)));
        }

        return Task.FromResult<IQueryable<Product>>(query);
    }

    public Task<IQueryable<Product>> GetByCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return Task.FromResult<IQueryable<Product>>(_context.Products.Where(p => false));
        }

        return Task.FromResult<IQueryable<Product>>(
            _context.Products.Where(p => p.IsActive && p.Category != null && p.Category.ToLower() == category.ToLower()));
    }

    public async Task<Product?> GetByIdAsync(Guid id)
    {
        return await _context.Products.FirstOrDefaultAsync(x => x.Id == id);
    }
    public async Task<IEnumerable<Product>> GetByMultiIdsAsync(List<Guid> ids)
    {
        return await _context.Products.Where(x => ids.Contains(x.Id)).ToListAsync();
    }

    public Task Update(Product product)
    {
        if (product == null)
        {
            throw new ArgumentNullException(nameof(product), "Product not found");
        }
        _context.Update(product);
        return Task.CompletedTask;
    }

    public async Task<bool> ReserveStockAsync(Guid productId, int quantity)
    {
        var affectedRows = await _context.Products
            .Where(p => p.Id == productId && p.Stock >= quantity)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.Stock, p => p.Stock - quantity)
                .SetProperty(p => p.IsActive, p => p.IsActive && p.Stock > quantity));

        return affectedRows == 1;
    }
}