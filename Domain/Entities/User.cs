using System.ComponentModel.DataAnnotations;

namespace Domain.Entities;

public class User
{
    public int Id { get; set; }
    
    [Required]
    public string Title { get; set; } = string.Empty;
    
    [Required]
    public string FirstName { get; set; } = string.Empty;
    
    [Required]
    public string LastName { get; set; } = string.Empty;
    
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;
    
    [Required]
    public string Login { get; set; } = string.Empty;
    
    [Required]
    public string PasswordHash { get; set; } = string.Empty;
    
    public bool AcceptTerm { get; set; }
    
    public Role Role { get; set; }
    
    public int RoleId { get; set; }
    
    public bool IsVerified { get; set; }
    
    public string? VerificationToken { get; set; }
    
    public DateTime? Verified { get; set; }
    
    public string? ResetToken { get; set; }
    
    public DateTime? ResetTokenExpires { get; set; }
    
    public string? PasswordReset { get; set; }
    
    public DateTime Created { get; set; }
    
    public DateTime? Updated { get; set; }
    
    public List<RefreshToken> RefreshTokens { get; set; } = new();
    
    public bool OwnsToken(string token)
    {
        return RefreshTokens?.Find(x => x.Token == token) != null;
    }
}
