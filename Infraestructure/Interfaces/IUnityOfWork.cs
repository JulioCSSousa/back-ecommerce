using EcommerceApi.Infraestructure.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IProductRepository ProductRepository { get; }
    IOrderRepository OrderRepository { get; }
    Task BeginTransactionAsync();
    Task<int> CommitAsync();
    Task RollbackAsync();
}