using System.ComponentModel.DataAnnotations;
using Esf.Api.Domain;

namespace Esf.Api.Dtos;

// ---------- Formulario publico ----------

public record CatalogItemDto(string Key, string Label);

/// <summary>Forma de contribuir do passo 2: o nome curto e o que se faz nela.</summary>
public record CatalogWayDto(string Key, string Name, string Description);

public record CatalogPairDto(string Key, string Left, string Right);

public record CatalogSkillGroupDto(string Name, List<CatalogItemDto> Items);

public record CatalogCauseDto(string Key, string Name, string Description, string Color);

/// <summary>Perguntas do formulario (vem de Common/ApplicationCatalog; a area de cada item nao sai daqui).</summary>
public record ApplicationCatalogDto(
    List<string> EducationLevels,
    List<string> EducationStatuses,
    List<string> Sources,
    List<CatalogWayDto> Ways,
    int MaxWays,
    List<CatalogItemDto> Commitments,
    List<string> CommitmentAnswers,
    List<CatalogPairDto> Pairs,
    List<CatalogItemDto> GroupRoles,
    int GroupRoleCount,
    List<string> LeadDone,
    List<CatalogSkillGroupDto> SkillGroups,
    List<string> SkillLevels,
    List<CatalogCauseDto> Causes,
    List<string> Hours);

/// <summary>Pagina publica de inscricao do nucleo.</summary>
public record ApplicationFormDto(string OrganizationName, string? City, string PrivacyVersion, ApplicationCatalogDto Catalog);

/// <summary>
/// Respostas do formulario, como a tela manda e como ficam guardadas (VolunteerApplication.AnswersJson). As chaves
/// sao as do catalogo; a validacao confere cada uma.
/// </summary>
public class ApplicationAnswers
{
    public string? EducationLevel { get; set; }
    public string? EducationStatus { get; set; }
    [MaxLength(120, ErrorMessage = "O curso pode ter até 120 caracteres.")]
    public string? Course { get; set; }
    [MaxLength(120, ErrorMessage = "A instituição pode ter até 120 caracteres.")]
    public string? Institution { get; set; }
    public List<string> Sources { get; set; } = new();

    /// <summary>Frentes (chaves), uma ou duas, na ordem de preferencia.</summary>
    public List<string> Ways { get; set; } = new();

    /// <summary>Cada compromisso (chave) e a resposta (Sim, Depende, Não).</summary>
    public Dictionary<string, string> Commitments { get; set; } = new();

    /// <summary>Posicao em cada par, na ordem do catalogo (0 a 4).</summary>
    public List<int> Pairs { get; set; } = new();
    public List<string> GroupRoles { get; set; } = new();
    public string? LeadDone { get; set; }
    [MaxLength(200, ErrorMessage = "A experiência de liderança pode ter até 200 caracteres.")]
    public string? LeadDetail { get; set; }

    /// <summary>Habilidade (chave) e o nivel: 1 ja fiz, 2 faco bem, 3 posso ensinar.</summary>
    public Dictionary<string, int> Skills { get; set; } = new();

    /// <summary>Exatamente duas causas; a primeira e a principal.</summary>
    public List<string> Causes { get; set; } = new();
    public string? Hours { get; set; }

    /// <summary>Se ja fez trabalho voluntario e, se sim, como foi.</summary>
    public bool? VolunteeredBefore { get; set; }
    [MaxLength(400, ErrorMessage = "A experiência como voluntário pode ter até 400 caracteres.")]
    public string? VolunteerExperience { get; set; }

    /// <summary>O que a pessoa gosta de fazer fora do trabalho ou dos estudos (hobbies, esportes, idiomas).</summary>
    [MaxLength(300, ErrorMessage = "O que você gosta de fazer pode ter até 300 caracteres.")]
    public string? Interests { get; set; }

    // Perguntas que sairam do formulario: so as inscricoes antigas tem (o envio novo limpa).
    public string? LeadInterest { get; set; }
    public List<string> Credentials { get; set; } = new();
    [MaxLength(300, ErrorMessage = "O campo \"mais alguma coisa\" pode ter até 300 caracteres.")]
    public string? SkillsExtra { get; set; }
    public string? Mode { get; set; }

    [MaxLength(600, ErrorMessage = "A resposta sobre algo de que você se orgulha pode ter até 600 caracteres.")]
    public string? ProudOf { get; set; }
    [MaxLength(400, ErrorMessage = "A resposta sobre por que quer ser voluntário pode ter até 400 caracteres.")]
    public string? Motivation { get; set; }
}

public class SubmitApplicationRequest
{
    [Required(ErrorMessage = "Informe seu nome.")]
    [MaxLength(160, ErrorMessage = "O nome pode ter até 160 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [MaxLength(200, ErrorMessage = "O e-mail pode ter até 200 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe seu WhatsApp.")]
    [MaxLength(40, ErrorMessage = "O WhatsApp pode ter até 40 caracteres.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe seu Instagram.")]
    [MaxLength(60, ErrorMessage = "O Instagram pode ter até 60 caracteres.")]
    public string Instagram { get; set; } = string.Empty;

    [MaxLength(120, ErrorMessage = "O bairro pode ter até 120 caracteres.")]
    public string? HomeDistrict { get; set; }
    [MaxLength(120, ErrorMessage = "A cidade pode ter até 120 caracteres.")]
    public string? HomeCity { get; set; }

    public List<AvailabilitySlotDto> Availability { get; set; } = new();

    [Required(ErrorMessage = "Responda o formulário.")]
    public ApplicationAnswers? Answers { get; set; }

    public bool IsAdult { get; set; }
    public bool AcceptsPrivacy { get; set; }

    /// <summary>Campo escondido na tela: so robo preenche (o envio e descartado sem aviso).</summary>
    public string? Website { get; set; }
}

/// <summary>Inscricao recebida: o codigo e o segredo do link de acompanhamento (so aparece aqui, uma vez).</summary>
public record ApplicationCreatedDto(string Code, string AccessToken);

// ---------- Acompanhamento (link do candidato) ----------

public record ApplicationStepDto(ApplicationStage Stage, DateTime At);

public record ApplicationStatusDto(
    string Code,
    string FirstName,
    string OrganizationName,
    ApplicationStage Stage,
    DateTime CreatedAt,
    DateTime StageChangedAt,
    DateTime? InterviewAt,
    string? InterviewPlace,
    string? Message,
    string Email,
    string? Phone,
    string? Instagram,
    List<string> Ways,
    List<string> Causes,
    string? Hours,
    List<ApplicationStepDto> Steps);

public class UpdateApplicationContactRequest
{
    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [MaxLength(200, ErrorMessage = "O e-mail pode ter até 200 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe seu WhatsApp.")]
    [MaxLength(40, ErrorMessage = "O WhatsApp pode ter até 40 caracteres.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe seu Instagram.")]
    [MaxLength(60, ErrorMessage = "O Instagram pode ter até 60 caracteres.")]
    public string Instagram { get; set; } = string.Empty;
}

// ---------- Equipe de recrutamento ----------

/// <summary>Compromisso do "Na prática" e a resposta da pessoa.</summary>
public record ApplicationCommitmentDto(string Label, string Answer);

public record AreaFitDto(ApplicationArea Area, string Name, int Percent, string Roles, List<string> Evidence);

public record ApplicationListItemDto(
    Guid Id,
    string Code,
    string Name,
    ApplicationStage Stage,
    DateTime CreatedAt,
    DateTime StageChangedAt,
    string? Course,
    string? Institution,
    string? Hours,
    List<string> Causes,
    ApplicationArea TopArea,
    int FitProjetos,
    int FitPessoas,
    int FitComunicacao,
    int FitAdministrativo,
    Guid? VolunteerId,
    bool Anonymized);

public record ApplicationPairDto(string Left, string Right, int Value);

public record ApplicationSkillDto(string Group, string Label, string Level);

public record ApplicationEventDto(ApplicationStage Stage, DateTime At, string? Note, string? ByName);

public record ApplicationDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Email,
    string? Phone,
    string? Instagram,
    string? HomeDistrict,
    string? HomeCity,
    ApplicationStage Stage,
    DateTime CreatedAt,
    DateTime StageChangedAt,
    string? Education,
    string? Course,
    string? Institution,
    List<string> Sources,
    List<AreaFitDto> Fit,
    List<string> Ways,
    List<ApplicationCommitmentDto> Commitments,
    List<ApplicationPairDto> Pairs,
    List<string> GroupRoles,
    string? LeadDone,
    string? LeadDetail,
    string? LeadInterest,
    List<ApplicationSkillDto> Skills,
    List<string> Credentials,
    string? SkillsExtra,
    List<string> Causes,
    string? Hours,
    string? Mode,
    bool? VolunteeredBefore,
    string? VolunteerExperience,
    string? Interests,
    List<AvailabilitySlotDto> Availability,
    string? ProudOf,
    string? Motivation,
    DateTime? InterviewAt,
    string? InterviewPlace,
    string? MessageToCandidate,
    Guid? VolunteerId,
    string? VolunteerName,
    bool Anonymized,
    List<ApplicationEventDto> Events);

public class ChangeApplicationStageRequest
{
    [Required(ErrorMessage = "Escolha a etapa.")]
    public ApplicationStage? Stage { get; set; }

    [MaxLength(1000, ErrorMessage = "A observação pode ter até 1000 caracteres.")]
    public string? Note { get; set; }

    /// <summary>Conversa marcada (so na etapa Entrevista).</summary>
    public DateTime? InterviewAt { get; set; }

    [MaxLength(200, ErrorMessage = "O local pode ter até 200 caracteres.")]
    public string? InterviewPlace { get; set; }

    /// <summary>Recado que a pessoa ve no acompanhamento (vazio: tira o recado).</summary>
    [MaxLength(1000, ErrorMessage = "O recado pode ter até 1000 caracteres.")]
    public string? MessageToCandidate { get; set; }
}

public class ApproveApplicationRequest
{
    /// <summary>Setor do voluntario criado (opcional).</summary>
    public Guid? SectorId { get; set; }

    [MaxLength(1000, ErrorMessage = "A observação pode ter até 1000 caracteres.")]
    public string? Note { get; set; }
}

/// <summary>Resultado da aprovacao: o voluntario criado, ou o ja existente (com o mesmo e-mail) reativado.</summary>
public record ApproveApplicationResultDto(Guid VolunteerId, bool ExistingVolunteer);

/// <summary>Link de inscricao do nucleo, para a equipe ligar, pausar e copiar.</summary>
public record ApplicationFormSettingsDto(bool Open, string? Token, int NewCount);

public class UpdateApplicationFormRequest
{
    public bool Open { get; set; }
}
