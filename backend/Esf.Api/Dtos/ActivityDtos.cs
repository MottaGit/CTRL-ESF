using System.ComponentModel.DataAnnotations;
using Esf.Api.Domain;

namespace Esf.Api.Dtos;

public record ActivityDto(
    Guid Id,
    // Vazio na tarefa so do setor (sem projeto).
    Guid? ProjectId,
    string? ProjectName,
    string Title,
    string? Description,
    Guid? AssignedVolunteerId,
    string? AssignedVolunteerName,
    ActivityStatus Status,
    ActivityPriority Priority,
    DateOnly? DueDate,
    bool IsLate,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    // Foto do responsavel (null sem responsavel ou sem foto).
    string? AssignedVolunteerPhotoUrl,
    // O que esta travando a atividade (so quando bloqueada).
    string? BlockedReason,
    // Programa do projeto (preenchido quando o projeto e seu programa foram carregados).
    Guid? ProgramId,
    string? ProgramName,
    // Resumo do que fica dentro da atividade (checklist e anexos), para os cards e a lista.
    int ChecklistTotal,
    int ChecklistDone,
    int AttachmentsCount,
    int CommentsCount,
    // Icone e cor do programa (preenchidos quando o projeto e seu programa foram carregados).
    string? ProgramIcon,
    string? ProgramColor,
    // Visita: dia (DueDate), turno, hora opcional e a segunda pessoa (acompanhante).
    ActivityKind Kind,
    Shift? VisitShift,
    string? VisitTime,
    Guid? CompanionVolunteerId,
    string? CompanionVolunteerName,
    string? CompanionVolunteerPhotoUrl,
    // Setor que cuida da tarefa.
    VolunteerSector Sector,
    // Arquivada em (null: valendo). A arquivada so aparece na lista "Arquivadas" e aberta por link.
    DateTime? ArchivedAt);

public record ChecklistItemDto(
    Guid Id,
    string Text,
    bool Done,
    DateTime? DoneAt,
    // Quem cuida do passo e o prazo dele (opcionais).
    Guid? AssignedVolunteerId,
    string? AssignedVolunteerName,
    DateOnly? DueDate);

/// <summary>O que fica dentro da atividade: checklist, anexos, comentarios e quem criou.</summary>
public record ActivityDetailsDto(
    List<ChecklistItemDto> Checklist,
    List<ProjectFileDto> Attachments,
    List<CommentDto> Comments,
    // Quem criou a tarefa (null: criada antes de a plataforma guardar, ou pela demonstracao).
    string? CreatedByName,
    // A pessoa logada segue a tarefa (recebe os avisos dela). CanFollow: o acesso tem voluntario vinculado.
    bool Following,
    bool CanFollow);

/// <summary>Seguir uma tarefa ou um projeto: o estado para a pessoa logada.</summary>
public record FollowDto(bool Following);

public class SetFollowRequest
{
    public bool Following { get; set; }
}

/// <summary>Passo de checklist de alguem, para o bloco "Seus itens" do Inicio.</summary>
public record MyChecklistItemDto(
    Guid Id,
    string Text,
    DateOnly? DueDate,
    Guid ActivityId,
    string ActivityTitle,
    Guid? ProjectId,
    string? ProjectName,
    VolunteerSector Sector);

/// <summary>Quem cuida do passo e o prazo dele; vazio tira.</summary>
public class PlanChecklistItemRequest
{
    public Guid? AssignedVolunteerId { get; set; }
    public DateOnly? DueDate { get; set; }
}

/// <summary>Nova ordem do checklist: todos os itens da tarefa, do primeiro ao ultimo.</summary>
public class ReorderChecklistRequest
{
    [Required(ErrorMessage = "Informe a ordem dos itens.")]
    public List<Guid> ItemIds { get; set; } = new();
}

public record MentionDto(Guid VolunteerId, string Name);

public record CommentDto(
    Guid Id,
    Guid? AuthorUserId,
    string AuthorName,
    string? AuthorPhotoUrl,
    string Text,
    List<MentionDto> Mentions,
    DateTime CreatedAt,
    DateTime? EditedAt,
    // Editar: so quem escreveu. Apagar: quem escreveu e a coordenacao.
    bool CanEdit,
    bool CanDelete);

/// <summary>
/// Quem pode ser mencionado com @ (tem acesso a plataforma); InTeam: esta na equipe do projeto (na tarefa sem projeto,
/// e do setor dela).
/// </summary>
public record MentionableDto(Guid VolunteerId, string Name, string? PhotoUrl, bool InTeam);

public class SaveCommentRequest
{
    [Required(ErrorMessage = "Escreva o comentário.")]
    [StringLength(2000, MinimumLength = 1, ErrorMessage = "O comentário deve ter até 2000 caracteres.")]
    public string Text { get; set; } = string.Empty;

    /// <summary>Voluntarios mencionados com @ (recebem aviso).</summary>
    public List<Guid>? MentionedVolunteerIds { get; set; }
}

public class SaveChecklistItemRequest
{
    [Required(ErrorMessage = "Escreva o item.")]
    [StringLength(300, MinimumLength = 1, ErrorMessage = "O item deve ter até 300 caracteres.")]
    public string Text { get; set; } = string.Empty;

    /// <summary>Opcional: quem cuida do passo.</summary>
    public Guid? AssignedVolunteerId { get; set; }

    /// <summary>Opcional: prazo do passo.</summary>
    public DateOnly? DueDate { get; set; }
}

/// <summary>Marcar/desmarcar e/ou reescrever um item (o que vier vazio fica como esta).</summary>
public class UpdateChecklistItemRequest
{
    [StringLength(300, MinimumLength = 1, ErrorMessage = "O item deve ter até 300 caracteres.")]
    public string? Text { get; set; }

    public bool? Done { get; set; }
}

public class SaveActivityRequest
{
    /// <summary>Projeto da tarefa; vazio, a tarefa e so do setor. Ao salvar uma tarefa existente, muda o projeto.</summary>
    public Guid? ProjectId { get; set; }

    /// <summary>Setor que cuida da tarefa. Vazio: na tarefa nova, o de quem cria; na existente, fica o que estava.</summary>
    public VolunteerSector? Sector { get; set; }

    [Required(ErrorMessage = "Informe o título da tarefa.")]
    [StringLength(200, MinimumLength = 3, ErrorMessage = "O título deve ter entre 3 e 200 caracteres.")]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
    public Guid? AssignedVolunteerId { get; set; }

    [Required(ErrorMessage = "Selecione o status.")]
    public ActivityStatus? Status { get; set; }

    [Required(ErrorMessage = "Selecione a prioridade.")]
    public ActivityPriority? Priority { get; set; }

    public DateOnly? DueDate { get; set; }

    /// <summary>Opcional; so e guardado quando o status e Bloqueada.</summary>
    [StringLength(300, ErrorMessage = "Descreva o bloqueio em até 300 caracteres.")]
    public string? BlockedReason { get; set; }

    /// <summary>Tarefa comum (padrao) ou visita: a visita pede dia (DueDate), turno e duas pessoas diferentes.</summary>
    public ActivityKind Kind { get; set; } = ActivityKind.Tarefa;

    public Shift? VisitShift { get; set; }

    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Informe a hora da visita como 14:30.")]
    public string? VisitTime { get; set; }

    /// <summary>Segunda pessoa da visita (ignorada nas tarefas comuns).</summary>
    public Guid? CompanionVolunteerId { get; set; }
}

public class UpdateActivityStatusRequest
{
    [Required(ErrorMessage = "Selecione o status.")]
    public ActivityStatus? Status { get; set; }

    /// <summary>Opcional; so e guardado quando o status e Bloqueada.</summary>
    [StringLength(300, ErrorMessage = "Descreva o bloqueio em até 300 caracteres.")]
    public string? BlockedReason { get; set; }
}
