using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


[NonController]
[Route("api/efi")]
[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
public class EfiController : ControllerBase
{
    private readonly EfiAuthService _efiAuthService;

    public EfiController(EfiAuthService efiAuthService)
    {
        _efiAuthService = efiAuthService;
    }

    [HttpGet("token")]
    public async Task<IActionResult> GetToken()
    {
        try
        {
            await _efiAuthService.GetAccessTokenAsync();
            return NoContent();
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    

}
