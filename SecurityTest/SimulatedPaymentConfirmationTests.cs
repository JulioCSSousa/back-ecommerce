using System.Reflection;
using System.Security.Claims;
using EcommerceApi.Api.Controllers;
using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

        var first = await service.ConfirmAsync(OrderId, TxId, "owner", false);
        var second = await service.ConfirmAsync(OrderId, TxId, "owner", false);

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
        var result = await CreateService(repository).ConfirmAsync(OrderId, TxId, "owner", false);

        Assert.That(result, Is.EqualTo(SimulatedPaymentConfirmationResult.Conflict));
        Assert.That(repository.Status, Is.EqualTo(status));
        Assert.That(repository.Updates, Is.Zero);
    }

    [Test]
    public async Task UnknownOrUnpersistedTransactionIsNotConfirmed()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, null);
        var service = CreateService(repository);

        Assert.That(await service.ConfirmAsync(OrderId, TxId, "owner", false), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await service.ConfirmAsync(OrderId, "wrong", "owner", false), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await service.ConfirmAsync(Guid.NewGuid(), TxId, "owner", false), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(repository.Status, Is.EqualTo(OrderStatus.PendingPayment));
        Assert.That(repository.Updates, Is.Zero);
    }

    [Test]
    public async Task ConfirmationIsDisabledWithoutExplicitProductionOptInOrForAnotherProvider()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var production = new TestEnvironment { EnvironmentName = Environments.Production };
        var development = new TestEnvironment { EnvironmentName = Environments.Development };
        var withoutOptIn = new SimulatedPaymentConfirmationService(repository, production, Configuration("Simulation"));
        var otherProvider = new SimulatedPaymentConfirmationService(repository, development, Configuration("Efi"));

        Assert.That(await withoutOptIn.ConfirmAsync(OrderId, TxId, "owner", false), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(await otherProvider.ConfirmAsync(OrderId, TxId, "owner", false), Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(repository.Calls, Is.Zero);
    }

    [Test]
    public async Task ProductionOptInAllowsSimulatedChargeAndConfirmation()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var production = new TestEnvironment { EnvironmentName = Environments.Production };
        var configuration = Configuration("Simulation", "true");
        var paymentService = new SimulatedPixPaymentService(production, configuration);
        var confirmation = new SimulatedPaymentConfirmationService(repository, production, configuration);

        var charge = await paymentService.CreateOrGetOrderChargeAsync(OrderId, 50m);
        var result = await confirmation.ConfirmAsync(OrderId, charge.TxId, "owner", false);

        Assert.That(charge.TxId, Is.EqualTo(TxId));
        Assert.That(charge.CopyPasteCode, Does.Contain("SIMULACAO-NAO-PAGAVEL"));
        Assert.That(charge.QrCodeImage, Does.StartWith("data:image/svg+xml;base64,"));
        Assert.That(result, Is.EqualTo(SimulatedPaymentConfirmationResult.Confirmed));
        Assert.That(repository.Status, Is.EqualTo(OrderStatus.Paid));
    }

    [TestCase(null, "Simulation", false)]
    [TestCase("false", "Simulation", false)]
    [TestCase("invalid", "Simulation", false)]
    [TestCase("true", "Efi", false)]
    [TestCase("true", "Simulation", true)]
    public void ProductionRequiresBothSimulationProviderAndExplicitOptIn(string? optIn, string provider, bool expected)
    {
        var environment = new TestEnvironment { EnvironmentName = Environments.Production };
        var configuration = Configuration(provider, optIn);
        Assert.That(SimulationSettings.IsEnabled(environment, configuration), Is.EqualTo(expected));
        if (!expected)
        {
            Assert.Throws<InvalidOperationException>(() => new SimulatedPixPaymentService(environment, configuration));
        }
    }

    [Test]
    public void NonProductionNonDevelopmentEnvironmentRemainsDisabled()
    {
        var environment = new TestEnvironment { EnvironmentName = "Staging" };
        Assert.That(SimulationSettings.IsEnabled(environment, Configuration("Simulation", "true")), Is.False);
    }

    [TestCase(OrderStatus.PendingPayment)]
    [TestCase(OrderStatus.Paid)]
    [TestCase(OrderStatus.Cancelled)]
    public async Task AnotherCustomerCannotConfirmOrSeePaymentStatus(OrderStatus status)
    {
        var repository = new FakeOrderRepository(status, TxId);
        var result = await CreateService(repository).ConfirmAsync(OrderId, TxId, "other", false);

        Assert.That(result, Is.EqualTo(SimulatedPaymentConfirmationResult.NotFound));
        Assert.That(repository.Status, Is.EqualTo(status));
        Assert.That(repository.Updates, Is.Zero);
    }

    [Test]
    public async Task AdministratorCanConfirmAnotherUsersOrder()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var result = await CreateService(repository).ConfirmAsync(OrderId, TxId, "admin", true);

        Assert.That(result, Is.EqualTo(SimulatedPaymentConfirmationResult.Confirmed));
        Assert.That(repository.Status, Is.EqualTo(OrderStatus.Paid));
    }

    [Test]
    public void ConfirmationEndpointRequiresAuthenticationWithoutAdminRole()
    {
        var controllerAuthorization = typeof(OrderController).GetCustomAttribute<AuthorizeAttribute>();
        var method = typeof(OrderController).GetMethod(nameof(OrderController.ConfirmSimulatedPayment));
        var methodAuthorization = method!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.That(controllerAuthorization, Is.Not.Null);
        Assert.That(methodAuthorization?.Roles, Is.Null);
    }

    [TestCase("owner", false, typeof(NoContentResult))]
    [TestCase("other", false, typeof(NotFoundResult))]
    [TestCase("admin", true, typeof(NoContentResult))]
    public async Task ControllerUsesAuthenticatedIdentityForConfirmation(string userId, bool isAdmin, Type expectedResult)
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId) };
        if (isAdmin) claims.Add(new Claim(ClaimTypes.Role, "Admin"));
        var controller = new OrderController(null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
            }
        };

        var result = await controller.ConfirmSimulatedPayment(OrderId, TxId, CreateService(repository));

        Assert.That(result, Is.TypeOf(expectedResult));
        Assert.That(repository.Status, Is.EqualTo(userId == "other" ? OrderStatus.PendingPayment : OrderStatus.Paid));
    }

    [Test]
    public async Task ControllerRejectsMissingUserIdentity()
    {
        var repository = new FakeOrderRepository(OrderStatus.PendingPayment, TxId);
        var controller = new OrderController(null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.ConfirmSimulatedPayment(OrderId, TxId, CreateService(repository));

        Assert.That(result, Is.TypeOf<UnauthorizedResult>());
        Assert.That(repository.Calls, Is.Zero);
    }

    private static SimulatedPaymentConfirmationService CreateService(FakeOrderRepository repository)
    {
        var environment = new TestEnvironment { EnvironmentName = Environments.Development };
        return new SimulatedPaymentConfirmationService(repository, environment, Configuration("Simulation"));
    }

    private static IConfiguration Configuration(string provider, string? productionOptIn = null) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Payment:Provider"] = provider,
            ["Payment:AllowSimulationInProduction"] = productionOptIn
        })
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

        public Task<int> MarkPendingPaymentAsPaidAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
        {
            Calls++;
            if (orderId != OrderId || _txId != pixTxId || Status != OrderStatus.PendingPayment || (!isAdmin && userId != "owner"))
                return Task.FromResult(0);

            Status = OrderStatus.Paid;
            Updates++;
            return Task.FromResult(1);
        }

        public Task<OrderStatus?> GetPaymentStatusAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
        {
            Calls++;
            return Task.FromResult<OrderStatus?>(orderId == OrderId && _txId == pixTxId && (isAdmin || userId == "owner") ? Status : null);
        }

        public Task<Order?> GetByIdAsync(Guid orderId) => throw new NotSupportedException();
        public Task<IEnumerable<Order>> GetAllAsync() => throw new NotSupportedException();
        public Task<Order?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey) => throw new NotSupportedException();
        public Task CreateAsync(Order order) => throw new NotSupportedException();
    }
}
