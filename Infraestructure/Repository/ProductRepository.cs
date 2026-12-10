
using Microsoft.EntityFrameworkCore;

public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _context;
    public ProductRepository(AppDbContext context){
        _context = context;
    }

    public async Task Create(Product product)
    {
        if(product == null){
        throw new ArgumentNullException("Product not found");
        }
        _context.Products.Add(product);
        await _context.SaveChangesAsync();
    }

    public async Task Delete(Product product)
    {
        if (product == null){
            throw new ArgumentNullException("Product not found");
        }
        _context.Products.Remove(product);
        await _context.SaveChangesAsync();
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

    public async Task<Product> GetByIdAsync(Guid id)
    {
        return await _context.Products.FirstOrDefaultAsync(x => x.Id == id);
    }

    public  async Task Update(Product product)
    {
        _context.Update(product);
        await _context.SaveChangesAsync();
    }
}