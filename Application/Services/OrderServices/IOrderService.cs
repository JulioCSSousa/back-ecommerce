using EcommerceApi.Api.ApiModels.OrderModels;

namespace EcommerceApi.Application.Services.OrderServices
{
    public interface IOrderService
    {
        Task<OrderResponse> CreateOrderAsync(string userId, CreateOrderRequest request);
        Task<OrderResponse?> GetByIdAsync(string userId, Guid orderId, bool isAdmin);
        Task<IEnumerable<OrderResponse>> GetAllAsync();
    }
}