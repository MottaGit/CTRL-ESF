using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Avisos do sininho. Os de acao (atribuicao, bloqueio, conclusao, reabertura, equipe, responsavel, comentario) sao
/// registrados pelos outros servicos junto com a propria acao, no mesmo SaveChanges, para quem esta na tarefa e quem a
/// segue; ninguem recebe aviso do que ele mesmo fez. Os lembretes de prazo ("vence amanha", "vence hoje") e o aviso
/// de atrasada vem da rotina de hora em hora (ReminderRoutine); os de prazo tambem nascem quando a pessoa consulta os
/// avisos, para nao esperar a rotina. Cada um tem uma chave e nasce uma vez so.
/// </summary>
public class NotificationService
{
    /// <summary>Avisos ja lidos somem depois disso.</summary>
    private const int ReadRetentionDays = 30;

    /// <summary>Nao lidos ficam um pouco mais, para quem passou um tempo sem entrar nao perder nada.</summary>
    private const int UnreadRetentionDays = 60;

    /// <summary>Tamanho da lista: os nao lidos aparecem todos (ate MaxUnreadListed) e os lidos completam ate aqui.</summary>
    private const int ListSize = 15;

    private const int MaxUnreadListed = 50;

    /// <summary>Avisos de prazo: somem da lista quando a tarefa e concluida, arquivada ou excluida.</summary>
    private static readonly NotificationType[] DueTypes =
        { NotificationType.ActivityDueTomorrow, NotificationType.ActivityDueToday, NotificationType.ActivityOverdue };

    /// <summary>
    /// O aviso de atrasada nasce no dia seguinte ao prazo; se a rotina ficou parada, ainda nasce ate este numero de
    /// dias depois. Tarefas atrasadas ha mais tempo (de antes de existir o aviso) nao geram aviso novo.
    /// </summary>
    public const int LateWindowDays = 3;

    private readonly EsfDbContext _db;
    private readonly ICurrentUser _currentUser;
    private Actor? _actor;

    public NotificationService(EsfDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    /// <summary>Quem esta fazendo a acao: nome exibido e voluntario vinculado (para nao avisar a si mesmo).</summary>
    private record Actor(Guid? UserId, Guid? VolunteerId, string Name);

    // ---------- registro (chamado pelos outros servicos, antes do SaveChanges deles) ----------

    /// <summary>Avisa quem acabou de entrar na tarefa (o responsavel).</summary>
    public async Task ActivityAssignedAsync(Activity activity, IReadOnlyCollection<Guid> volunteerIds)
    {
        if (volunteerIds.Count == 0) return;
        var actor = await GetActorAsync();
        var message = $"{actor.Name} atribuiu a você \"{activity.Title}\"";
        var context = await ContextOfAsync(activity);
        foreach (var volunteerId in volunteerIds)
            await AddAsync(volunteerId, NotificationType.ActivityAssigned, message, activity.ProjectId, activity.Id, context);
    }

    /// <summary>
    /// Avisa quem esta na tarefa (o responsavel) e quem segue a tarefa ou o projeto dela
    /// quando outra pessoa bloqueia, conclui ou reabre a tarefa.
    /// </summary>
    public async Task ActivityStatusChangedAsync(Activity activity, ActivityStatus previous)
    {
        if (activity.Status == previous) return;
        // Entre "nao iniciada", "em andamento" e o desbloqueio, nao ha aviso; so ao reabrir uma concluida.
        if (activity.Status is ActivityStatus.AFazer or ActivityStatus.EmAndamento && previous != ActivityStatus.Concluida)
            return;

        var followers = await Following.OfActivityAsync(_db, activity, withProject: true);
        var people = ActivityPeople.Of(activity)
            .Concat(followers)
            .Distinct()
            .ToList();
        if (people.Count == 0) return;
        var actor = await GetActorAsync();

        NotificationType type;
        string message;
        switch (activity.Status)
        {
            case ActivityStatus.Bloqueada:
                type = NotificationType.ActivityBlocked;
                message = $"{actor.Name} bloqueou \"{activity.Title}\"" +
                          (string.IsNullOrWhiteSpace(activity.BlockedReason) ? "" : $": {activity.BlockedReason}");
                break;
            case ActivityStatus.Concluida:
                type = NotificationType.ActivityCompleted;
                message = $"{actor.Name} concluiu \"{activity.Title}\"";
                break;
            default:
                type = NotificationType.ActivityReopened;
                message = $"{actor.Name} reabriu \"{activity.Title}\"";
                break;
        }

        var context = await ContextOfAsync(activity);
        foreach (var volunteerId in people)
            await AddAsync(volunteerId, type, message, activity.ProjectId, activity.Id, context);
    }

    /// <summary>
    /// Comentario numa atividade: avisa quem foi mencionado e (num comentario novo) quem esta na tarefa e quem a segue,
    /// se nao foi mencionado. Ninguem e avisado do proprio comentario.
    /// </summary>
    public async Task CommentedAsync(Activity activity, string text, IReadOnlyCollection<Guid> mentioned, bool notifyAssignee)
    {
        var actor = await GetActorAsync();
        var snippet = text.Length <= 90 ? text : text[..89] + "…";
        var context = await ContextOfAsync(activity);

        foreach (var volunteerId in mentioned)
            await AddAsync(volunteerId, NotificationType.CommentMention,
                $"{actor.Name} mencionou você em \"{activity.Title}\": {snippet}", activity.ProjectId, activity.Id, context);

        if (!notifyAssignee) return;
        // Quem segue so o projeto nao recebe cada comentario (seria demais); quem segue a tarefa, sim.
        var followers = await Following.OfActivityAsync(_db, activity, withProject: false);
        foreach (var volunteerId in ActivityPeople.Of(activity).Concat(followers).Distinct().Where(id => !mentioned.Contains(id)))
            await AddAsync(volunteerId, NotificationType.ActivityCommented,
                $"{actor.Name} comentou em \"{activity.Title}\": {snippet}", activity.ProjectId, activity.Id, context);
    }

    public async Task AddedToTeamAsync(Guid volunteerId, Guid projectId)
    {
        var actor = await GetActorAsync();
        await AddAsync(volunteerId, NotificationType.AddedToTeam,
            $"{actor.Name} adicionou você à equipe de \"{await ProjectNameAsync(projectId)}\"", projectId, null, null);
    }

    /// <summary>Tarefa nova num projeto: avisa quem segue o projeto (menos quem ja recebeu o aviso de atribuicao).</summary>
    public async Task ActivityCreatedAsync(Activity activity)
    {
        if (activity.ProjectId is not { } projectId) return;
        var people = ActivityPeople.Of(activity);
        var followers = (await Following.OfProjectAsync(_db, projectId)).Where(id => !people.Contains(id)).ToList();
        if (followers.Count == 0) return;

        var actor = await GetActorAsync();
        var context = await ContextOfAsync(activity);
        foreach (var volunteerId in followers)
            await AddAsync(volunteerId, NotificationType.ActivityCreated, $"{actor.Name} criou \"{activity.Title}\"",
                projectId, activity.Id, context);
    }

    /// <summary>Alguem passou um item do checklist para a pessoa.</summary>
    public async Task ChecklistItemAssignedAsync(Activity activity, string itemText, Guid volunteerId)
    {
        var actor = await GetActorAsync();
        var item = itemText.Length <= 80 ? itemText : itemText[..79] + "…";
        await AddAsync(volunteerId, NotificationType.ChecklistItemAssigned,
            $"{actor.Name} passou para você \"{item}\" em \"{activity.Title}\"", activity.ProjectId, activity.Id,
            await ContextOfAsync(activity));
    }

    /// <summary>Itens passados de uma vez: um aviso por pessoa, mesmo que ela tenha recebido varios.</summary>
    public async Task ChecklistItemsAssignedAsync(Activity activity, IReadOnlyCollection<ActivityChecklistItem> items)
    {
        foreach (var person in items.Where(i => i.AssignedVolunteerId.HasValue).GroupBy(i => i.AssignedVolunteerId!.Value))
        {
            if (person.Count() == 1)
            {
                await ChecklistItemAssignedAsync(activity, person.First().Text, person.Key);
                continue;
            }
            var actor = await GetActorAsync();
            await AddAsync(person.Key, NotificationType.ChecklistItemAssigned,
                $"{actor.Name} passou para você {person.Count()} itens em \"{activity.Title}\"", activity.ProjectId, activity.Id,
                await ContextOfAsync(activity));
        }
    }

    /// <summary>Quem esta logado passa a seguir a tarefa (quem cria ou comenta); grava no proximo SaveChanges.</summary>
    public async Task ActorFollowsAsync(Guid activityId)
    {
        var actor = await GetActorAsync();
        if (actor.VolunteerId is { } volunteerId) await Following.FollowActivityAsync(_db, activityId, volunteerId);
    }

    /// <summary>O responsavel pelo projeto passa a segui-lo (recebe os avisos das tarefas dele) e e avisado.</summary>
    public async Task ProjectOwnerAsync(Guid volunteerId, Guid projectId, string projectName)
    {
        await Following.FollowProjectAsync(_db, projectId, volunteerId);
        var actor = await GetActorAsync();
        await AddAsync(volunteerId, NotificationType.ProjectOwner,
            $"{actor.Name} definiu você como responsável por \"{projectName}\"", projectId, null, null);
    }

    // ---------- consulta (sininho) ----------

    public async Task<UnreadNotificationsDto> GetUnreadAsync()
    {
        var volunteerId = await MyVolunteerIdAsync();
        if (!volunteerId.HasValue) return new UnreadNotificationsDto(false, 0);

        await EnsureDueRemindersAsync(volunteerId.Value);
        return new UnreadNotificationsDto(true, await Visible(volunteerId.Value).CountAsync(n => n.ReadAt == null));
    }

    /// <summary>
    /// Apaga os avisos vencidos de todo mundo, inclusive de quem nunca abre o sininho (a politica de privacidade diz ate
    /// 60 dias). Na rotina de hora em hora; ListAsync faz o mesmo para quem abriu, sem esperar por ela.
    /// </summary>
    public static async Task<int> DeleteExpiredAsync(EsfDbContext db, DateTime now)
    {
        var readCutoff = now.AddDays(-ReadRetentionDays);
        var unreadCutoff = now.AddDays(-UnreadRetentionDays);
        var expired = await db.Notifications
            .Where(n => n.CreatedAt < unreadCutoff || (n.ReadAt != null && n.CreatedAt < readCutoff))
            .ToListAsync();
        db.Notifications.RemoveRange(expired);
        await db.SaveChangesAsync();
        return expired.Count;
    }

    public async Task<NotificationsDto> ListAsync()
    {
        var volunteerId = await MyVolunteerIdAsync();
        if (!volunteerId.HasValue) return new NotificationsDto(false, 0, new List<NotificationDto>());

        var readCutoff = DateTime.UtcNow.AddDays(-ReadRetentionDays);
        var unreadCutoff = DateTime.UtcNow.AddDays(-UnreadRetentionDays);
        await _db.Notifications
            .Where(n => n.VolunteerId == volunteerId.Value
                        && (n.CreatedAt < unreadCutoff || (n.ReadAt != null && n.CreatedAt < readCutoff)))
            .ExecuteDeleteAsync();
        await EnsureDueRemindersAsync(volunteerId.Value);

        // Nenhum nao lido fica de fora; os lidos so completam a lista.
        var unreadItems = await ToDtos(Visible(volunteerId.Value).Where(n => n.ReadAt == null), MaxUnreadListed);
        var readItems = unreadItems.Count < ListSize
            ? await ToDtos(Visible(volunteerId.Value).Where(n => n.ReadAt != null), ListSize - unreadItems.Count)
            : new List<NotificationDto>();
        var unread = await Visible(volunteerId.Value).CountAsync(n => n.ReadAt == null);

        var items = unreadItems.Concat(readItems).OrderByDescending(n => n.CreatedAt).ToList();
        return new NotificationsDto(true, unread, items);
    }

    private static Task<List<NotificationDto>> ToDtos(IQueryable<Notification> query, int take) =>
        query
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Message, n.Context, n.ProjectId, n.ActivityId, n.CreatedAt,
                n.ReadAt != null))
            .ToListAsync();

    public async Task MarkReadAsync(Guid id)
    {
        var volunteerId = await MyVolunteerIdAsync();
        await _db.Notifications
            .Where(n => n.Id == id && n.VolunteerId == volunteerId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow));
    }

    public async Task MarkAllReadAsync()
    {
        var volunteerId = await MyVolunteerIdAsync();
        await _db.Notifications
            .Where(n => n.VolunteerId == volunteerId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow));
    }

    // ---------- internos ----------

    /// <summary>Lembrete de prazo so aparece enquanto a atividade existe e continua em aberto.</summary>
    private IQueryable<Notification> Visible(Guid volunteerId) =>
        _db.Notifications.AsNoTracking().Where(n => n.VolunteerId == volunteerId
            && (!DueTypes.Contains(n.Type) || (n.Activity != null && n.Activity.Status != ActivityStatus.Concluida)));

    /// <summary>Tarefa com prazo, como os lembretes precisam (sem carregar a tarefa inteira).</summary>
    private record DueActivity(Guid Id, string Title, DateOnly DueDate, Guid? ProjectId, string? ProjectName,
        string? SectorName, Guid? AssignedVolunteerId);

    private static IQueryable<DueActivity> DueQuery(IQueryable<Activity> activities, DateOnly from, DateOnly to) =>
        activities
            .AsNoTracking()
            .Current()
            .Where(a => a.Status != ActivityStatus.Concluida && a.DueDate != null && a.DueDate >= from && a.DueDate <= to)
            .Select(a => new DueActivity(a.Id, a.Title, a.DueDate!.Value, a.ProjectId,
                a.Project != null ? a.Project.Name : null,
                a.Sector != null ? a.Sector.Name : null, a.AssignedVolunteerId));

    private static string DueKey(DueActivity activity, DateOnly today) => activity.DueDate < today
        ? $"late:{activity.Id:N}:{activity.DueDate:yyyy-MM-dd}"
        : $"due:{activity.Id:N}:{activity.DueDate:yyyy-MM-dd}:{(activity.DueDate == today ? "hoje" : "amanha")}";

    /// <summary>Lembrete (vence hoje ou amanha) ou aviso de atrasada, pronto para gravar.</summary>
    private static Notification DueNotification(DueActivity activity, DateOnly today, Guid volunteerId)
    {
        var late = activity.DueDate < today;
        var isToday = activity.DueDate == today;
        var message = late
            ? $"\"{activity.Title}\" passou do prazo ({activity.DueDate:dd/MM})"
            : $"\"{activity.Title}\" vence {(isToday ? "hoje" : "amanhã")}";

        return new Notification
        {
            VolunteerId = volunteerId,
            Type = late ? NotificationType.ActivityOverdue
                : isToday ? NotificationType.ActivityDueToday : NotificationType.ActivityDueTomorrow,
            Message = Truncate(message, 400),
            Context = (activity.ProjectName ?? activity.SectorName) is { } context ? Truncate(context, 200) : null,
            ProjectId = activity.ProjectId,
            ActivityId = activity.Id,
            Key = DueKey(activity, today),
            CreatedAt = DateTime.UtcNow
        };
    }

    private static IEnumerable<Guid> PeopleOf(DueActivity activity) =>
        activity.AssignedVolunteerId is { } id ? new[] { id } : Array.Empty<Guid>();

    /// <summary>Gera (uma vez so) os lembretes das atividades da pessoa que vencem hoje ou amanha.</summary>
    private async Task EnsureDueRemindersAsync(Guid volunteerId)
    {
        var today = Mapping.Today;
        var due = await DueQuery(_db.Activities.Involving(volunteerId), today, today.AddDays(1)).ToListAsync();
        if (due.Count == 0) return;

        var keys = due.Select(a => DueKey(a, today)).ToList();
        var existing = await _db.Notifications
            .Where(n => n.VolunteerId == volunteerId && n.Key != null && keys.Contains(n.Key))
            .Select(n => n.Key!)
            .ToListAsync();

        foreach (var activity in due.Where(a => !existing.Contains(DueKey(a, today))))
            _db.Notifications.Add(DueNotification(activity, today, volunteerId));

        await SaveRemindersAsync();
    }

    /// <summary>
    /// Rotina de hora em hora (ReminderRoutine), num contexto com AllOrganizations: em todos os nucleos, os lembretes de
    /// "vence amanha" e "vence hoje" para quem esta na tarefa e, do dia seguinte ao prazo ate LateWindowDays depois, o
    /// aviso de atrasada para quem esta na tarefa e quem segue a tarefa ou o projeto dela. Devolve quantos avisos nasceram.
    /// </summary>
    public async Task<int> GenerateRemindersAsync(DateOnly today)
    {
        var due = await DueQuery(_db.Activities, today.AddDays(-LateWindowDays), today.AddDays(1)).ToListAsync();
        if (due.Count == 0) return 0;

        // Seguidores das atrasadas (da tarefa e do projeto), de uma vez.
        var late = due.Where(a => a.DueDate < today).ToList();
        var lateIds = late.Select(a => a.Id).ToList();
        var lateProjects = late.Where(a => a.ProjectId.HasValue).Select(a => a.ProjectId!.Value).Distinct().ToList();
        var taskFollowers = await _db.ActivityFollowers.AsNoTracking()
            .Where(f => lateIds.Contains(f.ActivityId))
            .Select(f => new { f.ActivityId, f.VolunteerId })
            .ToListAsync();
        var projectFollowers = await _db.ProjectFollowers.AsNoTracking()
            .Where(f => lateProjects.Contains(f.ProjectId))
            .Select(f => new { f.ProjectId, f.VolunteerId })
            .ToListAsync();

        var wanted = due.SelectMany(activity =>
        {
            var people = PeopleOf(activity);
            if (activity.DueDate < today)
                people = people
                    .Concat(taskFollowers.Where(f => f.ActivityId == activity.Id).Select(f => f.VolunteerId))
                    .Concat(projectFollowers.Where(f => f.ProjectId == activity.ProjectId).Select(f => f.VolunteerId))
                    .Distinct();
            return people.Select(volunteerId => (Activity: activity, VolunteerId: volunteerId));
        }).ToList();
        if (wanted.Count == 0) return 0;

        var keys = due.Select(a => DueKey(a, today)).Distinct().ToList();
        var existing = (await _db.Notifications.AsNoTracking()
                .Where(n => n.Key != null && keys.Contains(n.Key))
                .Select(n => new { n.VolunteerId, n.Key })
                .ToListAsync())
            .Select(n => (n.VolunteerId, n.Key!))
            .ToHashSet();

        var created = 0;
        foreach (var (activity, volunteerId) in wanted)
        {
            if (existing.Contains((volunteerId, DueKey(activity, today)))) continue;
            _db.Notifications.Add(DueNotification(activity, today, volunteerId));
            created++;
        }

        if (created > 0) await SaveRemindersAsync();
        return created;
    }

    private async Task SaveRemindersAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Duas consultas ao mesmo tempo (o sininho e a lista, ou a rotina) tentaram criar o mesmo lembrete: o indice
            // unico segura a duplicata e o que ja foi gravado vale.
            _db.ChangeTracker.Clear();
        }
    }

    private async Task AddAsync(Guid recipientVolunteerId, NotificationType type, string message, Guid? projectId,
        Guid? activityId, string? context)
    {
        var actor = await GetActorAsync();
        if (actor.VolunteerId == recipientVolunteerId) return;

        _db.Notifications.Add(new Notification
        {
            VolunteerId = recipientVolunteerId,
            Type = type,
            Message = Truncate(message, 400),
            Context = context is null ? null : Truncate(context, 200),
            ProjectId = projectId,
            ActivityId = activityId,
            ActorUserId = actor.UserId,
            CreatedAt = DateTime.UtcNow
        });
    }

    private async Task<Actor> GetActorAsync()
    {
        if (_actor is not null) return _actor;

        var userId = _currentUser.Id;
        var user = userId.HasValue
            ? await _db.Users.AsNoTracking().Include(u => u.Volunteer).FirstOrDefaultAsync(u => u.Id == userId.Value)
            : null;

        // Nome curto, como no topo da tela: so o primeiro nome (a conta de servico vai com o nome inteiro e o "(IA)").
        var fullName = Mapping.PersonName(user) ?? "Alguém";
        var name = user is { IsServiceAccount: true }
            ? fullName
            : fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Alguém";
        return _actor = new Actor(user?.Id, user?.VolunteerId, name);
    }

    private async Task<Guid?> MyVolunteerIdAsync()
    {
        var userId = _currentUser.RequireId();
        return await _db.Users.Where(u => u.Id == userId).Select(u => u.VolunteerId).FirstOrDefaultAsync();
    }

    /// <summary>Linha de apoio do aviso: o nome do projeto ou, na tarefa sem projeto, o setor.</summary>
    private async Task<string?> ContextOfAsync(Activity activity)
    {
        if (activity.ProjectId is not { } projectId)
            return activity.SectorId is { } sectorId
                ? _db.Sectors.Local.FirstOrDefault(s => s.Id == sectorId)?.Name
                  ?? await _db.Sectors.Where(s => s.Id == sectorId).Select(s => s.Name).FirstOrDefaultAsync()
                : null;
        return await ProjectNameAsync(projectId);
    }

    private async Task<string?> ProjectNameAsync(Guid projectId) =>
        _db.Projects.Local.FirstOrDefault(p => p.Id == projectId)?.Name
        ?? await _db.Projects.Where(p => p.Id == projectId).Select(p => p.Name).FirstOrDefaultAsync();

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";

}
