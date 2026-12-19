namespace Esf.Api.Domain.Entities;

/// <summary>
/// Voluntario que segue uma tarefa: recebe no sininho os avisos dela (bloqueio, conclusao, reabertura, comentario,
/// atraso) sem ser o responsavel. Quem cria ou comenta passa a seguir sozinho; qualquer um pode deixar de seguir.
/// </summary>
public class ActivityFollower
{
    public Guid ActivityId { get; set; }
    public Activity? Activity { get; set; }

    public Guid VolunteerId { get; set; }
    public Volunteer? Volunteer { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Voluntario que segue um projeto: recebe os avisos de todas as tarefas dele (tarefa nova, bloqueio, conclusao,
/// reabertura, atraso). O responsavel pelo projeto passa a seguir sozinho ao ser definido.
/// </summary>
public class ProjectFollower
{
    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }

    public Guid VolunteerId { get; set; }
    public Volunteer? Volunteer { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
