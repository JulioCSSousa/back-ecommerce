using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace SecurityTest;

public class PaymentRulesTests
{
    [Fact]
    public async Task OwnerConfirmsPendingPaymentOnlyOnce()
    {
        var repository = new PaymentOrders();
        var service = new SimulatedPaymentConfirmationService(repository, new DevelopmentEnvironment(), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payment:Provider"] = "Simulation" }).Build());
        var id = Guid.NewGuid();
        var first = await service.ConfirmAsync(id, id.ToString("N"), "owner", false);
        var second = await service.ConfirmAsync(id, id.ToString("N"), "owner", false);
        Xunit.Assert.Equal(SimulatedPaymentConfirmationResult.Confirmed, first);
        Xunit.Assert.Equal(SimulatedPaymentConfirmationResult.Confirmed, second);
        Xunit.Assert.Equal(OrderStatus.Paid, repository.Status);
        Xunit.Assert.Equal(1, repository.Updates);
    }

    [Xunit.Theory]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Shipped)]
    public async Task NonPendingOrderCannotBeConfirmed(OrderStatus status)
    {
        var repository = new PaymentOrders { Status = status };
        var service = CreateService(repository, "Simulation");
        var id = Guid.NewGuid();
        var result = await service.ConfirmAsync(id, id.ToString("N"), "owner", false);
        Xunit.Assert.Equal(SimulatedPaymentConfirmationResult.Conflict, result);
        Xunit.Assert.Equal(status, repository.Status);
        Xunit.Assert.Equal(0, repository.Updates);
    }

    [Fact]
    public async Task AnotherCustomerCannotConfirmOrder()
    {
        var repository = new PaymentOrders();
        var service = CreateService(repository, "Simulation");
        var id = Guid.NewGuid();
        var result = await service.ConfirmAsync(id, id.ToString("N"), "other", false);
        Xunit.Assert.Equal(SimulatedPaymentConfirmationResult.NotFound, result);
        Xunit.Assert.Equal(OrderStatus.PendingPayment, repository.Status);
        Xunit.Assert.Equal(0, repository.Updates);
    }

    [Fact]
    public async Task DisabledSimulationDoesNotUpdateOrder()
    {
        var repository = new PaymentOrders();
        var service = CreateService(repository, "Efi");
        var id = Guid.NewGuid();
        var result = await service.ConfirmAsync(id, id.ToString("N"), "owner", false);
        Xunit.Assert.Equal(SimulatedPaymentConfirmationResult.NotFound, result);
        Xunit.Assert.Equal(0, repository.Calls);
    }

    private static SimulatedPaymentConfirmationService CreateService(PaymentOrders repository, string provider) =>
        new(repository, new DevelopmentEnvironment(), new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Payment:Provider"] = provider }).Build());

    private sealed class DevelopmentEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class PaymentOrders : IOrderRepository
    {
        public OrderStatus Status { get; set; } = OrderStatus.PendingPayment;
        public int Updates { get; private set; }
        public int Calls { get; private set; }
        public Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
        {
            Calls++;
            if (userId != "owner" || Status != OrderStatus.PendingPayment) return Task.FromResult(0);
            Status = OrderStatus.Paid;
            Updates++;
            return Task.FromResult(1);
        }
        public Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId, string userId, bool isAdmin) => Task.FromResult<OrderStatus?>(userId == "owner" ? Status : null);
        public Task<Order?> GetByIdAsync(Guid orderId) => throw new NotSupportedException();
        public Task<IEnumerable<Order>> GetAllAsync() => throw new NotSupportedException();
        public Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey) => throw new NotSupportedException();
        public Task CreateAsync(Order order) => throw new NotSupportedException();
    }
}
