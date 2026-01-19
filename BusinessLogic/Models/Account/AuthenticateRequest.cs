using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Models.Account;

public class AuthenticateRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
