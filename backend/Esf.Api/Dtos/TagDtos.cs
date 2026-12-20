using System.ComponentModel.DataAnnotations;

namespace Esf.Api.Dtos;

/// <summary>Etiqueta como aparece numa tarefa ou num projeto. Color: chave de ProgramAppearance.Colors.</summary>
public record TagDto(Guid Id, string Name, string Color);

/// <summary>Etiqueta na lista do nucleo (Configuracoes e o seletor), com quantas tarefas e projetos a usam.</summary>
public record TagListItemDto(Guid Id, string Name, string Color, int ActivitiesCount, int ProjectsCount);

public class SaveTagRequest
{
    [Required(ErrorMessage = "Informe o nome da etiqueta.")]
    [StringLength(40, MinimumLength = 1, ErrorMessage = "O nome da etiqueta deve ter até 40 caracteres.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Vazio ou desconhecida: cinza.</summary>
    [StringLength(20, ErrorMessage = "Cor inválida.")]
    public string? Color { get; set; }
}
