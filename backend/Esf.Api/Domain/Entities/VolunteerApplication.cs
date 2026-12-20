namespace Esf.Api.Domain.Entities;

/// <summary>
/// Candidatura de quem se inscreveu pelo link publico do nucleo (Organization.ApplicationsToken). Fica fora de
/// Volunteer de proposito: candidato nao entra em listas, contagens, horas nem numeros nacionais. So vira voluntario
/// ao ser aprovado (VolunteerId). A pessoa acompanha pelo proprio link (so o hash do codigo fica no banco).
/// </summary>
public class VolunteerApplication : IOrganizationOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }

    /// <summary>Codigo curto e publico (ex.: ESF-7KC7U), para a pessoa e a equipe falarem da mesma inscricao.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>SHA-256 do codigo secreto do link de acompanhamento. Vazio depois de anonimizada (o link morre).</summary>
    public string? TokenHash { get; set; }

    public ApplicationStage Stage { get; set; } = ApplicationStage.Inscrita;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime StageChangedAt { get; set; } = DateTime.UtcNow;

    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Instagram { get; set; }
    public string? HomeDistrict { get; set; }
    public string? HomeCity { get; set; }

    /// <summary>Turnos livres, no mesmo formato de Volunteer.AvailabilityMask (copiado ao aprovar).</summary>
    public int AvailabilityMask { get; set; }

    /// <summary>Respostas do formulario (ApplicationAnswers em JSON): formacao, tarefas, jeito, habilidades, causas.</summary>
    public string AnswersJson { get; set; } = "{}";

    /// <summary>Nota de encaixe por area (0 a 100), calculada no envio (ApplicationScoring).</summary>
    public int FitProjetos { get; set; }
    public int FitPessoas { get; set; }
    public int FitComunicacao { get; set; }
    public int FitAdministrativo { get; set; }

    /// <summary>Versao da politica de privacidade aceita no envio.</summary>
    public string PrivacyVersion { get; set; } = string.Empty;

    /// <summary>Conversa marcada (aparece no acompanhamento).</summary>
    public DateTime? InterviewAt { get; set; }
    public string? InterviewPlace { get; set; }

    /// <summary>Recado da equipe para a pessoa, mostrado no acompanhamento.</summary>
    public string? MessageToCandidate { get; set; }

    /// <summary>Voluntario criado (ou reativado) na aprovacao.</summary>
    public Guid? VolunteerId { get; set; }
    public Volunteer? Volunteer { get; set; }

    /// <summary>Dados pessoais apagados depois do prazo de guarda (quem nao entrou).</summary>
    public DateTime? AnonymizedAt { get; set; }

    public ICollection<VolunteerApplicationEvent> Events { get; set; } = new List<VolunteerApplicationEvent>();
}

/// <summary>Historico de etapas da candidatura (quem mudou, quando e por que).</summary>
public class VolunteerApplicationEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public VolunteerApplication? Application { get; set; }

    public ApplicationStage Stage { get; set; }
    /// <summary>Observacao interna da equipe (nunca aparece para o candidato).</summary>
    public string? Note { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;

    /// <summary>Quem mudou (vazio: a propria pessoa, pelo link).</summary>
    public Guid? ByUserId { get; set; }
    public string? ByName { get; set; }
}
