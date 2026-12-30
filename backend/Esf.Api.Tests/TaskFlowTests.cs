using System.Text.Json;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Fluxos da tarefa: arquivar e restaurar, excluir de vez so do arquivo, seguir (tarefa e projeto) e os avisos de
/// quem segue, a rotina de prazos, a linha do tempo, o checklist com pessoa e prazo e o "Seus itens" do Inicio.
/// </summary>
public class TaskFlowTests
{
    private static ActivityService Activities(EsfDbContext db, TestUser user)
    {
        var notifications = new NotificationService(db, user);
        return new ActivityService(db, notifications, new ActivityCommentService(db, user, notifications),
            new FileStorageService(db, Options.Create(new StorageOptions())));
    }

    private static ActivityCommentService Comments(EsfDbContext db, TestUser user) =>
        new(db, user, new NotificationService(db, user));

    /// <summary>Acesso de perfil Usuario no nucleo, ligado ao voluntario "Sem acesso".</summary>
    private static async Task<TestUser> MemberAsync(TwoNucleos f, Nucleo nucleo)
    {
        await using var db = f.SystemContext();
        var user = new User
        {
            OrganizationId = nucleo.OrganizationId, Name = "Membro", Email = $"membro.{Guid.NewGuid():N}@teste.org",
            Role = UserRole.Usuario, VolunteerId = nucleo.VolunteerWithoutAccessId
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new TestUser { Id = user.Id, Name = user.Name, Role = UserRole.Usuario, OrganizationId = nucleo.OrganizationId };
    }

    private static SaveActivityRequest Task(string title, Guid? projectId, Guid? assignee = null) => new()
    {
        Title = title,
        ProjectId = projectId,
        Status = ActivityStatus.AFazer,
        Priority = ActivityPriority.Media,
        AssignedVolunteerId = assignee
    };

    [Fact]
    public async Task ArchivedTaskLeavesTheBoardAndComesBackWithRestore()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var archived = await activities.ArchiveAsync(f.A.ActivityId);
        Assert.NotNull(archived.ArchivedAt);

        // Some do quadro, do Inicio e das contas, mas abre pelo link e aparece em "Arquivadas".
        Assert.DoesNotContain(await activities.ListBoardAsync(), a => a.Id == f.A.ActivityId);
        Assert.False(await db.Activities.AnyAsync(a => a.Id == f.A.ActivityId));
        var home = await new DashboardService(db).GetAsync(f.A.AdminUserId);
        Assert.DoesNotContain(home.MyTasks, a => a.Id == f.A.ActivityId);
        Assert.Equal(0, home.Org.LateTasks);
        Assert.Equal(f.A.ActivityId, Assert.Single(await activities.ListArchivedAsync()).Id);
        Assert.Equal(f.A.ActivityId, (await activities.GetAsync(f.A.ActivityId)).Id);
        Assert.Single((await activities.GetDetailsAsync(f.A.ActivityId)).Checklist);

        // Mexer pede restaurar antes.
        var error = await Assert.ThrowsAsync<AppException>(() => activities.UpdateStatusAsync(f.A.ActivityId, ActivityStatus.Concluida));
        Assert.Equal(409, error.StatusCode);

        var restored = await activities.RestoreAsync(f.A.ActivityId);
        Assert.Null(restored.ArchivedAt);
        Assert.Contains(await activities.ListBoardAsync(), a => a.Id == f.A.ActivityId);
        Assert.Empty(await activities.ListArchivedAsync());
    }

    [Fact]
    public async Task ChangingOneFieldKeepsWhatSomeoneElseDidMeanwhile()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f, f.A);

        // Com a tarefa aberta na tela da administracao, outra pessoa conclui, renomeia, marca uma etiqueta e o
        // responsavel sai da equipe do projeto.
        await using (var db = f.Context(member))
        {
            var others = Activities(db, member);
            var tag = await new TagService(db).CreateAsync(new SaveTagRequest { Name = "Visita", Color = "blue" });
            await others.UpdateStatusAsync(f.A.ActivityId, ActivityStatus.Concluida);
            await others.UpdateAsync(f.A.ActivityId, new UpdateActivityRequest { Title = "Nome novo", AddTagIds = new List<Guid> { tag.Id } });
            db.ProjectVolunteers.RemoveRange(await db.ProjectVolunteers.Where(pv => pv.ProjectId == f.A.ProjectId).ToListAsync());
            await db.SaveChangesAsync();
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var saved = await Activities(db, f.A.Admin)
                .UpdateAsync(f.A.ActivityId, new UpdateActivityRequest { DueDate = Mapping.Today.AddDays(9) });
            Assert.Equal(Mapping.Today.AddDays(9), saved.DueDate);
            Assert.Equal(ActivityStatus.Concluida, saved.Status);
            Assert.NotNull(saved.CompletedAt);
            Assert.Equal("Nome novo", saved.Title);
            Assert.Equal(new[] { "Obra", "Visita" }, saved.Tags.Select(t => t.Name));
            Assert.Equal(f.A.VolunteerId, saved.AssignedVolunteerId);
            Assert.False(await db.ProjectVolunteers.AnyAsync(pv => pv.ProjectId == f.A.ProjectId));
        }
    }

    [Fact]
    public async Task AnEmptyFieldIsClearedAndAnAbsentOneStays()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        // Pelo JSON, como chega da tela: so o que esta escrito conta, mesmo vazio.
        static UpdateActivityRequest Body(string json) =>
            JsonSerializer.Deserialize<UpdateActivityRequest>(json, JsonSerializerOptions.Web)!;

        var described = await activities.UpdateAsync(f.A.ActivityId, Body("""{"description":"  Levar trena  "}"""));
        Assert.Equal("Levar trena", described.Description);
        Assert.NotNull(described.DueDate);

        var cleared = await activities.UpdateAsync(f.A.ActivityId, Body("""{"dueDate":null,"assignedVolunteerId":null}"""));
        Assert.Null(cleared.DueDate);
        Assert.Null(cleared.AssignedVolunteerId);
        Assert.Equal("Levar trena", cleared.Description);
        Assert.Equal(f.A.ProjectId, cleared.ProjectId);

        // Titulo e prioridade nao ficam vazios.
        await Assert.ThrowsAsync<AppException>(() => activities.UpdateAsync(f.A.ActivityId, Body("""{"title":null}""")));
        await Assert.ThrowsAsync<AppException>(() => activities.UpdateAsync(f.A.ActivityId, Body("""{"title":"    "}""")));
        await Assert.ThrowsAsync<AppException>(() => activities.UpdateAsync(f.A.ActivityId, Body("""{"priority":null}""")));
    }

    [Fact]
    public async Task OnlyAnArchivedTaskIsDeletedForGood()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var error = await Assert.ThrowsAsync<AppException>(() => activities.DeleteAsync(f.A.ActivityId));
        Assert.Equal(409, error.StatusCode);

        await activities.ArchiveAsync(f.A.ActivityId);
        await activities.DeleteAsync(f.A.ActivityId);

        db.IncludeArchivedActivities = true;
        Assert.False(await db.Activities.AnyAsync(a => a.Id == f.A.ActivityId));
    }

    [Fact]
    public async Task ArchivedTaskOfAnotherNucleoIsNotFound()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var dbB = f.Context(f.B.Admin))
            await Activities(dbB, f.B.Admin).ArchiveAsync(f.B.ActivityId);

        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        Assert.Empty(await activities.ListArchivedAsync());
        var error = await Assert.ThrowsAsync<AppException>(() => activities.GetAsync(f.B.ActivityId));
        Assert.Equal(404, error.StatusCode);
        error = await Assert.ThrowsAsync<AppException>(() => activities.RestoreAsync(f.B.ActivityId));
        Assert.Equal(404, error.StatusCode);
    }

    [Fact]
    public async Task WhoCreatesIsRecordedAndFollowsTheTask()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);

        var task = await Activities(db, f.A.Admin).CreateAsync(Task("Comprar tijolos", f.A.ProjectId));

        Assert.Equal(f.A.AdminUserId, (await db.Activities.SingleAsync(a => a.Id == task.Id)).CreatedByUserId);
        var details = await Activities(db, f.A.Admin).GetDetailsAsync(task.Id);
        Assert.Equal("Voluntario a", details.CreatedByName);
        Assert.True(details.Following);
        Assert.True(details.CanFollow);
    }

    [Fact]
    public async Task ProjectFollowersHearAboutNewTasksAndTheirConclusion()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f, f.A);
        await using (var memberDb = f.Context(member))
            Assert.True((await new FollowService(memberDb, member).SetProjectAsync(f.A.ProjectId, true)).Following);

        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        var task = await activities.CreateAsync(Task("Pintar a fachada", f.A.ProjectId));
        await activities.UpdateStatusAsync(task.Id, ActivityStatus.EmAndamento);
        await activities.UpdateStatusAsync(task.Id, ActivityStatus.Concluida);

        var notices = await db.Notifications
            .Where(n => n.VolunteerId == f.A.VolunteerWithoutAccessId && n.ActivityId == task.Id)
            .Select(n => n.Type)
            .ToListAsync();
        Assert.Equal(new[] { NotificationType.ActivityCompleted, NotificationType.ActivityCreated }.OrderBy(t => t),
            notices.OrderBy(t => t));
        // Quem age nao recebe aviso do que fez.
        Assert.False(await db.Notifications.AnyAsync(n => n.VolunteerId == f.A.VolunteerId && n.ActivityId == task.Id));
    }

    [Fact]
    public async Task TaskFollowersHearAboutCommentsAndCanStop()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f, f.A);
        Guid taskId;
        await using (var adminDb = f.Context(f.A.Admin))
            taskId = (await Activities(adminDb, f.A.Admin).CreateAsync(Task("Orçar telhas", null))).Id;

        await using (var memberDb = f.Context(member))
        {
            await new FollowService(memberDb, member).SetActivityAsync(taskId, true);
            Assert.True((await Activities(memberDb, member).GetDetailsAsync(taskId)).Following);
        }

        await using (var adminDb = f.Context(f.A.Admin))
            await Comments(adminDb, f.A.Admin).AddAsync(taskId, new SaveCommentRequest { Text = "Pedi três orçamentos." });

        await using var db = f.Context(member);
        Assert.True(await db.Notifications.AnyAsync(n => n.VolunteerId == f.A.VolunteerWithoutAccessId
                                                         && n.Type == NotificationType.ActivityCommented));

        // Quem comenta passa a seguir; deixar de seguir para os avisos.
        await new FollowService(db, member).SetActivityAsync(taskId, false);
        await Comments(db, member).AddAsync(taskId, new SaveCommentRequest { Text = "Ok!" });
        Assert.True(await db.ActivityFollowers.AnyAsync(x => x.ActivityId == taskId && x.VolunteerId == f.A.VolunteerWithoutAccessId));
        Assert.True(await db.Notifications.AnyAsync(n => n.VolunteerId == f.A.VolunteerId
                                                         && n.Type == NotificationType.ActivityCommented));
    }

    [Fact]
    public async Task ResponsibleForTheProjectFollowsIt()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        await new NotificationService(db, f.A.Admin).ProjectOwnerAsync(f.A.VolunteerWithoutAccessId, f.A.ProjectId, "Projeto a");
        await db.SaveChangesAsync();

        Assert.True(await db.ProjectFollowers.AnyAsync(x => x.ProjectId == f.A.ProjectId && x.VolunteerId == f.A.VolunteerWithoutAccessId));
    }

    [Fact]
    public async Task RoutineCreatesDueAndOverdueNoticesOnceInEachNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        var today = Mapping.Today;
        await using (var db = f.Context(f.A.Admin))
        {
            db.Activities.Add(new Activity
            {
                ProjectId = f.A.ProjectId, Title = "Entregar relatório", Status = ActivityStatus.EmAndamento,
                Priority = ActivityPriority.Media, AssignedVolunteerId = f.A.VolunteerWithoutAccessId, DueDate = today
            });
            // Atrasada ha muito tempo: de antes do aviso, nao gera aviso novo.
            db.Activities.Add(new Activity
            {
                ProjectId = f.A.ProjectId, Title = "Tarefa esquecida", Status = ActivityStatus.AFazer,
                Priority = ActivityPriority.Media, AssignedVolunteerId = f.A.VolunteerWithoutAccessId, DueDate = today.AddDays(-20)
            });
            await db.SaveChangesAsync();
        }

        await using (var system = f.SystemContext())
        {
            var created = await new NotificationService(system, TestUser.Anonymous).GenerateRemindersAsync(today);
            // A: atrasada (responsavel e quem segue o projeto, a mesma pessoa) + vence hoje; B: atrasada.
            Assert.Equal(3, created);
            Assert.Equal(0, await new NotificationService(system, TestUser.Anonymous).GenerateRemindersAsync(today));
        }

        await using var dbA = f.Context(f.A.Admin);
        var late = await dbA.Notifications.SingleAsync(n => n.Type == NotificationType.ActivityOverdue);
        Assert.Equal(f.A.ActivityId, late.ActivityId);
        Assert.Equal(f.A.VolunteerId, late.VolunteerId);
        Assert.Single(await dbA.Notifications.Where(n => n.Type == NotificationType.ActivityDueToday).ToListAsync());

        // Concluida, o aviso de atrasada some do sininho (a lista usa ExecuteDelete, que o banco em memoria nao roda).
        var before = (await new NotificationService(dbA, f.A.Admin).GetUnreadAsync()).Count;
        await Activities(dbA, f.A.Admin).UpdateStatusAsync(f.A.ActivityId, ActivityStatus.Concluida);
        Assert.Equal(before - 1, (await new NotificationService(dbA, f.A.Admin).GetUnreadAsync()).Count);
    }

    [Fact]
    public async Task TimelineShowsTheChangesOfTheTaskWithoutComments()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.AuditedContext(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var task = await activities.CreateAsync(Task("Levantar medidas", f.A.ProjectId));
        await activities.UpdateStatusAsync(task.Id, ActivityStatus.EmAndamento);
        var item = await activities.AddChecklistItemAsync(task.Id, new SaveChecklistItemRequest { Text = "Trena" });
        await activities.PlanChecklistItemAsync(item.Id, new PlanChecklistItemRequest
        {
            AssignedVolunteerId = f.A.VolunteerWithoutAccessId, DueDate = Mapping.Today.AddDays(2)
        });
        await Comments(db, f.A.Admin).AddAsync(task.Id, new SaveCommentRequest { Text = "Começando amanhã." });
        await activities.ArchiveAsync(task.Id);

        var history = await activities.HistoryAsync(task.Id);
        Assert.Equal(new[] { "Tarefa", "Tarefa", "Checklist", "Checklist", "Tarefa" }, history.Select(h => h.EntityType));
        Assert.Contains(history[1].Changes, c => c.Field == "Status");
        Assert.Contains(history[3].Changes, c => c.Field == "Responsável" && c.After == "Sem acesso a");
        Assert.Contains(history[4].Changes, c => c.Field == "Arquivada");
    }

    [Fact]
    public async Task ChecklistStepWithPersonAndDueShowsInTheirHome()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f, f.A);
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var item = await activities.AddChecklistItemAsync(f.A.ActivityId, new SaveChecklistItemRequest
        {
            Text = "Comprar cimento", AssignedVolunteerId = f.A.VolunteerWithoutAccessId, DueDate = Mapping.Today.AddDays(1)
        });
        Assert.Equal("Sem acesso a", item.AssignedVolunteerName);
        Assert.True(await db.Notifications.AnyAsync(n => n.VolunteerId == f.A.VolunteerWithoutAccessId
                                                         && n.Type == NotificationType.ChecklistItemAssigned));

        await using var memberDb = f.Context(member);
        var home = await new DashboardService(memberDb).GetAsync(member.Id);
        var mine = Assert.Single(home.MyChecklistItems);
        Assert.Equal(item.Id, mine.Id);
        Assert.Equal("Tarefa a", mine.ActivityTitle);

        // Feito, sai do Inicio.
        await activities.UpdateChecklistItemAsync(item.Id, new UpdateChecklistItemRequest { Done = true });
        Assert.Empty((await new DashboardService(memberDb).GetAsync(member.Id)).MyChecklistItems);
    }

    [Fact]
    public async Task ChecklistIsReorderedAndAStepBecomesATask()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        var first = (await activities.GetDetailsAsync(f.A.ActivityId)).Checklist.Single();
        var second = await activities.AddChecklistItemAsync(f.A.ActivityId, new SaveChecklistItemRequest { Text = "Segundo passo" });

        var ordered = await activities.ReorderChecklistAsync(f.A.ActivityId,
            new ReorderChecklistRequest { ItemIds = new List<Guid> { second.Id, first.Id } });
        Assert.Equal(new[] { second.Id, first.Id }, ordered.Select(i => i.Id));

        // A lista precisa ter todos os itens.
        var error = await Assert.ThrowsAsync<AppException>(() => activities.ReorderChecklistAsync(f.A.ActivityId,
            new ReorderChecklistRequest { ItemIds = new List<Guid> { second.Id } }));
        Assert.Equal(409, error.StatusCode);

        await activities.PlanChecklistItemAsync(second.Id, new PlanChecklistItemRequest
        {
            AssignedVolunteerId = f.A.VolunteerWithoutAccessId, DueDate = Mapping.Today.AddDays(5)
        });
        var task = await activities.ConvertChecklistItemAsync(second.Id);
        Assert.Equal("Segundo passo", task.Title);
        Assert.Equal(f.A.ProjectId, task.ProjectId);
        Assert.Equal(f.A.VolunteerWithoutAccessId, task.AssignedVolunteerId);
        Assert.Equal(Mapping.Today.AddDays(5), task.DueDate);
        Assert.Equal(ActivityStatus.AFazer, task.Status);
        Assert.Equal(first.Id, Assert.Single((await activities.GetDetailsAsync(f.A.ActivityId)).Checklist).Id);
    }

    [Fact]
    public async Task BoardOfAProjectBringsAllItsTasksEvenIfPaused()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var db = f.Context(f.A.Admin))
        {
            var project = await db.Projects.SingleAsync(p => p.Id == f.A.ProjectId);
            project.Status = ProjectStatus.Pausado;
            var activity = await db.Activities.SingleAsync(a => a.Id == f.A.ActivityId);
            activity.Status = ActivityStatus.Concluida;
            activity.CompletedAt = DateTime.UtcNow.AddDays(-90);
            await db.SaveChangesAsync();
        }

        await using var context = f.Context(f.A.Admin);
        var activities = Activities(context, f.A.Admin);
        Assert.DoesNotContain(await activities.ListBoardAsync(), a => a.Id == f.A.ActivityId);
        Assert.Equal(f.A.ActivityId, Assert.Single(await activities.ListBoardAsync(f.A.ProjectId)).Id);

        var error = await Assert.ThrowsAsync<AppException>(() => activities.ListBoardAsync(f.B.ProjectId));
        Assert.Equal(404, error.StatusCode);
    }
}
