using System.ComponentModel.DataAnnotations;
using Esf.Api.Common;
using Esf.Api.Domain;

namespace Esf.Api.Dtos;

/// <summary>Link de acesso recem-gerado. O codigo so volta nesta resposta: depois disso, so um link novo.</summary>
public record AccessLinkDto(Guid UserId, string Token, DateTime ExpiresAt);

/// <summary>O que a pagina publica do link mostra antes de a pessoa criar a senha.</summary>
public record AccessLinkInfoDto(string Name, string Email, bool FirstAccess);

public class GrantAccessRequest
{
    [Required(ErrorMessage = "Selecione o perfil de acesso.")]
    public UserRole? Role { get; set; }
}

/// <summary>Acesso para varios voluntarios de uma vez.</summary>
public class GrantManyAccessRequest
{
    [Required(ErrorMessage = "Escolha ao menos um voluntário.")]
    [MinLength(1, ErrorMessage = "Escolha ao menos um voluntário.")]
    [MaxLength(200, ErrorMessage = "Dê acesso a até 200 voluntários por vez.")]
    public List<Guid> VolunteerIds { get; set; } = new();

    [Required(ErrorMessage = "Selecione o perfil de acesso.")]
    public UserRole? Role { get; set; }
}

/// <summary>Um voluntario do acesso em lote: o link dele, ou por que nao saiu.</summary>
public record GrantManyAccessItemDto(Guid VolunteerId, AccessLinkDto? Link, string? Error);

public class UseAccessLinkRequest
{
    [Required(ErrorMessage = "Informe a nova senha.")]
    [MinLength(PasswordRules.MinLength, ErrorMessage = PasswordRules.TooShort)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Aceite da politica de privacidade e dos termos de uso, pedido junto com a senha.</summary>
    public bool AcceptTerms { get; set; }
}
