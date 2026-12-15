using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EcommerceApi.Api.ApiModels.OrderModels;
using EcommerceApi.Application.Services.OrderServices;
using EcommerceApi.Application.Services.Payment;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Api.Controllers
{
    [ApiController]
    [Route("api/orders")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrderController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<OrderResponse>>> GetAll()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Usuário não autorizado",
                    Detail = "Não foi possível identificar o usuário."
                });
            }
            var orders = await _orderService.GetAllAsync();
            return Ok(orders);
        }

        [HttpGet("{orderId}")]
        public async Task<ActionResult<OrderResponse>> GetById(Guid orderId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }
            var order = await _orderService.GetByIdAsync(userId, orderId, User.IsInRole("Admin"));
            if (order == null)
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Pedido não encontrado",
                    Detail = $"Não foi possível encontrar o pedido com ID {orderId} para o usuário."
                });
            }
            return Ok(order);
        }

        [HttpPost("{orderId:guid}/simulated-payment/{pixTxId}/confirm")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ConfirmSimulatedPayment(
            Guid orderId, string pixTxId, [FromServices] SimulatedPaymentConfirmationService confirmationService)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var result = await confirmationService.ConfirmAsync(orderId, pixTxId, userId, User.IsInRole("Admin"));
            return result switch
            {
                SimulatedPaymentConfirmationResult.Confirmed => NoContent(),
                SimulatedPaymentConfirmationResult.Conflict => Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Pagamento simulado não pode ser confirmado",
                    Detail = "O pedido não está aguardando pagamento."
                }),
                _ => NotFound()
            };
        }

        [HttpPost]
        [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<OrderResponse>> Create([FromBody] CreateOrderRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Usuário não autorizado",
                    Detail = "Não foi possível identificar o usuário."
                });
            }
            if (String.IsNullOrEmpty(request.IdempotencyKey))
            {
                return StatusCode(StatusCodes.Status400BadRequest, new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Chave de idempotência inválida",
                    Detail = "A chave de idempotência é obrigatória."
                });
            }

            try
            {
                var order = await _orderService.CreateOrderAsync(userId, request);
                return StatusCode(StatusCodes.Status201Created, order);
            }
            catch (ArgumentException exception)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Pedido inválido",
                    Detail = exception.Message
                });
            }
            catch (KeyNotFoundException exception)
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Produto não encontrado",
                    Detail = exception.Message
                });
            }
            catch (OrderService.InsufficientStockException exception)
            {
                return Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Estoque insuficiente",
                    Detail = exception.Message
                });
            }
            catch (PixPaymentException)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
                {
                    Status = StatusCodes.Status502BadGateway,
                    Title = "Não foi possível gerar a cobrança Pix",
                    Detail = "O pedido foi registrado, mas a cobrança não foi concluída. Tente novamente com a mesma chave de idempotência."
                });
            }

        }
    }
}
