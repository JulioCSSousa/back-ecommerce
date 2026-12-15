using EcommerceApi.Infraestructure.Interfaces;
using EcommerceApi.Infraestructure.Repository;
using Microsoft.EntityFrameworkCore.Storage;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IProductRepository? _product;
    private IOrderRepository? _order;
    private IDbContextTransaction? _transaction;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public IProductRepository ProductRepository
    {
        get
        {
            if (_product == null)
            {
                _product = new ProductRepository(_context);
            }

            return _product;
        }

    }
    public IOrderRepository OrderRepository
    {
        get
        {
            if (_order == null)
            {
                _order = new OrderRepository(_context);
            }

            return _order;
        }
    }
    public async Task<int> CommitAsync()
    {
        try
        {
            var affectedRows = await _context.SaveChangesAsync();

            if (_transaction != null)
            {
                await _transaction.CommitAsync();
                await _transaction.DisposeAsync();
                _transaction = null;
            }

            return affectedRows;
        }
        catch
        {
            await RollbackAsync();
            throw;
        }
    }

    public void Dispose()
    {
        if (_transaction != null)
        {
            _transaction.Dispose();
            _transaction = null;
        }
    }

    public async Task RollbackAsync()
    {
        if (_transaction != null)
        {
            try
            {
                await _transaction.RollbackAsync();
            }
            finally
            {
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }
    }

    public async Task BeginTransactionAsync()
    {
        if (_transaction != null)
        {
            return;
        }

        _transaction = await _context.Database.BeginTransactionAsync();
    }
}
