using EcommerceApi.Api.ApiModels.OrderModels;
using EcommerceApi.Application.Services.OrderServices;
using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace SecurityTest;

public class OrderRulesTests
{
    [Fact]
    public async Task Create_GroupsItemsCalculatesServerPricesAndReservesStock()
    {
        var fixture = new Fixture(5, 12.50m);
        var response = await fixture.Service.CreateOrderAsync("customer", fixture.Request(1, 2));

        Xunit.Assert.Equal(37.50m, response.TotalAmount);
        Xunit.Assert.Equal("PendingPayment", response.Status);
        Xunit.Assert.Equal(2, fixture.Product.Stock);
        Xunit.Assert.Single(response.Items);
        Xunit.Assert.Equal(3, response.Items[0].Quantity);
        Xunit.Assert.Equal(12.50m, response.Items[0].UnitPrice);
        Xunit.Assert.Equal(37.50m, response.Items[0].Subtotal);
        Xunit.Assert.Equal(response.OrderId.ToString("N"), response.PixTxId);
        Xunit.Assert.Equal(1, fixture.Orders.Created);
        Xunit.Assert.Equal(1, fixture.Products.Reserved);
        Xunit.Assert.Equal(2, fixture.Unit.Commits);
    }

    [Fact]
    public async Task Create_LastUnitDeactivatesProduct()
    {
        var fixture = new Fixture(1, 5m);
        await fixture.Service.CreateOrderAsync("customer", fixture.Request(1));
        Xunit.Assert.Equal(0, fixture.Product.Stock);
        Xunit.Assert.False(fixture.Product.IsActive);
    }

    [Fact]
    public async Task Create_InsufficientStockRollsBackWithoutOrderOrCharge()
    {
        var fixture = new Fixture(1, 5m);
        var error = await Xunit.Assert.ThrowsAsync<OrderService.InsufficientStockException>(() => fixture.Service.CreateOrderAsync("customer", fixture.Request(2)));
        Xunit.Assert.Equal(1, error.AvailableStock);
        Xunit.Assert.Equal(2, error.RequestedQuantity);
        Xunit.Assert.Equal(1, fixture.Unit.Rollbacks);
        Xunit.Assert.Equal(0, fixture.Orders.Created);
        Xunit.Assert.Equal(0, fixture.Payment.Calls);
    }

    [Fact]
    public async Task Create_WhenReservationLosesRaceRollsBack()
    {
        var fixture = new Fixture(2, 5m);
        fixture.Products.AllowReservation = false;
        await Xunit.Assert.ThrowsAsync<OrderService.InsufficientStockException>(() => fixture.Service.CreateOrderAsync("customer", fixture.Request(1)));
        Xunit.Assert.Equal(1, fixture.Unit.Rollbacks);
        Xunit.Assert.Equal(2, fixture.Product.Stock);
        Xunit.Assert.Equal(0, fixture.Orders.Created);
    }

    [Fact]
    public async Task Create_RetryReturnsExistingOrderWithoutAnotherReservation()
    {
        var fixture = new Fixture(3, 5m);
        var first = await fixture.Service.CreateOrderAsync("customer", fixture.Request(1));
        var second = await fixture.Service.CreateOrderAsync("customer", fixture.Request(1));
        Xunit.Assert.Equal(first.OrderId, second.OrderId);
        Xunit.Assert.Equal(1, fixture.Products.Reserved);
        Xunit.Assert.Equal(1, fixture.Orders.Created);
        Xunit.Assert.Equal(2, fixture.Product.Stock);
    }

    [Fact]
    public async Task Create_UnknownProductRollsBack()
    {
        var fixture = new Fixture(1, 5m);
        var request = new CreateOrderRequest { IdempotencyKey = "key", Items = new() { new() { ProductId = Guid.NewGuid(), Quantity = 1 } } };
        await Xunit.Assert.ThrowsAsync<KeyNotFoundException>(() => fixture.Service.CreateOrderAsync("customer", request));
        Xunit.Assert.Equal(1, fixture.Unit.Rollbacks);
        Xunit.Assert.Equal(0, fixture.Orders.Created);
    }

    [Xunit.Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Create_InvalidQuantityIsRejectedBeforeTransaction(int quantity)
    {
        var fixture = new Fixture(5, 5m);
        await Xunit.Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateOrderAsync("customer", fixture.Request(quantity)));
        Xunit.Assert.Equal(0, fixture.Unit.Begins);
    }

    [Fact]
    public async Task Create_RejectsMissingUserAndEmptyItems()
    {
        var fixture = new Fixture(5, 5m);
        await Xunit.Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateOrderAsync("", fixture.Request(1)));
        await Xunit.Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.CreateOrderAsync("customer", new CreateOrderRequest { IdempotencyKey = "key" }));
        Xunit.Assert.Equal(0, fixture.Unit.Begins);
    }

    [Fact]
    public void Product_ZeroStockDeactivatesAndReplenishmentDoesNotReactivate()
    {
        var product = new Product("Test", null, 1m, null, "Casa", 1, true);
        product.SetStock(0);
        Xunit.Assert.False(product.IsActive);
        Xunit.Assert.Throws<InvalidOperationException>(() => product.SetActive(true));
        product.SetStock(2);
        Xunit.Assert.False(product.IsActive);
        product.SetActive(true);
        Xunit.Assert.True(product.IsActive);
        Xunit.Assert.Throws<ArgumentException>(() => product.SetStock(-1));
    }

    private sealed class Fixture
    {
        public Product Product { get; }
        public Orders Orders { get; } = new();
        public Products Products { get; }
        public Unit Unit { get; } = new();
        public Payment Payment { get; } = new();
        public OrderService Service { get; }
        public Fixture(int stock, decimal price)
        {
            Product = new Product("Test", "Description", price, null, "Casa", stock, true);
            Products = new Products(Product);
            Service = new OrderService(Orders, Products, Unit, Payment);
        }
        public CreateOrderRequest Request(params int[] quantities) => new() { IdempotencyKey = "key", Items = quantities.Select(quantity => new CreateOrderItemRequest { ProductId = Product.Id, Quantity = quantity }).ToList() };
    }

    private sealed class Orders : IOrderRepository
    {
        private Order? _order;
        public int Created { get; private set; }
        public Task CreateAsync(Order order) { _order = order; Created++; return Task.CompletedTask; }
        public Task<Order?> GetByIdAsync(Guid orderId) => Task.FromResult(_order?.OrderId == orderId ? _order : null);
        public Task<IEnumerable<Order>> GetAllAsync() => Task.FromResult<IEnumerable<Order>>(_order is null ? Array.Empty<Order>() : new[] { _order });
        public Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey) => Task.FromResult(_order?.UserId == userId && _order.IdempotencyKey == idempotencyKey ? _order : null);
        public Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId, string userId, bool isAdmin) => throw new NotSupportedException();
        public Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId, string userId, bool isAdmin) => throw new NotSupportedException();
    }

    private sealed class Products(Product product) : IProductRepository
    {
        public bool AllowReservation { get; set; } = true;
        public int Reserved { get; private set; }
        public Task<IEnumerable<Product>> GetByMultiIdsAsync(List<Guid> ids) => Task.FromResult<IEnumerable<Product>>(ids.Contains(product.Id) ? new[] { product } : Array.Empty<Product>());
        public Task<bool> ReserveStockAsync(Guid productId, int quantity) { Reserved++; return Task.FromResult(AllowReservation); }
        public Task Create(Product value) => throw new NotSupportedException();
        public Task<IQueryable<Product>> GetAllAsync() => throw new NotSupportedException();
        public Task<IQueryable<Product>> GetAsync(string? txt) => throw new NotSupportedException();
        public Task<IQueryable<Product>> GetByCategory(string? category) => throw new NotSupportedException();
        public Task<Product?> GetByIdAsync(Guid id) => throw new NotSupportedException();
        public Task Update(Product value) => throw new NotSupportedException();
        public Task Delete(Product value) => throw new NotSupportedException();
    }

    private sealed class Unit : IUnitOfWork
    {
        public int Begins { get; private set; }
        public int Commits { get; private set; }
        public int Rollbacks { get; private set; }
        public IProductRepository ProductRepository => throw new NotSupportedException();
        public IOrderRepository OrderRepository => throw new NotSupportedException();
        public Task BeginTransactionAsync() { Begins++; return Task.CompletedTask; }
        public Task<int> CommitAsync() { Commits++; return Task.FromResult(1); }
        public Task RollbackAsync() { Rollbacks++; return Task.CompletedTask; }
        public void Dispose() { }
    }

    private sealed class Payment : IPixPaymentService
    {
        public int Calls { get; private set; }
        public Task<PixPaymentDetails> CreateOrGetOrderChargeAsync(Guid orderId, decimal amount)
        {
            Calls++;
            return Task.FromResult(new PixPaymentDetails(orderId.ToString("N"), "simulated", "image"));
        }
    }
}
