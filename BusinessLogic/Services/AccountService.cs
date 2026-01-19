using BusinessLogic.Helpers;
using BusinessLogic.Interfaces;
using BusinessLogic.Models.Account;
using Domain.Entities;
using Domain.Repositories;
using System.Security.Cryptography;

namespace BusinessLogic.Services;

public class AccountService : IAccountService
{
    private readonly IUserRepository _userRepository;
    private readonly JwtUtils _jwtUtils;
    private readonly IEmailService _emailService;

    public AccountService(
        IUserRepository userRepository,
        JwtUtils jwtUtils,
        IEmailService emailService)
    {
        _userRepository = userRepository;
        _jwtUtils = jwtUtils;
        _emailService = emailService;
    }

    public async Task<AuthenticateResponse> AuthenticateAsync(AuthenticateRequest model, string ipAddress)
    {
        var user = await _userRepository.GetByEmailWithTokensAsync(model.Email);

        if (user == null || !VerifyPassword(model.Password, user.PasswordHash))
        {
            throw new AppException("Email or password is incorrect");
        }

        // По заданию: подтверждение email опционально, но рекомендуется
        // Можно войти без подтверждения, но это будет указано в ответе (IsVerified = false)

        // Генерация JWT токена
        var jwtToken = _jwtUtils.GenerateJwtToken(user);

        // Генерация refresh токена
        var refreshToken = _jwtUtils.GenerateRefreshToken(ipAddress);
        user.RefreshTokens.Add(refreshToken);

        // Удаление старых refresh токенов
        RemoveOldRefreshTokens(user);

        await _userRepository.UpdateAsync(user);

        var response = new AuthenticateResponse
        {
            Id = user.Id,
            Title = user.Title,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role?.Name ?? "User",
            IsVerified = user.IsVerified,
            JwtToken = jwtToken,
            RefreshToken = refreshToken.Token
        };

        return response;
    }

    public async Task<AuthenticateResponse> RegisterAsync(RegisterRequest model, string ipAddress)
    {
        // Проверка существования пользователя
        if (await _userRepository.GetByEmailAsync(model.Email) != null)
        {
            throw new AppException($"Email '{model.Email}' is already registered");
        }

        if (await _userRepository.GetByLoginAsync(model.Login) != null)
        {
            throw new AppException($"Login '{model.Login}' is already taken");
        }

        // Создание нового пользователя
        var user = new User
        {
            Title = model.Title,
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = model.Email,
            Login = model.Login,
            PasswordHash = HashPassword(model.Password),
            AcceptTerm = model.AcceptTerms,
            RoleId = 2, // По умолчанию роль "User"
            Created = DateTime.UtcNow,
            IsVerified = false,
            VerificationToken = GenerateVerificationToken()
        };

        // Генерация JWT токена
        user = await _userRepository.CreateAsync(user);
        
        // Загружаем пользователя с Role для генерации токена
        user = await _userRepository.GetByIdAsync(user.Id) 
            ?? throw new AppException("User was not created properly");
            
        var jwtToken = _jwtUtils.GenerateJwtToken(user);

        // Генерация refresh токена
        var refreshToken = _jwtUtils.GenerateRefreshToken(ipAddress);
        user.RefreshTokens.Add(refreshToken);
        await _userRepository.UpdateAsync(user);

        // Отправка email для подтверждения (опционально, не блокирует регистрацию)
        try
        {
            await SendVerificationEmailAsync(user);
        }
        catch (Exception ex)
        {
            // Логируем ошибку, но не прерываем регистрацию
            Console.WriteLine($"Не удалось отправить email подтверждения: {ex.Message}");
        }

        var response = new AuthenticateResponse
        {
            Id = user.Id,
            Title = user.Title,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role?.Name ?? "User",
            IsVerified = user.IsVerified,
            JwtToken = jwtToken,
            RefreshToken = refreshToken.Token
        };

        return response;
    }

    public async Task<AuthenticateResponse> RefreshTokenAsync(string token, string ipAddress)
    {
        var user = await GetUserByRefreshTokenAsync(token);

        var refreshToken = user.RefreshTokens.Single(x => x.Token == token);

        if (refreshToken.Revoked != null)
        {
            RevokeDescendantRefreshTokens(refreshToken, user, ipAddress, 
                $"Attempted reuse of revoked ancestor token: {token}");
            await _userRepository.UpdateAsync(user);
        }

        if (!refreshToken.IsActive)
            throw new AppException("Invalid token");

        // Ротация refresh токена
        var newRefreshToken = RotateRefreshToken(refreshToken, ipAddress);
        user.RefreshTokens.Add(newRefreshToken);

        // Удаление старого токена
        user.RefreshTokens.Remove(refreshToken);

        // Удаление старых refresh токенов
        RemoveOldRefreshTokens(user);

        await _userRepository.UpdateAsync(user);

        // Генерация нового JWT токена
        var jwtToken = _jwtUtils.GenerateJwtToken(user);

        return new AuthenticateResponse
        {
            Id = user.Id,
            Title = user.Title,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role?.Name ?? "User",
            IsVerified = user.IsVerified,
            JwtToken = jwtToken,
            RefreshToken = newRefreshToken.Token
        };
    }

    public async Task RevokeTokenAsync(string token, string ipAddress)
    {
        var user = await GetUserByRefreshTokenAsync(token);

        var refreshToken = user.RefreshTokens.Single(x => x.Token == token);

        if (!refreshToken.IsActive)
            throw new AppException("Invalid token");

        RevokeRefreshToken(refreshToken, ipAddress, "Revoked without replacement");
        await _userRepository.UpdateAsync(user);
    }

    public async Task<AccountResponse> GetByIdAsync(int id)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user == null)
            throw new AppException("User not found");

        return MapToAccountResponse(user);
    }

    public async Task<AccountResponse> GetByEmailAsync(string email)
    {
        var user = await _userRepository.GetByEmailAsync(email);
        if (user == null)
            throw new AppException("User not found");

        return MapToAccountResponse(user);
    }

    public async Task VerifyEmailAsync(string token)
    {
        var users = await _userRepository.GetAllAsync();
        var user = users.FirstOrDefault(u => u.VerificationToken == token);

        if (user == null)
            throw new AppException("Verification failed");

        user.IsVerified = true;
        user.Verified = DateTime.UtcNow;
        user.VerificationToken = null;

        await _userRepository.UpdateAsync(user);
    }

    // Вспомогательные методы

    private string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    private bool VerifyPassword(string password, string hash)
    {
        return BCrypt.Net.BCrypt.Verify(password, hash);
    }

    private string GenerateVerificationToken()
    {
        var randomBytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    private RefreshToken RotateRefreshToken(RefreshToken refreshToken, string ipAddress)
    {
        var newRefreshToken = _jwtUtils.GenerateRefreshToken(ipAddress);
        RevokeRefreshToken(refreshToken, ipAddress, "Replaced by new token", newRefreshToken.Token);
        return newRefreshToken;
    }

    private void RemoveOldRefreshTokens(User user)
    {
        user.RefreshTokens.RemoveAll(x =>
            !x.IsActive &&
            x.Created.AddDays(7) <= DateTime.UtcNow);
    }

    private void RevokeDescendantRefreshTokens(RefreshToken refreshToken, User user, 
        string ipAddress, string reason)
    {
        if (string.IsNullOrEmpty(refreshToken.ReplacedByToken)) return;

        var childToken = user.RefreshTokens
            .FirstOrDefault(x => x.Token == refreshToken.ReplacedByToken);

        if (childToken != null && childToken.IsActive)
        {
            RevokeRefreshToken(childToken, ipAddress, reason);
        }
        else
        {
            RevokeDescendantRefreshTokens(childToken!, user, ipAddress, reason);
        }
    }

    private void RevokeRefreshToken(RefreshToken token, string ipAddress, 
        string reason = null!, string replacedByToken = null!)
    {
        token.Revoked = DateTime.UtcNow;
        token.RevokedByIp = ipAddress;
        token.ReplacedByToken = replacedByToken;
    }

    private async Task<User> GetUserByRefreshTokenAsync(string token)
    {
        var users = await _userRepository.GetAllAsync();
        var user = users.FirstOrDefault(u => u.RefreshTokens.Any(t => t.Token == token));

        if (user == null)
            throw new AppException("Invalid token");

        return user;
    }

    private AccountResponse MapToAccountResponse(User user)
    {
        return new AccountResponse
        {
            Id = user.Id,
            Title = user.Title,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role?.Name ?? "User",
            Created = user.Created,
            Updated = user.Updated,
            IsVerified = user.IsVerified
        };
    }

    private async Task SendVerificationEmailAsync(User user)
    {
        // Используем HTTP для локальной разработки (можно изменить на HTTPS в production)
        var verificationUrl = $"http://localhost:5000/api/account/verify-email?token={user.VerificationToken}";
        var message = $@"
            <h2>Подтвердите ваш email</h2>
            <p>Спасибо за регистрацию!</p>
            <p>Пожалуйста, подтвердите ваш email адрес, перейдя по следующей ссылке:</p>
            <p><a href='{verificationUrl}'>{verificationUrl}</a></p>
            <p>Если вы не регистрировались на нашем сайте, проигнорируйте это письмо.</p>
        ";

        await _emailService.SendEmailAsync(user.Email, "Подтверждение email", message);
    }
}
