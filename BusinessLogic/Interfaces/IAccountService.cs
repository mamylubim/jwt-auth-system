using BusinessLogic.Models.Account;

namespace BusinessLogic.Interfaces;

public interface IAccountService
{
    Task<AuthenticateResponse> AuthenticateAsync(AuthenticateRequest model, string ipAddress);
    Task<AuthenticateResponse> RegisterAsync(RegisterRequest model, string ipAddress);
    Task<AuthenticateResponse> RefreshTokenAsync(string token, string ipAddress);
    Task RevokeTokenAsync(string token, string ipAddress);
    Task<AccountResponse> GetByIdAsync(int id);
    Task<AccountResponse> GetByEmailAsync(string email);
    Task VerifyEmailAsync(string token);
}
