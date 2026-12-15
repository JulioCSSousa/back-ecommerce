using System.ComponentModel.DataAnnotations;
using appointmentApp.Models.Entities;

namespace EcommerceApi.Domain.Models.Entities
{
    public enum OrderStatus
    {
        PendingPayment = 0,
        Paid = 1,
        Shipped = 2,
        Cancelled = 3
    }

    public class Order
    {
        [Key]
        public Guid OrderId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; }
        public OrderStatus Status { get; set; }
        public decimal TotalAmount { get; set; }
        [Required]
        public string IdempotencyKey { get; set; }
        public string? PixTxId { get; set; }

        public List<OrderItem> Items { get; set; } = new List<OrderItem>();
    }

    public class OrderItem
    {
        [Key]
        public Guid OrderItemId { get; set; }
        public Guid OrderId { get; set; }
        public Order? Order { get; set; }

        public Guid ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; } 
        public decimal Subtotal { get; set; }  
    }
}
