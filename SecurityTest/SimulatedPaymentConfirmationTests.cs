using System.Reflection;
using EcommerceApi.Api.Controllers;
using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace SecurityTest;

public class SimulatedPaymentConfirmationTests
{
    private static readonly Guid OrderId = Guid.Parse("83e5e0d1-6152-4c63-9c2c-f6f311756f1b");
    private static readonly string TxId = OrderId.ToString("N");

    [Test]
    public async Task PendingOrderIsConfirmedAndRetryIsIdempotent()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var service = CreateService(repository);

        var first = await service.ConfirmAsync(OrderId, TxId);
        var second = await service.ConfirmAsync(OrderId, TxId);

        Assert.That(first, Is.EqualTo(SimulatedPaymentConfirmationResult.Confirmed));
        Assert.That(second, Is.EqualTo(SimulatedPaymentConfirmationResult.Confirmed));
        Assert.That(repository.Status, Is.EqualTo(OrderStatus.Paid));
        Assert.That(repository.Updates, Is.EqualTo(1));
    }

    [TestCase(OrderStatus.Cancelled)]
    [TestCase(OrderStatus.Shipped)]
    public async Task NonPendingOrdersCannotBeMarkedPaid(OrderStatus status)
    {
        var repository = new FakeOrderRepository(status, TxId);
        var result = await CreateService(repository).ConfirmAsync(OrderId, TxId);

        Assert.That(result, Is.EqualTo(SimulatedPaymentConfirmationResult.Conflict));
        Assert.That(repository.Status, Is.EqualTo(status));
        Assert.That(repository.Updates, Is.Zero);
    }

    [Test]
    public async Task UnknownOrUnpersistedTransactionIsNotConfirmed()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, null);
        var service = CreateService(repository);

        Assert.That(await service.ConfirmAsync(OrderId, TxId), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await service.ConfirmAsync(OrderId, "wrong"), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await service.ConfirmAsync(Guid.NewGuid(), TxId), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(repository.Status, Is.EqualTo(OrderStatus.PendingPayment));
        Assert.That(repository.Updates, Is.Zero);
    }

    [Test]
    public async Task ConfirmationIsDisabledOutsideDevelopmentOrForAnotherProvider()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var production = new TestEnvironment { EnvironmentName = Environments.Production };
        var development = new TestEnvironment { EnvironmentName = Environments.Development };
        var outsideDevelopment = new SimulatedPaymentConfirmationService(repository, production, Configuration("Simulation"));
        var otherProvider = new SimulatedPaymentConfirmationService(repository, development, Configuration("Efi"));

        Assert.That(await outsideDevelopment.ConfirmAsync(OrderId, TxId), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await otherProvider.ConfirmAsync(OrderId, TxId), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(repository.Calls, Is.Zero);
    }

    [Test]
    public void ConfirmationEndpointRequiresAdmin()
    {
        var controllerAuthorization = typeof(OrderController).GetCustomAttribute<AuthorizeAttribute>();
        var method = typeof(OrderController).GetMethod(nameof(OrderController.ConfirmSimulatedPayment));
        var methodAuthorization = method!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.That(controllerAuthorization, Is.Not.Null);
        Assert.That(methodAuthorization?.Roles, Is.EqualTo("Admin"));
    }

    private static SimulatedPaymentConfirmationService CreateService(FakeOrderRepository repository)
    {
        var environment = new TestEnvironment { EnvironmentName = Environments.Development };
        return new SimulatedPaymentConfirmationService(repository, environment, Configuration("Simulation"));
    }

    private static IConfiguration Configuration(string provider) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Payment:Provider"] = provider })
        .Build();

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        private readonly string? _txId;
        public OrderStatus Status { get; private set; }
        public int Updates { get; private set; }
        public int Calls { get; private set; }

        public FakeOrderRepository(OrderStatus status, string? txId)
        {
            Status = status;
            _txId = txId;
        }

        public Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId)
        {
            Calls++;
            if (orderId != OrderId || _txId != pixTxId || Status != OrderStatus.PendingPayment)
                return Task.FromResult(0);

            Status = OrderStatus.Paid;
            Updates++;
            return Task.FromResult(1);
        }

        public Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId)
        {
            Calls++;
            return Task.FromResult<OrderStatus?>(orderId == OrderId && _txId == pixTxId ? Status : null);
        }

        public Task<Order?> GetByIdAsync(Guid orderId) => throw new NotSupportedException();
        public Task<IEnumerable<Order>> GetAllAsync() => throw new NotSupportedException();
        public Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey) => throw new NotSupportedException();
        public Task CreateAsync(Order order) => throw new NotSupportedException();
    }
}
