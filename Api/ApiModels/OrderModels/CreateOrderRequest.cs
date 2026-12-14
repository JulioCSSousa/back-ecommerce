using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Api.ApiModels.OrderModels
{
    public class CreateOrderItemRequest
    {
        public Guid ProductId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "A quantidade deve ser maior que zero.")]
        public int Quantity { get; set; }
    }

    public class CreateOrderRequest
    {
        [Required(ErrorMessage = "A chave de idempotência é obrigatória.")]
        public string IdempotencyKey { get; set; }

        [Required(ErrorMessage = "A lista de itens é obrigatória.")]
        [MinLength(1, ErrorMessage = "O pedido deve conter ao menos um item.")]
        public List<CreateOrderItemRequest> Items { get; set; } = new();
    }
}
