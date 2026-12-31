using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class ActivityService
{
    /// <summary>Quantas linhas a linha do tempo da tarefa traz (as mais recentes).</summary>
    private const int HistoryLimit = 200;

    private readonly EsfDbContext _db;
    private readonly NotificationService _notifications;
    private readonly ActivityCommentService _comments;
    private readonly FileStorageService _storage;

    public ActivityService(EsfDbContext db, NotificationService notifications, ActivityCommentService comments,
        FileStorageService storage)
    {
        _db = db;
        _notifications = notifications;
        _comments = comments;
        _storage = storage;
    }

    public async Task<List<ActivityDto>> ListByProjectAsync(Guid projectId)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId))
            throw AppException.NotFound("Projeto");

        var activities = await _db.Activities
            .AsNoTracking()
            .Include(a => a.AssignedVolunteer)
            .Where(a => a.ProjectId == projectId)
            .OrderBy(a => a.Status)
            .ThenByDescending(a => a.Priority)
            .ToListAsync();

        return await WithCountsAsync(activities);
    }

    /// <summary>Concluidas que continuam aparecendo no quadro de atividades.</summary>
    public const int BoardDoneDays = 30;

    /// <summary>
    /// Tela Tarefas (lista, quadro e calendario): as tarefas sem projeto (de cada setor) e as dos projetos em planejamento
    /// ou em andamento (nao arquivados). Das concluidas, so as dos ultimos <see cref="BoardDoneDays"/> dias. Com projectId
    /// (a tela filtrada por um projeto, que pode estar pausado ou concluido), todas as tarefas dele, concluidas inclusive.
    /// Os demais filtros e a ordem ficam no navegador.
    /// </summary>
    public async Task<List<ActivityDto>> ListBoardAsync(Guid? projectId = null)
    {
        var query = _db.Activities
            .AsNoTracking()
            .Include(a => a.AssignedVolunteer)
            .Include(a => a.Project).ThenInclude(p => p!.Program)
            .AsQueryable();

        if (projectId.HasValue)
        {
            if (!await _db.Projects.AnyAsync(p => p.Id == projectId.Value)) throw AppException.NotFound("Projeto");
            query = query.Where(a => a.ProjectId == projectId.Value);
        }
        else
        {
            var doneSince = DateTime.UtcNow.AddDays(-BoardDoneDays);
            query = query
                .Current()
                .Where(a => a.Status != ActivityStatus.Concluida || a.CompletedAt >= doneSince);
        }

        return await WithCountsAsync(await query.ToListAsync());
    }

    /// <summary>Tarefas arquivadas (as mais recentes primeiro), para restaurar ou, pela coordenacao, excluir de vez.</summary>
    public async Task<List<ActivityDto>> ListArchivedAsync()
    {
        return await WithArchivedAsync(async () =>
        {
            var activities = await _db.Activities
                .AsNoTracking()
                .Include(a => a.AssignedVolunteer)
                .Include(a => a.Project).ThenInclude(p => p!.Program)
                .Where(a => a.ArchivedAt != null)
                .OrderByDescending(a => a.ArchivedAt)
                .ToListAsync();
            return await WithCountsAsync(activities);
        });
    }

    /// <summary>Atividades pendentes com prazo proximo, usadas no dashboard.</summary>
    public async Task<List<ActivityDto>> ListUpcomingAsync(int take = 8, Guid? assignedVolunteerId = null)
    {
        var query = _db.Activities
            .AsNoTracking()
            .Include(a => a.AssignedVolunteer)
            .Include(a => a.Project)
            .NotArchived()
            .Where(a => a.Status != ActivityStatus.Concluida);

        if (assignedVolunteerId.HasValue)
            query = query.Involving(assignedVolunteerId.Value);

        var activities = await query
            .OrderBy(a => a.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(a => a.Priority)
            .Take(take)
            .ToListAsync();

        return await WithCountsAsync(activities);
    }

    /// <summary>"Minhas atividades": pendentes atribuidas ao voluntario vinculado ao usuario.</summary>
    public async Task<List<ActivityDto>> ListUpcomingForUserAsync(Guid userId, int take = 8)
    {
        var volunteerId = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.VolunteerId)
            .FirstOrDefaultAsync();

        // Sem voluntario vinculado nao ha como saber quais atividades sao da pessoa.
        return volunteerId.HasValue ? await ListUpcomingAsync(take, volunteerId.Value) : new List<ActivityDto>();
    }

    /// <summary>Tarefa nova no projeto (o ProjectId do pedido e trocado por este).</summary>
    public Task<ActivityDto> CreateAsync(Guid projectId, SaveActivityRequest request)
    {
        request.ProjectId = projectId;
        return CreateAsync(request);
    }

    /// <summary>
    /// Tarefa nova, com ou sem projeto (ProjectId). Sem projeto e sem setor, vale o de quem cria. Quem cria passa a seguir a
    /// tarefa, e quem segue o projeto e avisado. O checklist, se vier, entra no mesmo SaveChanges: ou vai tudo, ou nada.
    /// </summary>
    public async Task<ActivityDto> CreateAsync(SaveActivityRequest request, IReadOnlyList<SaveChecklistItemRequest>? checklist = null)
    {
        var projectId = request.ProjectId;
        await EnsureProjectExistsAsync(projectId);
        await EnsureAssigneeExistsAsync(request.AssignedVolunteerId);
        await SectorService.EnsureExistsAsync(_db, request.SectorId);

        var activity = new Activity { ProjectId = projectId };
        Apply(activity, request);
        activity.SectorId = request.SectorId ?? (projectId.HasValue ? null : await DefaultSectorAsync());
        activity.CreatedAt = DateTime.UtcNow;

        _db.Activities.Add(activity);
        await TagService.ApplyAsync(_db, activity, request.TagIds);
        await JoinTeamAsync(activity);
        await _notifications.ActivityAssignedAsync(activity, ActivityPeople.Of(activity));
        await _notifications.ActivityCreatedAsync(activity);
        if (checklist is { Count: > 0 })
        {
            var items = await NewChecklistItemsAsync(activity, checklist, firstPosition: 0);
            // O responsavel ja recebe o aviso da tarefa inteira: nao precisa de outro pelos itens dele.
            await _notifications.ChecklistItemsAssignedAsync(activity,
                items.Where(i => i.AssignedVolunteerId != activity.AssignedVolunteerId).ToList());
        }
        await _notifications.ActorFollowsAsync(activity.Id);
        await TouchProjectAsync(projectId);
        await _db.SaveChangesAsync();

        return await GetAsync(activity.Id);
    }

    /// <summary>
    /// Muda so os campos que vieram no pedido: a tela de quem salva pode estar aberta ha horas, e o que outra pessoa
    /// mudou nos outros campos fica. O status muda por UpdateStatusAsync. Mudar de projeto leva os anexos junto (eles
    /// ficam na aba Arquivos do projeto da tarefa).
    /// </summary>
    public async Task<ActivityDto> UpdateAsync(Guid id, UpdateActivityRequest request)
    {
        var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == id) ?? throw await ArchivedOrMissingAsync(id);
        var previousPeople = ActivityPeople.Of(activity);

        if (request.Has(nameof(request.Title)))
        {
            if (string.IsNullOrWhiteSpace(request.Title)) throw new AppException("Informe o título da tarefa.");
            activity.Title = request.Title.Trim();
        }
        if (request.Has(nameof(request.Description))) activity.Description = TextOrNull(request.Description);
        if (request.Has(nameof(request.DueDate))) activity.DueDate = request.DueDate;
        if (request.Has(nameof(request.Priority)))
            activity.Priority = request.Priority ?? throw new AppException("Selecione a prioridade.");
        if (request.Has(nameof(request.SectorId)))
        {
            await SectorService.EnsureExistsAsync(_db, request.SectorId);
            activity.SectorId = request.SectorId;
        }
        if (request.Has(nameof(request.AssignedVolunteerId)))
        {
            await EnsureAssigneeExistsAsync(request.AssignedVolunteerId);
            activity.AssignedVolunteerId = request.AssignedVolunteerId;
        }
        if (request.Has(nameof(request.ProjectId)) && request.ProjectId != activity.ProjectId)
        {
            await EnsureProjectExistsAsync(request.ProjectId);
            await TouchProjectAsync(activity.ProjectId);
            activity.ProjectId = request.ProjectId;
            foreach (var attachment in await _db.ProjectFiles.Where(f => f.ActivityId == id).ToListAsync())
                attachment.ProjectId = request.ProjectId;
        }

        await TagService.ChangeAsync(_db, activity, request.AddTagIds, request.RemoveTagIds);
        // So quando muda o projeto ou o responsavel: trocar o prazo nao traz de volta quem ja saiu da equipe.
        if (request.Has(nameof(request.ProjectId)) || request.Has(nameof(request.AssignedVolunteerId)))
            await JoinTeamAsync(activity);

        await _notifications.ActivityAssignedAsync(activity, ActivityPeople.Of(activity).Except(previousPeople).ToList());
        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();

        return await GetAsync(id);
    }

    public async Task<ActivityDto> UpdateStatusAsync(Guid id, ActivityStatus status, string? blockedReason = null)
    {
        var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == id) ?? throw await ArchivedOrMissingAsync(id);

        var previousStatus = activity.Status;
        activity.Status = status;
        activity.CompletedAt = status == ActivityStatus.Concluida ? DateTime.UtcNow : null;
        activity.BlockedReason = BlockedReasonFor(status, blockedReason);
        await _notifications.ActivityStatusChangedAsync(activity, previousStatus);

        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();

        return await GetAsync(id);
    }

    /// <summary>
    /// Arquiva a tarefa: ela sai do quadro, do Inicio, das contagens e dos relatorios, com tudo o que tem (checklist,
    /// anexos, comentarios), e volta igual com "Restaurar". Qualquer pessoa do nucleo pode arquivar.
    /// </summary>
    public async Task<ActivityDto> ArchiveAsync(Guid id)
    {
        var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == id) ?? throw await ArchivedOrMissingAsync(id);
        activity.ArchivedAt = DateTime.UtcNow;
        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();
        return await GetAsync(id);
    }

    /// <summary>Tira a tarefa do arquivo: ela volta como estava (status, pessoas, prazo).</summary>
    public async Task<ActivityDto> RestoreAsync(Guid id)
    {
        _db.IncludeArchivedActivities = true;
        try
        {
            var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == id)
                           ?? throw AppException.NotFound("Tarefa", feminine: true);
            activity.ArchivedAt = null;
            await TouchProjectAsync(activity.ProjectId);
            await _db.SaveChangesAsync();
        }
        finally
        {
            _db.IncludeArchivedActivities = false;
        }
        return await GetAsync(id);
    }

    /// <summary>
    /// Exclui de vez uma tarefa arquivada (a rota e so da coordenacao), com checklist e comentarios. Os anexos da tarefa
    /// de projeto continuam na aba Arquivos dele; os da tarefa sem projeto nao teriam onde ficar e saem junto.
    /// </summary>
    public async Task DeleteAsync(Guid id)
    {
        List<ProjectFile> orphans;
        _db.IncludeArchivedActivities = true;
        try
        {
            var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == id)
                           ?? throw AppException.NotFound("Tarefa", feminine: true);
            if (activity.ArchivedAt is null)
                throw AppException.Conflict("Só dá para excluir de vez uma tarefa arquivada: arquive antes.");

            orphans = activity.ProjectId is null
                ? await _db.ProjectFiles.Where(f => f.ActivityId == id).ToListAsync()
                : new List<ProjectFile>();
            _db.ProjectFiles.RemoveRange(orphans);
            _db.Activities.Remove(activity);
            await TouchProjectAsync(activity.ProjectId);
            await _db.SaveChangesAsync();
        }
        finally
        {
            _db.IncludeArchivedActivities = false;
        }

        await _storage.DeleteManyAsync(orphans.Select(f => f.StoredName));
    }

    /// <summary>
    /// A tarefa como as listas mostram (com o resumo do checklist, dos anexos e dos comentarios). Acha tambem a
    /// arquivada: o link de um aviso antigo abre a tarefa com "Restaurar".
    /// </summary>
    public Task<ActivityDto> GetAsync(Guid id) => WithArchivedAsync(async () =>
    {
        var activity = await _db.Activities
            .AsNoTracking()
            .Include(a => a.AssignedVolunteer)
            .Include(a => a.Project).ThenInclude(p => p!.Program)
            .FirstOrDefaultAsync(a => a.Id == id) ?? throw AppException.NotFound("Tarefa", feminine: true);

        return (await WithCountsAsync(new List<Activity> { activity }))[0];
    });

    /// <summary>DTOs com o resumo do checklist e dos anexos (para os cards e a lista).</summary>
    private async Task<List<ActivityDto>> WithCountsAsync(List<Activity> activities)
    {
        var counts = await ActivityCounts.ForAsync(_db, activities.Select(a => a.Id).ToList());
        return activities.Select(a => Mapping.ToDto(a, counts.GetValueOrDefault(a.Id))).ToList();
    }

    // ---------- dentro da atividade: checklist, anexos, comentarios e linha do tempo ----------

    public Task<ActivityDetailsDto> GetDetailsAsync(Guid id) => WithArchivedAsync(async () =>
    {
        var activity = await _db.Activities.AsNoTracking()
                           .Where(a => a.Id == id)
                           .Select(a => new { a.Id, a.CreatedByUserId })
                           .FirstOrDefaultAsync()
                       ?? throw AppException.NotFound("Tarefa", feminine: true);

        var checklist = await _db.ActivityChecklistItems.AsNoTracking()
            .Include(i => i.AssignedVolunteer)
            .Where(i => i.ActivityId == id)
            .OrderBy(i => i.Position).ThenBy(i => i.CreatedAt)
            .ToListAsync();

        var attachments = await _db.ProjectFiles.AsNoTracking()
            .Include(f => f.UploadedByUser).ThenInclude(u => u!.Volunteer)
            .Include(f => f.Activity)
            .Where(f => f.ActivityId == id)
            .OrderBy(f => f.UploadedAt)
            .ToListAsync();

        // Quem criou: o nome atual (voluntario vinculado ou o nome do acesso).
        var createdBy = activity.CreatedByUserId is { } creatorId
            ? await _db.Users.Where(u => u.Id == creatorId)
                .Select(u => u.Volunteer != null ? u.Volunteer.Name : u.Name)
                .FirstOrDefaultAsync()
            : null;

        var myVolunteerId = await MyVolunteerIdAsync();
        var following = myVolunteerId.HasValue
                        && await _db.ActivityFollowers.AnyAsync(f => f.ActivityId == id && f.VolunteerId == myVolunteerId);

        return new ActivityDetailsDto(checklist.Select(Mapping.ToDto).ToList(), attachments.Select(Mapping.ToDto).ToList(),
            await _comments.ListAsync(id), createdBy, following, myVolunteerId.HasValue);
    });

    /// <summary>
    /// Linha do tempo da tarefa: o que mudou nela, no checklist e nos anexos (do historico de alteracoes), da mais
    /// antiga para a mais recente. Os comentarios ja aparecem por si, entao ficam de fora. Quem ve a tarefa ve isto.
    /// </summary>
    public Task<List<AuditEntryDto>> HistoryAsync(Guid id) => WithArchivedAsync(async () =>
    {
        if (!await _db.Activities.AnyAsync(a => a.Id == id)) throw AppException.NotFound("Tarefa", feminine: true);

        var rows = await _db.AuditEntries.AsNoTracking()
            .Where(e => e.ActivityId == id && e.EntityType != "Comentário")
            .OrderByDescending(e => e.At)
            .Take(HistoryLimit)
            .ToListAsync();
        rows.Reverse();

        return await new AuditService(_db).ToDtosAsync(rows);
    });

    public async Task<ChecklistItemDto> AddChecklistItemAsync(Guid activityId, SaveChecklistItemRequest request) =>
        (await AddChecklistItemsAsync(activityId, new[] { request }))[0];

    /// <summary>Varios itens no fim do checklist, na ordem em que vieram: entram todos ou nenhum. Devolve so os novos.</summary>
    public async Task<List<ChecklistItemDto>> AddChecklistItemsAsync(Guid activityId, IReadOnlyList<SaveChecklistItemRequest> requests)
    {
        var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == activityId) ?? throw await ArchivedOrMissingAsync(activityId);
        var last = await _db.ActivityChecklistItems
            .Where(i => i.ActivityId == activityId)
            .MaxAsync(i => (int?)i.Position) ?? -1;

        var items = await NewChecklistItemsAsync(activity, requests, last + 1);
        await _notifications.ChecklistItemsAssignedAsync(activity, items);
        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();

        var ids = items.Select(i => i.Id).ToList();
        var saved = await _db.ActivityChecklistItems.AsNoTracking()
            .Include(i => i.AssignedVolunteer)
            .Where(i => ids.Contains(i.Id))
            .OrderBy(i => i.Position)
            .ToListAsync();
        return saved.Select(Mapping.ToDto).ToList();
    }

    /// <summary>Itens prontos para gravar, a partir da posicao dada; quem chama avisa as pessoas e salva.</summary>
    private async Task<List<ActivityChecklistItem>> NewChecklistItemsAsync(Activity activity,
        IReadOnlyList<SaveChecklistItemRequest> requests, int firstPosition)
    {
        foreach (var volunteerId in requests.Select(r => r.AssignedVolunteerId).Distinct())
            await EnsureAssigneeExistsAsync(volunteerId);

        var items = requests.Select((request, index) => new ActivityChecklistItem
        {
            ActivityId = activity.Id,
            Text = request.Text.Trim(),
            Position = firstPosition + index,
            AssignedVolunteerId = request.AssignedVolunteerId,
            DueDate = request.DueDate
        }).ToList();
        _db.ActivityChecklistItems.AddRange(items);
        return items;
    }

    public async Task<ChecklistItemDto> UpdateChecklistItemAsync(Guid itemId, UpdateChecklistItemRequest request)
    {
        var item = await _db.ActivityChecklistItems.Include(i => i.Activity).FirstOrDefaultAsync(i => i.Id == itemId)
                   ?? throw AppException.NotFound("Item do checklist");

        if (!string.IsNullOrWhiteSpace(request.Text)) item.Text = request.Text.Trim();
        if (request.Done.HasValue && request.Done.Value != item.Done)
        {
            item.Done = request.Done.Value;
            item.DoneAt = item.Done ? DateTime.UtcNow : null;
        }

        await TouchProjectAsync(item.Activity!.ProjectId);
        await _db.SaveChangesAsync();
        return await ChecklistItemAsync(item.Id);
    }

    /// <summary>Quem cuida do passo e o prazo dele (os dois juntos; vazio tira). Quem recebe o passo e avisado.</summary>
    public async Task<ChecklistItemDto> PlanChecklistItemAsync(Guid itemId, PlanChecklistItemRequest request)
    {
        var item = await _db.ActivityChecklistItems.Include(i => i.Activity).FirstOrDefaultAsync(i => i.Id == itemId)
                   ?? throw AppException.NotFound("Item do checklist");
        await EnsureAssigneeExistsAsync(request.AssignedVolunteerId);

        if (request.AssignedVolunteerId is { } assignee && assignee != item.AssignedVolunteerId)
            await _notifications.ChecklistItemAssignedAsync(item.Activity!, item.Text, assignee);
        item.AssignedVolunteerId = request.AssignedVolunteerId;
        item.DueDate = request.DueDate;

        await TouchProjectAsync(item.Activity!.ProjectId);
        await _db.SaveChangesAsync();
        return await ChecklistItemAsync(item.Id);
    }

    /// <summary>Nova ordem do checklist (arrastar): a lista precisa ter todos os itens da tarefa, sem repetir.</summary>
    public async Task<List<ChecklistItemDto>> ReorderChecklistAsync(Guid activityId, ReorderChecklistRequest request)
    {
        var activity = await _db.Activities.FirstOrDefaultAsync(a => a.Id == activityId) ?? throw await ArchivedOrMissingAsync(activityId);
        var items = await _db.ActivityChecklistItems.Where(i => i.ActivityId == activityId).ToListAsync();

        var ids = request.ItemIds.Distinct().ToList();
        if (ids.Count != items.Count || items.Any(i => !ids.Contains(i.Id)))
            throw AppException.Conflict("O checklist mudou enquanto você reordenava: abra a tarefa de novo.");

        foreach (var item in items) item.Position = ids.IndexOf(item.Id);
        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();

        var ordered = await _db.ActivityChecklistItems.AsNoTracking()
            .Include(i => i.AssignedVolunteer)
            .Where(i => i.ActivityId == activityId)
            .OrderBy(i => i.Position).ThenBy(i => i.CreatedAt)
            .ToListAsync();
        return ordered.Select(Mapping.ToDto).ToList();
    }

    /// <summary>
    /// "Virar tarefa": o passo sai do checklist e vira uma tarefa propria no mesmo projeto (ou setor), com o mesmo
    /// responsavel e prazo, nao iniciada.
    /// </summary>
    public async Task<ActivityDto> ConvertChecklistItemAsync(Guid itemId)
    {
        var item = await _db.ActivityChecklistItems.Include(i => i.Activity).FirstOrDefaultAsync(i => i.Id == itemId)
                   ?? throw AppException.NotFound("Item do checklist");
        var parent = item.Activity!;
        var title = item.Text.Trim();
        if (title.Length < 3) throw new AppException("O item precisa de ao menos 3 caracteres para virar tarefa.");

        var activity = new Activity
        {
            ProjectId = parent.ProjectId,
            SectorId = parent.SectorId,
            Title = title.Length <= 200 ? title : title[..200],
            AssignedVolunteerId = item.AssignedVolunteerId,
            DueDate = item.DueDate,
            Status = ActivityStatus.AFazer,
            Priority = ActivityPriority.Media,
            CreatedAt = DateTime.UtcNow
        };
        _db.Activities.Add(activity);
        // As etiquetas da tarefa de onde o passo saiu vao junto.
        await TagService.ApplyAsync(_db, activity,
            await _db.ActivityTags.Where(x => x.ActivityId == parent.Id).Select(x => x.TagId).ToListAsync());
        _db.ActivityChecklistItems.Remove(item);
        await JoinTeamAsync(activity);
        await _notifications.ActivityAssignedAsync(activity, ActivityPeople.Of(activity));
        await _notifications.ActivityCreatedAsync(activity);
        await _notifications.ActorFollowsAsync(activity.Id);
        await TouchProjectAsync(activity.ProjectId);
        await _db.SaveChangesAsync();

        return await GetAsync(activity.Id);
    }

    public async Task DeleteChecklistItemAsync(Guid itemId)
    {
        var item = await _db.ActivityChecklistItems.Include(i => i.Activity).FirstOrDefaultAsync(i => i.Id == itemId)
                   ?? throw AppException.NotFound("Item do checklist");

        _db.ActivityChecklistItems.Remove(item);
        await TouchProjectAsync(item.Activity!.ProjectId);
        await _db.SaveChangesAsync();
    }

    private async Task<ChecklistItemDto> ChecklistItemAsync(Guid itemId)
    {
        var item = await _db.ActivityChecklistItems.AsNoTracking()
            .Include(i => i.AssignedVolunteer)
            .FirstAsync(i => i.Id == itemId);
        return Mapping.ToDto(item);
    }

    /// <summary>Roda a consulta enxergando tambem as tarefas arquivadas.</summary>
    private async Task<T> WithArchivedAsync<T>(Func<Task<T>> query)
    {
        var before = _db.IncludeArchivedActivities;
        _db.IncludeArchivedActivities = true;
        try
        {
            return await query();
        }
        finally
        {
            _db.IncludeArchivedActivities = before;
        }
    }

    /// <summary>
    /// Erro de quem tenta mexer numa tarefa que nao esta no quadro: a arquivada pede restaurar antes; a que nao existe
    /// (ou e de outro nucleo) e "nao encontrada".
    /// </summary>
    private async Task<AppException> ArchivedOrMissingAsync(Guid id)
    {
        var archived = await WithArchivedAsync(() => _db.Activities.AnyAsync(a => a.Id == id && a.ArchivedAt != null));
        return archived
            ? AppException.Conflict("A tarefa está arquivada: restaure antes de mudar.")
            : AppException.NotFound("Tarefa", feminine: true);
    }

    private async Task<Guid?> MyVolunteerIdAsync()
    {
        if (_db.CurrentUserId is not { } userId) return null;
        return await _db.Users.Where(u => u.Id == userId).Select(u => u.VolunteerId).FirstOrDefaultAsync();
    }

    private async Task EnsureAssigneeExistsAsync(Guid? volunteerId)
    {
        if (volunteerId.HasValue && !await _db.Volunteers.AnyAsync(v => v.Id == volunteerId.Value))
            throw new AppException("O responsável informado não existe.");
    }

    private async Task EnsureProjectExistsAsync(Guid? projectId)
    {
        if (projectId.HasValue && !await _db.Projects.AnyAsync(p => p.Id == projectId.Value))
            throw AppException.NotFound("Projeto");
    }

    /// <summary>Setor de quem cria (o do voluntario vinculado ao acesso), para a tarefa sem projeto.</summary>
    private async Task<Guid?> DefaultSectorAsync()
    {
        var userId = _db.CurrentUserId;
        return userId.HasValue
            ? await _db.Users.Where(u => u.Id == userId.Value && u.VolunteerId != null)
                .Select(u => u.Volunteer!.SectorId).FirstOrDefaultAsync()
            : null;
    }

    /// <summary>Na tarefa de projeto, o responsavel entra na equipe dele.</summary>
    private async Task JoinTeamAsync(Activity activity)
    {
        if (activity.ProjectId is not { } projectId) return;
        foreach (var person in ActivityPeople.Of(activity))
            await ProjectTeam.EnsureMemberAsync(_db, projectId, person);
    }

    private async Task TouchProjectAsync(Guid? projectId)
    {
        if (projectId is null) return;
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId.Value);
        if (project is not null) project.UpdatedAt = DateTime.UtcNow;
    }

    private static void Apply(Activity activity, SaveActivityRequest r)
    {
        activity.Title = r.Title.Trim();
        activity.Description = TextOrNull(r.Description);
        activity.AssignedVolunteerId = r.AssignedVolunteerId;
        activity.Status = r.Status!.Value;
        activity.Priority = r.Priority!.Value;
        activity.DueDate = r.DueDate;
        activity.BlockedReason = BlockedReasonFor(activity.Status, r.BlockedReason);

        if (activity.Status == ActivityStatus.Concluida)
            activity.CompletedAt ??= DateTime.UtcNow;
        else
            activity.CompletedAt = null;
    }

    private static string? TextOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>O motivo do bloqueio so existe enquanto a atividade esta bloqueada.</summary>
    private static string? BlockedReasonFor(ActivityStatus status, string? reason) =>
        status == ActivityStatus.Bloqueada ? TextOrNull(reason) : null;
}
