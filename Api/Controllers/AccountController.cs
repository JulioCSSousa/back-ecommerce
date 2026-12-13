using appointmentApp.Models.Entities;
using EcommerceApi.Api.ApiModels.UserDto.Request;
using EcommerceApi.Models.Dto.UserDto.Request;
using EcommerceApi.Models.Dto.UserDto.Response;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EcommerceApi.Api.ApiModels.UserDto.Response;

[ApiController]
[Route("api/accounts")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class AccountController : Controller
{
    private readonly UserManager<User> _userManager;
    private readonly SignInManager<User> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AccountController(UserManager<User> userManager, 
        SignInManager<User> signInManager, 
        RoleManager<IdentityRole> roleManager
        )
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;

    }


    // POST: /Account/Register
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(UserRegisterDto model)
    {
        var user = new User(model.Name, model.Email, model.PhoneNumber)
        {
            UserName = model.Email,
            Email = model.Email,
            PhoneNumber = model.PhoneNumber
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return BadRequest(ModelState);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "Cliente");
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return BadRequest("Failed to assign the customer role.");
        }

        return Ok("Customer account created.");
    }



    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(UserLoginDto model, TokenService tokenService)
    {
        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            return Unauthorized("Invalid email or password");
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            return Unauthorized("Invalid email or password");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var token = tokenService.GenerateToken(user, roles);
        var logUser = new UserResponseDtoLogin
        { 
            Name = user.Name,
            Email = model.Email,
            Role = roles.FirstOrDefault(),
            Token = token 
        };

        return Ok(logUser);
    }


    [HttpPost("password-recovery")]
    [AllowAnonymous]
    public IActionResult PasswordRecovery([FromForm] string email)
    {
        return StatusCode(StatusCodes.Status501NotImplemented, new
        {
            message = "A recuperação de senha ainda não está configurada."
        });
    }


    [HttpPost("password-reset")]
    [AllowAnonymous]
    public IActionResult PasswordReset(string email, string token)
    {
        if (token == null || email == null)
        {
            return BadRequest("Invalid Token");
        }

        var model = new PasswordResetDto { Token = token, Email = email };
        return Ok(model);
    }

[HttpPost("pwd-reset")]
[AllowAnonymous]
public async Task<IActionResult> PasswordReset(PasswordResetDto model)
{

    var user = await _userManager.FindByEmailAsync(model.Email);
    if (user == null)
    {
        return RedirectToAction("PasswordResetConfirmation", "Account");
    }

    var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
    if (result.Succeeded)
    {
        return RedirectToAction("PasswordResetConfirmation", "Account");
    }

    foreach (var error in result.Errors)
    {
        ModelState.AddModelError(string.Empty, error.Description);
    }

    return Ok(model);
}

  

    [HttpGet("get-users")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> GetUsers([FromQuery] int page = 1, [FromQuery] int len = 12)
    {
        return Ok(await GetPagedUsersAsync(null, page, len));
    }

    [HttpGet("get-user/serachterms")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> GetUsers(
        [FromQuery] string? searchTerm = null,
        [FromQuery] int page = 1,
        [FromQuery] int len = 12)
    {
        return Ok(await GetPagedUsersAsync(searchTerm, page, len));
    }

    private async Task<UserPagedResultDto> GetPagedUsersAsync(string? searchTerm, int page, int len)
    {
        const int defaultPageSize = 12;
        const int maxPageSize = 50;

        page = Math.Max(page, 1);
        len = len < 1 ? defaultPageSize : Math.Min(len, maxPageSize);

        var usersQuery = _userManager.Users;
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            usersQuery = usersQuery.Where(user =>
                user.Name.Contains(term) || (user.Email != null && user.Email.Contains(term)));
        }

        var total = await usersQuery.CountAsync();
        var skip = (int)Math.Min((long)(page - 1) * len, int.MaxValue);
        var users = await usersQuery
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Skip(skip)
            .Take(len)
            .ToListAsync();

        var items = new List<UserGetAll>(users.Count);
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            items.Add(new UserGetAll
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Role = roles.FirstOrDefault() ?? string.Empty
            });
        }

        return new UserPagedResultDto
        {
            Itens = items,
            Total = total,
            Page = page,
            Len = len
        };
    }


    [HttpPost("UpdateAdmin/{id}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> UpdateAdmin(string id, UserUpdateRequestDtoAdminDto model)
    {

        // Localiza o usu�rio
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound("user not found.");
        }

        // Atualiza os campos
        if (!string.IsNullOrEmpty(model.Name))
        {
            user.SetName(model.Name);
        }


        if (!string.IsNullOrEmpty(model.Email))
        {
            user.Email = model.Email;
        }


        if (!string.IsNullOrEmpty(model.PhoneNumber))
        {
            user.PhoneNumber = model.PhoneNumber;
        }
        if (!string.IsNullOrWhiteSpace(model.Role))
        {
            var authenticatedUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");
            if (string.Equals(id, authenticatedUserId, StringComparison.Ordinal)
                && !string.Equals(model.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("An administrator cannot remove their own administrator role.");
            }

            if (!await _roleManager.RoleExistsAsync(model.Role))
            {
                return BadRequest("The requested role does not exist.");
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            if (!currentRoles.Contains(model.Role, StringComparer.OrdinalIgnoreCase))
            {
                var addRoleResult = await _userManager.AddToRoleAsync(user, model.Role);
                if (!addRoleResult.Succeeded)
                {
                    return BadRequest(addRoleResult.Errors);
                }

                var rolesToRemove = currentRoles.Where(currentRole =>
                    !string.Equals(currentRole, model.Role, StringComparison.OrdinalIgnoreCase));
                var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
                if (!removeResult.Succeeded)
                {
                    return BadRequest(removeResult.Errors);
                }
            }
        }
        
        // Atualiza no banco
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return BadRequest(result.Errors);
        }

        return Ok(result); 
    }

    [HttpPost("UpdateClient/{id}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> UpdateClient(string id, UserUpdateRequestClientDto model)
    {
        var authenticatedUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            return Unauthorized();
        }

        if (!string.Equals(id, authenticatedUserId, StringComparison.Ordinal))
        {
            return Forbid();
        }

        // Localiza o usu�rio
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound("user not found.");
        }
        // Atualiza os campos
        if (!string.IsNullOrEmpty(model.Name))
        {
            user.SetName(model.Name);
        }


        if (!string.IsNullOrEmpty(model.Email))
        {
            user.Email = model.Email;
        }


        if (!string.IsNullOrEmpty(model.PhoneNumber))
        {
            user.PhoneNumber = model.PhoneNumber;
        }

        // Atualiza no banco
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return BadRequest(result.Errors);
        }

        return Ok(result);
    }



    [HttpDelete("id")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> Delete(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return BadRequest("Invalid Id");
        }
        
        var userFind = await _userManager.FindByIdAsync(id);
        if (userFind == null)
        {
            return NotFound($"User not Found");
        }

        var result = await _userManager.DeleteAsync(userFind);

        if (result.Succeeded)
        {
            return Ok("User successfully deleted");
        }

        return BadRequest("Something wrong");
    }


    // POST: /Account/Logout
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Ok("Bye");
    }

    [HttpGet("roles")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> GetRole()
    {
        var users = await _userManager.Users.ToListAsync();
        if (users == null)
        {
            return BadRequest("No Users Yet");
        }

        var userAndRoles = new List<object>();
        foreach (var user in users)
        {
            var userRoles = await _userManager.GetRolesAsync(user);
            userAndRoles.Add(new
            {
                user.Id,
                user.Name,
                Role = userRoles.FirstOrDefault() ?? string.Empty
            });
        }
        return Ok(userAndRoles);
    }

    [HttpPost("role")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> AddRole(string id, string role)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(role))
        {
            return BadRequest($"Invalid Role");
        }

        // Localiza o usu�rio pelo ID
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound("User not Found");
        }

        // Verifica se a role j� existe
        var roleExists = await _roleManager.RoleExistsAsync(role);
        if (!roleExists)
        {
            return BadRequest("This role doesn't exits");
        }
        var authenticatedUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (string.Equals(id, authenticatedUserId, StringComparison.Ordinal)
            && !string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("An administrator cannot remove their own administrator role.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (!currentRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            var addResult = await _userManager.AddToRoleAsync(user, role);
            if (!addResult.Succeeded)
            {
                return BadRequest(addResult.Errors);
            }

            var rolesToRemove = currentRoles.Where(currentRole =>
                !string.Equals(currentRole, role, StringComparison.OrdinalIgnoreCase));
            var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!removeResult.Succeeded)
            {
                return BadRequest(removeResult.Errors);
            }
        }

        return NoContent();
    }

};