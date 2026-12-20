using System.ComponentModel.DataAnnotations;

namespace Esf.Api.Dtos;

/// <summary>Setor como aparece na tarefa e no voluntario.</summary>
public record SectorDto(Guid Id, string Name, string Color);

/// <summary>Setor na lista de Configuracoes: quantos voluntarios e tarefas (nao arquivadas) estao nele.</summary>
public record SectorListItemDto(Guid Id, string Name, string Color, int VolunteersCount, int ActivitiesCount);

public class SaveSectorRequest
{
    [Required(ErrorMessage = "Informe o nome do setor.")]
    [StringLength(40, MinimumLength = 1, ErrorMessage = "O nome do setor deve ter até 40 caracteres.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Uma das cores dos programas (teal, blue, green...); outra vira cinza.</summary>
    [StringLength(20, ErrorMessage = "Cor inválida.")]
    public string? Color { get; set; }
}
