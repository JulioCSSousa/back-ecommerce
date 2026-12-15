using EcommerceApi.Api.ApiModels.OrderModels;
using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Application.Services.OrderServices
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPixPaymentService _pixPaymentService;

        public OrderService(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            IUnitOfWork unitOfWork,
            IPixPaymentService pixPaymentService)
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _unitOfWork = unitOfWork;
            _pixPaymentService = pixPaymentService;
        }

        public class InsufficientStockException : Exception
        {
            public Guid ProductId { get; }
            public string ProductName { get; }
            public int RequestedQuantity { get; }
            public int AvailableStock { get; }

            public InsufficientStockException(Guid productId, string productName, int requestedQuantity, int availableStock)
                : base($"Estoque insuficiente para o produto '{productName}' (ID {productId}). Solicitado: {requestedQuantity}, disponível: {availableStock}.")
            {
                ProductId = productId;
                ProductName = productName;
                RequestedQuantity = requestedQuantity;
                AvailableStock = availableStock;
            }
        }
        public async Task<OrderResponse> CreateOrderAsync(string userId, CreateOrderRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("O usuário é obrigatório.", nameof(userId));
            }

            if (request.Items == null || request.Items.Count == 0)
            {
                throw new ArgumentException("O pedido deve conter ao menos um item.");
            }

            if (request.Items.Any(i => i.Quantity <= 0))
            {
                throw new ArgumentException("A quantidade de cada item deve ser maior que zero.");
            }

            // 1. Idempotência: evita criar dois pedidos em duplo clique ou retry
            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                var existingOrder = await _orderRepository.GetByIdempotencyKeyAsync(userId, request.IdempotencyKey);
                if (existingOrder != null)
                {
                    return await AddPixPaymentAsync(existingOrder);
                }
            }

            // Agrupa itens repetidos para validar o estoque total por produto
            var groupedItems = request.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            var productIds = groupedItems.Select(x => x.ProductId).ToList();

            await _unitOfWork.BeginTransactionAsync();

            try
            {
                var products = await _productRepository.GetByMultiIdsAsync(productIds);
                var productsById = products.ToDictionary(p => p.Id);

                var order = new Order
                {
                    OrderId = Guid.NewGuid(),
                    UserId = userId,
                    CreatedAtUtc = DateTime.UtcNow,
                    Status = OrderStatus.PendingPayment,
                    IdempotencyKey = request.IdempotencyKey
                };

                decimal totalAmount = 0;

                foreach (var itemRequest in groupedItems)
                {
                    if (!productsById.TryGetValue(itemRequest.ProductId, out var product))
                    {
                        throw new KeyNotFoundException($"Produto {itemRequest.ProductId} não encontrado.");
                    }

                    // Ajuste os nomes das propriedades conforme a sua entidade Product (ex.: Stock / Preco)
                    if (product.Stock < itemRequest.Quantity)
                    {
                        throw new InsufficientStockException(
                            product.Id,
                            product.Name,
                            itemRequest.Quantity,
                            product.Stock);
                    }

                    var reserved = await _productRepository.ReserveStockAsync(product.Id, itemRequest.Quantity);
                    if (!reserved)
                    {
                        throw new InsufficientStockException(
                            product.Id,
                            product.Name,
                            itemRequest.Quantity,
                            product.Stock);
                    }

                    product.SetStock(product.Stock - itemRequest.Quantity);

                    var unitPrice = product.Price;
                    var subtotal = unitPrice * itemRequest.Quantity;
                    totalAmount += subtotal;

                    order.Items.Add(new OrderItem
                    {
                        OrderItemId = Guid.NewGuid(),
                        OrderId = order.OrderId,
                        ProductId = product.Id,
                        Quantity = itemRequest.Quantity,
                        UnitPrice = unitPrice,
                        Subtotal = subtotal
                    });
                }

                order.TotalAmount = totalAmount;

                await _orderRepository.CreateAsync(order);
                await _unitOfWork.CommitAsync();

                return await AddPixPaymentAsync(order, productsById);
            }
            catch (DbUpdateException) when (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                await _unitOfWork.RollbackAsync();

                var existingOrder = await _orderRepository.GetByIdempotencyKeyAsync(userId, request.IdempotencyKey);
                if (existingOrder != null)
                {
                    return await AddPixPaymentAsync(existingOrder, persistTxId: false);
                }

                throw;
            }
            catch
            {
                await _unitOfWork.RollbackAsync();
                throw;
            }
        }
        private async Task<OrderResponse> AddPixPaymentAsync(
            Order order,
            Dictionary<Guid, Product>? productsById = null,
            bool persistTxId = true)
        {
            var payment = await _pixPaymentService.CreateOrGetOrderChargeAsync(order.OrderId, order.TotalAmount);
            if (persistTxId && order.PixTxId != payment.TxId)
            {
                order.PixTxId = payment.TxId;
                await _unitOfWork.CommitAsync();
            }

            return MapToResponse(order, productsById, payment);
        }

        private static OrderResponse MapToResponse(
            Order order,
            Dictionary<Guid, Product>? productsById = null,
            PixPaymentDetails? pixPayment = null)
        {
            return new OrderResponse
            {
                OrderId = order.OrderId,
                UserId = order.UserId,
                CreatedAtUtc = order.CreatedAtUtc,
                Status = order.Status.ToString(),
                TotalAmount = order.TotalAmount,
                PixTxId = pixPayment?.TxId ?? order.PixTxId,
                PixCopyPaste = pixPayment?.CopyPasteCode,
                PixQrCodeImage = pixPayment?.QrCodeImage,
                Items = order.Items.Select(item => new OrderItemResponse
                {
                    ProductId = item.ProductId,
                    ProductName = productsById != null && productsById.TryGetValue(item.ProductId, out var p)
                        ? p.Name
                        : item.Product?.Name ?? string.Empty,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    Subtotal = item.Subtotal
                }).ToList()
            };
        }

         public async Task<OrderResponse?> GetByIdAsync(string userId, Guid orderId, bool isAdmin)
         {
             var order = await _orderRepository.GetByIdAsync(orderId);
             if (order == null || (!isAdmin && order.UserId != userId))
             {
                 return null;
             }
             return MapToResponse(order);
         }
         public async Task<IEnumerable<OrderResponse>> GetAllAsync()
        {
            var orders = await _orderRepository.GetAllAsync();
            return orders.Select(order => MapToResponse(order)).ToList();
        }
    }
}
