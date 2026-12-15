using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Infraestructure.Repository
{
    public class OrderRepository : IOrderRepository
    {
        private readonly AppDbContext _context;

        public OrderRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Order order)
        {
            await _context.Orders.AddAsync(order);
        }

        public async Task<Order?> GetByIdAsync(Guid orderId)
        {
            return await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);
        }

        public async Task<IEnumerable<Order>> GetAllAsync()
        {
            return await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .ToListAsync();
        }

        public async Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey)
        {
            return await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == idempotencyKey);
        }

        public Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
        {
            return _context.Orders
                .Where(o => o.OrderId == orderId && o.PixTxId == pixTxId && o.Status == OrderStatus.PendingPayment
                    && (isAdmin || o.UserId == userId))
                .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Status, OrderStatus.Paid));
        }

        public Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
        {
            return _context.Orders.AsNoTracking()
                .Where(o => o.OrderId == orderId && o.PixTxId == pixTxId && (isAdmin || o.UserId == userId))
                .Select(o => (OrderStatus?)o.Status)
                .FirstOrDefaultAsync();
        }
    }
}
