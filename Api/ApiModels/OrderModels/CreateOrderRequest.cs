using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Api.ApiModels.OrderModels
{
    public class CreateOrderItemRequest
    {
        public Guid ProductId { get; set; }
        public int Quantity { get; set; }
    }
    public class CreateOrderRequest
    {
        [Required(ErrorMessage = "Este campo é obrigatório")]
        public string IdempotencyKey { get; set; }
        public List<CreateOrderItemRequest> Items { get; set; } = new List<CreateOrderItemRequest>();
    }
}
