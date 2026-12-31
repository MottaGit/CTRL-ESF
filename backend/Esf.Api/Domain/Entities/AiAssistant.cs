namespace Esf.Api.Domain.Entities;

/// <summary>
/// Assistente do nucleo: a identidade com que um agente de IA trabalha sozinho (Claude, Muse...), sem falar em nome de
/// uma pessoa. Um por nucleo, criado e cuidado pelo administrador. Quem assina comentarios e tarefas e a conta de
/// servico (<see cref="User"/>), que ninguem usa para entrar; a IA chega a ela so pelo /mcp (AiAccessKey).
/// </summary>
public class AiAssistant : IOrganizationOwned
{
    public const string DefaultName = "Assistente ESF";

    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrganizationId { get; set; }

    /// <summary>Conta de servico que assina o que ele faz (User.IsServiceAccount), sempre com o mesmo nome daqui.</summary>
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Name { get; set; } = DefaultName;

    /// <summary>O que o nucleo quer que ele faca e nao faca; ele le ao comecar cada rodada. Vazio: so o que a IA programou.</summary>
    public string? Guidelines { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Quando e por quem as orientacoes mudaram pela ultima vez.</summary>
    public DateTime? GuidelinesUpdatedAt { get; set; }
    public Guid? GuidelinesUpdatedByUserId { get; set; }
}
