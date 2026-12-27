using System.ComponentModel.DataAnnotations;
using Esf.Api.Common;

namespace Esf.Api.Dtos;

public class LoginRequest
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>O que a tela de login oferece alem de e-mail e senha.</summary>
/// <param name="GoogleClientId">Aplicativo do "Entrar com Google"; null: sem o botao.</param>
public record LoginOptionsDto(string? GoogleClientId);

public class GoogleLoginRequest
{
    /// <summary>Credencial que o botao do Google entrega a tela (vale uma hora).</summary>
    [Required(ErrorMessage = "Entre com a conta Google de novo.")]
    public string Credential { get; set; } = string.Empty;
}

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Informe a senha atual.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a nova senha.")]
    [MinLength(PasswordRules.MinLength, ErrorMessage = PasswordRules.TooShort)]
    public string NewPassword { get; set; } = string.Empty;
}
