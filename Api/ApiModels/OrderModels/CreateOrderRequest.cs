namespace EcommerceApi.Api.ApiModels.OrderModels
{
    public class CreateOrderItemRequest
    {
        public Guid ProductId { get; set; }
        public int Quantity { get; set; }
    }
    public class CreateOrderRequest
    {
        public string? IdempotencyKey { get; set; }
        public List<CreateOrderItemRequest> Items { get; set; } = new List<CreateOrderItemRequest>();
    }
}
