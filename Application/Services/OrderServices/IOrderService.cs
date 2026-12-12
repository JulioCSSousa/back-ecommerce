using EcommerceApi.Api.ApiModels.OrderModels;

namespace EcommerceApi.Application.Services.OrderServices
{
    public interface IOrderService
    {
        Task<OrderResponse> CreateOrderAsync(string userId, CreateOrderRequest request);
    }
}