namespace Esf.Api.Domain.Entities;

/// <summary>
/// Setor do nucleo (nome e cor): a equipe do voluntario e a que cuida de uma tarefa sem projeto. Cada nucleo tem a
/// sua lista (comeca com Projetos, Juridico, Pessoas, Comunicacao, Qualidade, Financeiro e Gestao; ver
/// SectorDefaults) e pode criar, renomear, trocar a cor e excluir. O nome e unico no nucleo, sem diferenca de
/// maiusculas; a cor e uma das chaves de ProgramAppearance.Colors.
/// </summary>
public class Sector : IOrganizationOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "gray";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
