using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Xunit;

namespace SecurityTest;

public class ProductServiceTests
{
    [Fact]
    public async Task CreateUpdateAndDeletePersistAndCommit()
    {
        var repository = new Products();
        var unit = new Unit();
        var service = new ProductService(repository, unit);
        var product = new Product("Test", null, 10m, null, "Casa", 2, true);

        await service.Create(product);
        Xunit.Assert.Same(product, repository.Current);
        await service.Update(product);
        Xunit.Assert.Equal(1, repository.Updates);
        await service.Delete(product);
        Xunit.Assert.Null(repository.Current);
        Xunit.Assert.Equal(3, unit.Commits);
    }

    [Fact]
    public async Task NullProductIsRejectedWithoutCommitting()
    {
        var unit = new Unit();
        var service = new ProductService(new Products(), unit);
        await Xunit.Assert.ThrowsAsync<ArgumentNullException>(() => service.Create(null!));
        await Xunit.Assert.ThrowsAsync<ArgumentNullException>(() => service.Delete(null!));
        await Xunit.Assert.ThrowsAsync<NullReferenceException>(() => service.Update(null!));
        Xunit.Assert.Equal(0, unit.Commits);
    }

    private sealed class Products : IProductRepository
    {
        public Product? Current { get; private set; }
        public int Updates { get; private set; }
        public Task Create(Product product) { Current = product; return Task.CompletedTask; }
        public Task Update(Product product) { Updates++; return Task.CompletedTask; }
        public Task Delete(Product product) { Current = null; return Task.CompletedTask; }
        public Task<IQueryable<Product>> GetAllAsync() => throw new NotSupportedException();
        public Task<IQueryable<Product>> GetAsync(string? txt) => throw new NotSupportedException();
        public Task<IQueryable<Product>> GetByCategory(string? category) => throw new NotSupportedException();
        public Task<Product?> GetByIdAsync(Guid id) => throw new NotSupportedException();
        public Task<IEnumerable<Product>> GetByMultiIdsAsync(List<Guid> ids) => throw new NotSupportedException();
        public Task<bool> ReserveStockAsync(Guid productId, int quantity) => throw new NotSupportedException();
    }

    private sealed class Unit : IUnitOfWork
    {
        public int Commits { get; private set; }
        public IProductRepository ProductRepository => throw new NotSupportedException();
        public IOrderRepository OrderRepository => throw new NotSupportedException();
        public Task BeginTransactionAsync() => throw new NotSupportedException();
        public Task<int> CommitAsync() { Commits++; return Task.FromResult(1); }
        public Task RollbackAsync() => throw new NotSupportedException();
        public void Dispose() { }
    }
}
