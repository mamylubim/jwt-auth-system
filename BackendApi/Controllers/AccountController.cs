using BusinessLogic.Helpers;
using BusinessLogic.Interfaces;
using BusinessLogic.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace BackendApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AccountController : ControllerBase
{
    private readonly IAccountService _accountService;
    private readonly JwtUtils _jwtUtils;

    public AccountController(IAccountService accountService, JwtUtils jwtUtils)
    {
        _accountService = accountService;
        _jwtUtils = jwtUtils;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest model)
    {
        try
        {
            var response = await _accountService.RegisterAsync(model, GetIpAddress());
            SetTokenCookie(response.RefreshToken);
            return Ok(response);
        }
        catch (AppException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("authenticate")]
    public async Task<IActionResult> Authenticate([FromBody] AuthenticateRequest model)
    {
        try
        {
            var response = await _accountService.AuthenticateAsync(model, GetIpAddress());
            SetTokenCookie(response.RefreshToken);
            return Ok(response);
        }
        catch (AppException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("refresh-token")]
    public async Task<IActionResult> RefreshToken()
    {
        var refreshToken = Request.Cookies["refreshToken"];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Unauthorized(new { message = "Refresh token is required" });
        }

        try
        {
            var response = await _accountService.RefreshTokenAsync(refreshToken, GetIpAddress());
            SetTokenCookie(response.RefreshToken);
            return Ok(response);
        }
        catch (AppException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("revoke-token")]
    [Authorize]
    public async Task<IActionResult> RevokeToken([FromBody] RevokeTokenRequest model)
    {
        var token = model.Token ?? Request.Cookies["refreshToken"];

        if (string.IsNullOrEmpty(token))
        {
            return BadRequest(new { message = "Token is required" });
        }

        try
        {
            await _accountService.RevokeTokenAsync(token, GetIpAddress());
            return Ok(new { message = "Token revoked" });
        }
        catch (AppException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpGet("verify-email")]
    public async Task<IActionResult> VerifyEmail([FromQuery] string token)
    {
        try
        {
            await _accountService.VerifyEmailAsync(token);
            return Ok(new { message = "Verification successful, you can now login" });
        }
        catch (AppException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            // В реальном приложении здесь должна быть пагинация
            // Для примера возвращаем только текущего пользователя
            var userId = int.Parse(User.Claims.FirstOrDefault(c => c.Type == "id")?.Value ?? "0");
            var account = await _accountService.GetByIdAsync(userId);
            return Ok(account);
        }
        catch (AppException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var account = await _accountService.GetByIdAsync(id);
            return Ok(account);
        }
        catch (AppException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    private string GetIpAddress()
    {
        if (Request.Headers.ContainsKey("X-Forwarded-For"))
            return Request.Headers["X-Forwarded-For"]!;
        else
            return HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "Unknown";
    }

    private void SetTokenCookie(string token)
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Expires = DateTime.UtcNow.AddDays(7),
            SameSite = SameSiteMode.None,
            Secure = true
        };

        Response.Cookies.Append("refreshToken", token, cookieOptions);
    }
}

public class RevokeTokenRequest
{
    public string? Token { get; set; }
}
