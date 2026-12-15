using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using EcommerceApi.Api.ApiModels.OrderModels;
using EcommerceApi.Domain.Models.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace SecurityTest;

public class OrderApiIntegrationTests
{
    private const string Key = "test-only-key-for-integration-1234567890";

    [Fact]
    public async Task CreateWithoutTokenReturnsUnauthorized()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/orders", new { idempotencyKey = "test", items = Array.Empty<object>() });
        Xunit.Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateWithEmptyItemsReturnsBadRequest()
    {
        using var factory = new TestApiFactory();
        using var client = AuthorizedClient(factory, "customer");
        var response = await client.PostAsJsonAsync("/api/orders", new { idempotencyKey = "test", items = Array.Empty<object>() });
        Xunit.Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateWithInsufficientStockReturnsConflictWithoutOrder()
    {
        using var factory = new TestApiFactory();
        using var client = AuthorizedClient(factory, "customer");
        var product = await factory.AddProductAsync(1);
        var response = await client.PostAsJsonAsync("/api/orders", new { idempotencyKey = "stock", items = new[] { new { productId = product, quantity = 2 } } });
        Xunit.Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Xunit.Assert.Empty(await context.Orders.ToListAsync());
        Xunit.Assert.Equal(1, (await context.Products.SingleAsync()).Stock);
    }

    [Fact]
    public async Task CustomerCreatesAndConfirmsOwnOrderButOtherCustomerCannot()
    {
        using var factory = new TestApiFactory();
        using var owner = AuthorizedClient(factory, "customer");
        using var other = AuthorizedClient(factory, "other");
        var product = await factory.AddProductAsync(1);
        var created = await owner.PostAsJsonAsync("/api/orders", new { idempotencyKey = "success", items = new[] { new { productId = product, quantity = 1 } } });
        Xunit.Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var order = await created.Content.ReadFromJsonAsync<OrderResponse>();
        Xunit.Assert.NotNull(order);
        Xunit.Assert.Equal("PendingPayment", order!.Status);
        Xunit.Assert.NotNull(order.PixTxId);
        var path = $"/api/orders/{order.OrderId}/simulated-payment/{order.PixTxId}/confirm";
        Xunit.Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync(path, null)).StatusCode);
        Xunit.Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(path, null)).StatusCode);
        Xunit.Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(path, null)).StatusCode);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Xunit.Assert.Equal(OrderStatus.Paid, (await context.Orders.SingleAsync()).Status);
        var savedProduct = await context.Products.SingleAsync();
        Xunit.Assert.Equal(0, savedProduct.Stock);
        Xunit.Assert.False(savedProduct.IsActive);
    }

    [Fact]
    public async Task GetOrderByIdAllowsOwnerAndAdminButNotAnotherCustomer()
    {
        using var factory = new TestApiFactory();
        using var owner = AuthorizedClient(factory, "customer");
        using var other = AuthorizedClient(factory, "other");
        using var admin = AuthorizedClient(factory, "admin", "Admin");
        using var anonymous = factory.CreateClient();
        var product = await factory.AddProductAsync(1);
        var created = await owner.PostAsJsonAsync("/api/orders", new { idempotencyKey = "get-order", items = new[] { new { productId = product, quantity = 1 } } });
        Xunit.Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var order = await created.Content.ReadFromJsonAsync<OrderResponse>();
        Xunit.Assert.NotNull(order);
        var path = $"/api/orders/{order!.OrderId}";

        var ownerResponse = await owner.GetAsync(path);
        Xunit.Assert.Equal(HttpStatusCode.OK, ownerResponse.StatusCode);
        var ownerOrder = await ownerResponse.Content.ReadFromJsonAsync<OrderResponse>();
        Xunit.Assert.Equal(order.OrderId, ownerOrder!.OrderId);
        Xunit.Assert.Equal("customer", ownerOrder.UserId);
        Xunit.Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        var adminResponse = await admin.GetAsync(path);
        Xunit.Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        var adminOrder = await adminResponse.Content.ReadFromJsonAsync<OrderResponse>();
        Xunit.Assert.Equal(order.OrderId, adminOrder!.OrderId);
        Xunit.Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path)).StatusCode);
        Xunit.Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/orders/{Guid.NewGuid()}")).StatusCode);
    }

    private static HttpClient AuthorizedClient(TestApiFactory factory, string userId, string role = "Cliente")
    {
        var client = factory.CreateClient();
        var token = new JwtSecurityToken(claims: new[] { new Claim("sub", userId), new Claim("role", role) }, expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    private sealed class TestApiFactory : WebApplicationFactory<EcommerceApi.Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public TestApiFactory()
        {
            _connection.Open();
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
            using var context = new AppDbContext(options);
            context.Database.EnsureCreated();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:LocalConnection"] = "Server=localhost;Database=unused;User ID=unused;Password=unused",
                ["Jwt:JWT_KEY"] = Key,
                ["Payment:Provider"] = "Simulation",
                ["InitialAdmin:Email"] = "",
                ["InitialAdmin:Password"] = ""
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<AppDbContext>();
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            });
        }

        public async Task<Guid> AddProductAsync(int stock)
        {
            using var scope = Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = new Product("Test product", "Test", 10m, null, "Casa", stock, true);
            context.Products.Add(product);
            await context.SaveChangesAsync();
            return product.Id;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }
}
