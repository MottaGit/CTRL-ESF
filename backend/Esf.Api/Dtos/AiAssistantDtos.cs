using System.ComponentModel.DataAnnotations;

namespace Esf.Api.Dtos;

/// <summary>Configuracoes › Assistente: nome, orientacoes e as IAs ligadas a ele.</summary>
public record AiAssistantDto(
    // Falso: o nucleo ainda nao criou o assistente (Name vem com a sugestao).
    bool Exists,
    string Name,
    string? Guidelines,
    DateTime? GuidelinesUpdatedAt,
    string? GuidelinesUpdatedByName,
    // Endereco que a pessoa cola na IA para ligar ao assistente.
    string McpUrl,
    // Validade de uma chave nova, em dias.
    int KeyLifetimeDays,
    IReadOnlyList<AiKeyDto> Keys);

/// <summary>So muda o que veio. No primeiro salvar, cria o assistente (sem nome, vale o sugerido).</summary>
public class UpdateAiAssistantRequest : PartialRequest
{
    [StringLength(40, MinimumLength = 2, ErrorMessage = "O nome deve ter entre 2 e 40 caracteres.")]
    public string? Name { get; set => Set(ref field, value); }

    [StringLength(8000, ErrorMessage = "As orientações devem ter até 8000 caracteres.")]
    public string? Guidelines { get; set => Set(ref field, value); }
}
