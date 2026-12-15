using EcommerceApi.Domain.Models.Entities;
using EcommerceApi.Infraestructure.Interfaces;

namespace EcommerceApi.Application.Services.Payment;

public enum SimulatedPaymentConfirmationResult
{
    Confirmed,
    NotFound,
    Conflict
}

public sealed class SimulatedPaymentConfirmationService
{
    private readonly IOrderRepository _orders;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public SimulatedPaymentConfirmationService(
        IOrderRepository orders,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        _orders = orders;
        _environment = environment;
        _configuration = configuration;
    }

    public async Task<SimulatedPaymentConfirmationResult> ConfirmAsync(Guid orderId, string pixTxId, string userId, bool isAdmin)
    {
        if (!SimulationSettings.IsEnabled(_environment, _configuration)
            || string.IsNullOrWhiteSpace(userId)
            || orderId == Guid.Empty || !string.Equals(pixTxId, orderId.ToString("N"), StringComparison.Ordinal))
        {
            return SimulatedPaymentConfirmationResult.NotFound;
        }

        if (await _orders.MarkPendingPaymentAsPaidAsync(orderId, pixTxId, userId, isAdmin) == 1)
        {
            return SimulatedPaymentConfirmationResult.Confirmed;
        }

        var status = await _orders.GetPaymentStatusAsync(orderId, pixTxId, userId, isAdmin);
        return status switch
        {
            OrderStatus.Paid => SimulatedPaymentConfirmationResult.Confirmed,
            null => SimulatedPaymentConfirmationResult.NotFound,
            _ => SimulatedPaymentConfirmationResult.Conflict
        };
    }
}
