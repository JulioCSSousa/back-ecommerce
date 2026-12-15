using System.Globalization;
using System.Security;
using System.Text;

namespace EcommerceApi.Application.Services.Payment;

public sealed class SimulatedPixPaymentService : IPixPaymentService
{
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public SimulatedPixPaymentService(IHostEnvironment environment, IConfiguration configuration)
    {
        _environment = environment;
        _configuration = configuration;
        if (!SimulationSettings.IsEnabled(_environment, _configuration))
        {
            throw new InvalidOperationException("O provedor Pix simulado não está habilitado para este ambiente.");
        }
    }

    public Task<PixPaymentDetails> CreateOrGetOrderChargeAsync(Guid orderId, decimal amount)
    {
        if (!SimulationSettings.IsEnabled(_environment, _configuration))
        {
            throw new InvalidOperationException("O provedor Pix simulado não está habilitado para este ambiente.");
        }

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("O identificador do pedido é obrigatório.", nameof(orderId));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor simulado precisa ser maior que zero.");
        }

        var txId = orderId.ToString("N");
        var formattedAmount = amount.ToString("0.00", CultureInfo.InvariantCulture);
        var copyPasteCode = $"SIMULACAO-NAO-PAGAVEL|PEDIDO:{txId}|VALOR:{formattedAmount}";
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"480\" height=\"240\" viewBox=\"0 0 480 240\"><rect width=\"480\" height=\"240\" fill=\"#fff3cd\"/><text x=\"240\" y=\"80\" text-anchor=\"middle\" font-family=\"Arial,sans-serif\" font-size=\"28\" font-weight=\"bold\" fill=\"#664d03\">SIMULAÇÃO</text><text x=\"240\" y=\"125\" text-anchor=\"middle\" font-family=\"Arial,sans-serif\" font-size=\"20\" fill=\"#664d03\">NÃO PAGAR - NÃO É UM QR PIX</text><text x=\"240\" y=\"170\" text-anchor=\"middle\" font-family=\"Arial,sans-serif\" font-size=\"16\" fill=\"#664d03\">Pedido {SecurityElement.Escape(txId)} | R$ {formattedAmount}</text></svg>";
        var qrCodeImage = $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))}";

        return Task.FromResult(new PixPaymentDetails(txId, copyPasteCode, qrCodeImage));
    }
}
