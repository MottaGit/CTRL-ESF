using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esf.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class ActivitiesController : ControllerBase
{
    private readonly ActivityService _activities;
    private readonly ActivityCommentService _comments;
    private readonly FollowService _follow;
    private readonly ICurrentUser _currentUser;

    public ActivitiesController(ActivityService activities, ActivityCommentService comments, FollowService follow,
        ICurrentUser currentUser)
    {
        _activities = activities;
        _comments = comments;
        _follow = follow;
        _currentUser = currentUser;
    }

    [HttpGet("projects/{projectId:guid}/activities")]
    public async Task<ActionResult<List<ActivityDto>>> ListByProject(Guid projectId)
        => Ok(await _activities.ListByProjectAsync(projectId));

    /// <summary>Proximos prazos pendentes. Com mine=true, so os do voluntario vinculado ao usuario logado.</summary>
    [HttpGet("activities/upcoming")]
    public async Task<ActionResult<List<ActivityDto>>> Upcoming([FromQuery] int take = 8, [FromQuery] bool mine = false)
    {
        take = Math.Clamp(take, 1, 50);
        return Ok(mine
            ? await _activities.ListUpcomingForUserAsync(_currentUser.RequireId(), take)
            : await _activities.ListUpcomingAsync(take));
    }

    /// <summary>
    /// Sugestoes para uma visita do projeto (coordenacao, porque usa bairro e turnos das pessoas): os turnos com mais
    /// gente livre nas proximas duas semanas e, com dia e turno, todos os voluntarios ativos na ordem sugerida.
    /// activityId: a visita sendo editada (nao conta como "outra visita" no turno).
    /// </summary>
    [HttpGet("projects/{projectId:guid}/visit-suggestions")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<ActionResult<VisitSuggestionsDto>> VisitSuggestions(Guid projectId, [FromQuery] DateOnly? date,
        [FromQuery] Shift? shift, [FromQuery] Guid? activityId, [FromServices] VisitPlannerService planner)
        => Ok(await planner.SuggestAsync(projectId, date, shift, activityId));

    /// <summary>
    /// Tela Tarefas (lista, quadro e calendario): tarefas sem projeto e as de projetos ativos; concluidas dos ultimos
    /// 30 dias. Com projectId, todas as tarefas daquele projeto (mesmo pausado ou concluido).
    /// </summary>
    [HttpGet("activities/board")]
    public async Task<ActionResult<List<ActivityDto>>> Board([FromQuery] Guid? projectId)
        => Ok(await _activities.ListBoardAsync(projectId));

    /// <summary>Tarefas arquivadas, as mais recentes primeiro.</summary>
    [HttpGet("activities/archived")]
    public async Task<ActionResult<List<ActivityDto>>> Archived() => Ok(await _activities.ListArchivedAsync());

    /// <summary>Acha tambem a arquivada (o link de um aviso antigo abre com "Restaurar").</summary>
    [HttpGet("activities/{id:guid}")]
    public async Task<ActionResult<ActivityDto>> Get(Guid id) => Ok(await _activities.GetAsync(id));

    /// <summary>Tarefa nova; o projeto (ProjectId) e opcional.</summary>
    [HttpPost("activities")]
    public async Task<ActionResult<ActivityDto>> Create(SaveActivityRequest request)
        => Ok(await _activities.CreateAsync(request));

    /// <summary>Tarefa nova no projeto da rota (o ProjectId do corpo e ignorado).</summary>
    [HttpPost("projects/{projectId:guid}/activities")]
    public async Task<ActionResult<ActivityDto>> CreateInProject(Guid projectId, SaveActivityRequest request)
        => Ok(await _activities.CreateAsync(projectId, request));

    [HttpPut("activities/{id:guid}")]
    public async Task<ActionResult<ActivityDto>> Update(Guid id, SaveActivityRequest request)
        => Ok(await _activities.UpdateAsync(id, request));

    [HttpPatch("activities/{id:guid}/status")]
    public async Task<ActionResult<ActivityDto>> UpdateStatus(Guid id, UpdateActivityStatusRequest request)
        => Ok(await _activities.UpdateStatusAsync(id, request.Status!.Value, request.BlockedReason));

    /// <summary>Arquiva a tarefa (qualquer pessoa do nucleo); volta igual com "Restaurar".</summary>
    [HttpPost("activities/{id:guid}/archive")]
    public async Task<ActionResult<ActivityDto>> Archive(Guid id) => Ok(await _activities.ArchiveAsync(id));

    [HttpPost("activities/{id:guid}/restore")]
    public async Task<ActionResult<ActivityDto>> Restore(Guid id) => Ok(await _activities.RestoreAsync(id));

    /// <summary>Exclui de vez uma tarefa arquivada (so a coordenacao e a administracao).</summary>
    [HttpDelete("activities/{id:guid}")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _activities.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>O que fica dentro da atividade: checklist, anexos, comentarios, quem criou e se a pessoa segue.</summary>
    [HttpGet("activities/{id:guid}/details")]
    public async Task<ActionResult<ActivityDetailsDto>> Details(Guid id) => Ok(await _activities.GetDetailsAsync(id));

    /// <summary>Linha do tempo: o que mudou na tarefa, no checklist e nos anexos (sem os comentarios).</summary>
    [HttpGet("activities/{id:guid}/history")]
    public async Task<ActionResult<List<AuditEntryDto>>> History(Guid id) => Ok(await _activities.HistoryAsync(id));

    /// <summary>Seguir (ou deixar de seguir) a tarefa: recebe os avisos dela no sininho.</summary>
    [HttpPut("activities/{id:guid}/follow")]
    public async Task<ActionResult<FollowDto>> Follow(Guid id, SetFollowRequest request)
        => Ok(await _follow.SetActivityAsync(id, request.Following));

    [HttpPost("activities/{id:guid}/checklist")]
    public async Task<ActionResult<ChecklistItemDto>> AddChecklistItem(Guid id, SaveChecklistItemRequest request)
        => Ok(await _activities.AddChecklistItemAsync(id, request));

    /// <summary>Nova ordem do checklist (todos os itens, do primeiro ao ultimo).</summary>
    [HttpPut("activities/{id:guid}/checklist/order")]
    public async Task<ActionResult<List<ChecklistItemDto>>> ReorderChecklist(Guid id, ReorderChecklistRequest request)
        => Ok(await _activities.ReorderChecklistAsync(id, request));

    [HttpPut("checklist/{itemId:guid}")]
    public async Task<ActionResult<ChecklistItemDto>> UpdateChecklistItem(Guid itemId, UpdateChecklistItemRequest request)
        => Ok(await _activities.UpdateChecklistItemAsync(itemId, request));

    /// <summary>Quem cuida do passo e o prazo dele.</summary>
    [HttpPut("checklist/{itemId:guid}/plan")]
    public async Task<ActionResult<ChecklistItemDto>> PlanChecklistItem(Guid itemId, PlanChecklistItemRequest request)
        => Ok(await _activities.PlanChecklistItemAsync(itemId, request));

    /// <summary>"Virar tarefa": o passo sai do checklist e vira uma tarefa no mesmo projeto ou setor.</summary>
    [HttpPost("checklist/{itemId:guid}/convert")]
    public async Task<ActionResult<ActivityDto>> ConvertChecklistItem(Guid itemId)
        => Ok(await _activities.ConvertChecklistItemAsync(itemId));

    [HttpDelete("checklist/{itemId:guid}")]
    public async Task<IActionResult> DeleteChecklistItem(Guid itemId)
    {
        await _activities.DeleteChecklistItemAsync(itemId);
        return NoContent();
    }

    /// <summary>Quem pode ser mencionado com @ nos comentarios desta atividade (a equipe vem primeiro).</summary>
    [HttpGet("activities/{id:guid}/mentionable")]
    public async Task<ActionResult<List<MentionableDto>>> Mentionable(Guid id) => Ok(await _comments.MentionableAsync(id));

    [HttpPost("activities/{id:guid}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(Guid id, SaveCommentRequest request)
        => Ok(await _comments.AddAsync(id, request));

    /// <summary>So quem escreveu.</summary>
    [HttpPut("comments/{commentId:guid}")]
    public async Task<ActionResult<CommentDto>> UpdateComment(Guid commentId, SaveCommentRequest request)
        => Ok(await _comments.UpdateAsync(commentId, request));

    /// <summary>Quem escreveu ou a coordenacao.</summary>
    [HttpDelete("comments/{commentId:guid}")]
    public async Task<IActionResult> DeleteComment(Guid commentId)
    {
        await _comments.DeleteAsync(commentId);
        return NoContent();
    }

    /// <summary>Se a pessoa logada segue o projeto (recebe os avisos das tarefas dele).</summary>
    [HttpGet("projects/{projectId:guid}/follow")]
    public async Task<ActionResult<FollowDto>> ProjectFollow(Guid projectId) => Ok(await _follow.GetProjectAsync(projectId));

    [HttpPut("projects/{projectId:guid}/follow")]
    public async Task<ActionResult<FollowDto>> SetProjectFollow(Guid projectId, SetFollowRequest request)
        => Ok(await _follow.SetProjectAsync(projectId, request.Following));
}
