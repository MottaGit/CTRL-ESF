namespace Esf.Api.Domain.Entities;

/// <summary>
/// Etiqueta do nucleo (nome e cor), como as do Trello: marca do que se trata uma tarefa ou um projeto ("Obra",
/// "Visita", "Captacao"). Uma tarefa ou um projeto pode ter varias; o nome e unico no nucleo, sem diferenca de
/// maiusculas. A cor e uma das chaves de ProgramAppearance.Colors.
/// </summary>
public class Tag : IOrganizationOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "gray";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ActivityTag> Activities { get; set; } = new List<ActivityTag>();
    public ICollection<ProjectTag> Projects { get; set; } = new List<ProjectTag>();
}

/// <summary>Etiqueta colocada numa tarefa.</summary>
public class ActivityTag
{
    public Guid ActivityId { get; set; }
    public Activity? Activity { get; set; }

    public Guid TagId { get; set; }
    public Tag? Tag { get; set; }
}

/// <summary>Etiqueta colocada num projeto.</summary>
public class ProjectTag
{
    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }

    public Guid TagId { get; set; }
    public Tag? Tag { get; set; }
}
