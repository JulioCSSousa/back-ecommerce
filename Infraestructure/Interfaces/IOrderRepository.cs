using EcommerceApi.Domain.Models.Entities;

namespace EcommerceApi.Infraestructure.Interfaces
{
    public interface IOrderRepository
    {
        Task<Order?> GetByIdAsync(Guid orderId);
        Task<IEnumerable<Order>> GetAllAsync();
        Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey);
        Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId, string userId, bool isAdmin);
        Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId, string userId, bool isAdmin);
        Task CreateAsync(Order order);
    }
}
