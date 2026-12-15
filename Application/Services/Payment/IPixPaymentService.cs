namespace EcommerceApi.Application.Services.Payment;

public interface IPixPaymentService
{
    Task<PixPaymentDetails> CreateOrGetOrderChargeAsync(Guid orderId, decimal amount);
}

public sealed record PixPaymentDetails(string TxId, string CopyPasteCode, string QrCodeImage);

public sealed class PixPaymentException : Exception
{
    public PixPaymentException(string message) : base(message)
    {
    }

    public PixPaymentException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
