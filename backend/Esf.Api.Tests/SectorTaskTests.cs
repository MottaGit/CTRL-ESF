using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Setores do nucleo e tarefas de todos os setores: o projeto e opcional (a tarefa so do setor fica no nucleo de quem
/// cria, entra na tela Tarefas, no Inicio e nos avisos, e os anexos dela nao vao para projeto nenhum).
/// </summary>
public class SectorTaskTests
{
    private static ActivityService Activities(EsfDbContext db, ICurrentUser user)
    {
        var notifications = new NotificationService(db, user);
        return new ActivityService(db, notifications, new ActivityCommentService(db, user, notifications), Storage(db));
    }

    private static FileStorageService Storage(EsfDbContext db) => new(db, Options.Create(new StorageOptions()));

    private static SaveActivityRequest Task(string title, Guid? projectId = null, Guid? sector = null) => new()
    {
        Title = title,
        Status = ActivityStatus.AFazer,
        Priority = ActivityPriority.Media,
        ProjectId = projectId,
        SectorId = sector
    };

    /// <summary>Setor do nucleo A com esse nome (criado na hora; o TwoNucleos so tem Projetos).</summary>
    private static async Task<Guid> SectorAsync(TwoNucleos f, string name)
    {
        await using var db = f.Context(f.A.Admin);
        return (await new SectorService(db).CreateAsync(new SaveSectorRequest { Name = name, Color = "blue" })).Id;
    }

    private static IFormFile File(string name)
    {
        var stream = new MemoryStream("conteudo"u8.ToArray());
        return new FormFile(stream, 0, stream.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = "text/plain" };
    }

    private static async Task SetSectorAsync(TwoNucleos f, Guid volunteerId, Guid sectorId)
    {
        await using var db = f.SystemContext();
        (await db.Volunteers.FirstAsync(v => v.Id == volunteerId)).SectorId = sectorId;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task TaskWithoutProjectGetsTheCreatorsSectorAndNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        var communication = await SectorAsync(f, "Comunicação");
        var finances = await SectorAsync(f, "Financeiro");
        await SetSectorAsync(f, f.A.VolunteerId, communication);
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var loose = await activities.CreateAsync(Task("Post do dia do voluntariado"));
        Assert.Null(loose.ProjectId);
        Assert.Null(loose.ProjectName);
        Assert.Equal(("Comunicação", "blue"), (loose.Sector?.Name, loose.Sector?.Color));
        Assert.Equal(f.A.OrganizationId, (await db.Activities.FirstAsync(a => a.Id == loose.Id)).OrganizationId);

        // Setor escolhido vale mais que o de quem cria. A tarefa de projeto fica sem setor, a nao ser que se escolha um.
        var finance = await activities.CreateAsync(Task("Prestação de contas", sector: finances));
        Assert.Equal(finances, finance.Sector?.Id);
        var inProject = await activities.CreateAsync(f.A.ProjectId, Task("Arte da obra"));
        Assert.Null(inProject.Sector);
        Assert.Equal(f.A.ProjectId, inProject.ProjectId);
        Assert.Equal(communication, (await activities.CreateAsync(f.A.ProjectId, Task("Post da obra", sector: communication))).Sector?.Id);

        // Mudar outro campo mantem o setor; mandar vazio tira.
        Assert.Equal(finances, (await activities.UpdateAsync(finance.Id,
            new UpdateActivityRequest { Title = "Prestação de contas do trimestre" })).Sector?.Id);
        var cleared = await activities.UpdateAsync(finance.Id, new UpdateActivityRequest { SectorId = null });
        Assert.Null(cleared.Sector);
        Assert.Null(cleared.ProjectId);

        // Setor de outro nucleo nao vale.
        await Assert.ThrowsAsync<AppException>(() => activities.CreateAsync(Task("Intrusa", sector: f.B.SectorId)));
        await Assert.ThrowsAsync<AppException>(() =>
            activities.UpdateAsync(finance.Id, new UpdateActivityRequest { SectorId = f.B.SectorId }));
    }

    [Fact]
    public async Task ProjectTasksHaveNoSectorByDefault()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var existing = await Activities(db, f.A.Admin).GetAsync(f.A.ActivityId);
        Assert.Null(existing.Sector);
        Assert.Equal(f.A.ProjectId, existing.ProjectId);
    }

    [Fact]
    public async Task LooseTasksShowUpOnTheBoardHomeAndWorkload()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid looseId;
        await using (var db = f.Context(f.A.Admin))
        {
            var loose = Task("Organizar a reunião geral", sector: f.A.SectorId);
            loose.AssignedVolunteerId = f.A.VolunteerId;
            loose.DueDate = Mapping.Today.AddDays(-2);
            looseId = (await Activities(db, f.A.Admin).CreateAsync(loose)).Id;
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var board = await Activities(db, f.A.Admin).ListBoardAsync();
            Assert.Contains(board, a => a.Id == looseId && a.ProjectId is null && a.Sector!.Id == f.A.SectorId);
            Assert.Contains(board, a => a.Id == f.A.ActivityId);

            var home = await new DashboardService(db).GetAsync(f.A.AdminUserId);
            Assert.Contains(home.MyTasks, a => a.Id == looseId);
            // A tarefa do projeto e a solta estao atrasadas.
            Assert.Equal(2, home.Org.LateTasks);

            var load = Assert.Single(await new VolunteerService(db, Storage(db), new NotificationService(db, f.A.Admin), []).LoadAsync(),
                l => l.VolunteerId == f.A.VolunteerId);
            Assert.Equal(2, load.OpenActivities);
        }

        // Nenhuma tarefa solta de A aparece para B.
        await using (var db = f.Context(f.B.Admin))
        {
            Assert.DoesNotContain(await Activities(db, f.B.Admin).ListBoardAsync(), a => a.Id == looseId);
            Assert.Null(await db.Activities.FirstOrDefaultAsync(a => a.Id == looseId));
        }
    }

    [Fact]
    public async Task ChecklistCommentsAndAttachmentsOfALooseTaskStayInItsNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid looseId;
        await using (var db = f.Context(f.A.Admin))
        {
            var notifications = new NotificationService(db, f.A.Admin);
            var activities = Activities(db, f.A.Admin);
            looseId = (await activities.CreateAsync(Task("Contrato com a gráfica", sector: f.A.SectorId))).Id;
            await activities.AddChecklistItemAsync(looseId, new SaveChecklistItemRequest { Text = "Revisar cláusulas" });
            await new ActivityCommentService(db, f.A.Admin, notifications).AddAsync(looseId, new SaveCommentRequest { Text = "Mandei ontem" });
            var file = await new ProjectFileService(db, Storage(db)).UploadToActivityAsync(looseId, File("contrato.txt"), null, f.A.AdminUserId);
            Assert.Null(file.ProjectId);

            var details = await activities.GetDetailsAsync(looseId);
            Assert.Single(details.Checklist);
            Assert.Single(details.Comments);
            Assert.Equal("contrato.txt", Assert.Single(details.Attachments).FileName);
            // O anexo nao entra em projeto nenhum.
            Assert.DoesNotContain(await new ProjectFileService(db, Storage(db)).ListByProjectAsync(f.A.ProjectId),
                x => x.ActivityId == looseId);
        }

        await using (var db = f.Context(f.B.Admin))
        {
            Assert.Empty(await db.ActivityChecklistItems.Where(i => i.ActivityId == looseId).ToListAsync());
            Assert.Empty(await db.ActivityComments.Where(c => c.ActivityId == looseId).ToListAsync());
            Assert.Empty(await db.ProjectFiles.Where(x => x.ActivityId == looseId).ToListAsync());
            await Assert.ThrowsAsync<AppException>(() =>
                new ProjectFileService(db, Storage(db)).UploadToActivityAsync(looseId, File("intruso.txt"), null, f.B.AdminUserId));
        }
    }

    [Fact]
    public async Task MovingATaskBetweenProjectAndSectorTakesTheAttachments()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        var files = new ProjectFileService(db, Storage(db));

        var task = await activities.CreateAsync(Task("Orçamento do material"));
        await files.UploadToActivityAsync(task.Id, File("orcamento.txt"), null, f.A.AdminUserId);

        // Entrou no projeto: o anexo vai para a aba Arquivos dele e o responsavel, para a equipe.
        var moved = await activities.UpdateAsync(task.Id, new UpdateActivityRequest
        {
            ProjectId = f.A.ProjectId, AssignedVolunteerId = f.A.VolunteerWithoutAccessId
        });
        Assert.Equal(f.A.ProjectId, moved.ProjectId);
        Assert.Contains(await files.ListByProjectAsync(f.A.ProjectId), x => x.ActivityId == task.Id);
        Assert.True(await db.ProjectVolunteers.AnyAsync(pv => pv.ProjectId == f.A.ProjectId && pv.VolunteerId == f.A.VolunteerWithoutAccessId));

        // Saiu do projeto: o anexo sai junto.
        await activities.UpdateAsync(task.Id, new UpdateActivityRequest { ProjectId = null });
        Assert.DoesNotContain(await files.ListByProjectAsync(f.A.ProjectId), x => x.ActivityId == task.Id);
        Assert.Single((await activities.GetDetailsAsync(task.Id)).Attachments);

        // Projeto de outro nucleo nao vale.
        await Assert.ThrowsAsync<AppException>(() =>
            activities.UpdateAsync(task.Id, new UpdateActivityRequest { ProjectId = f.B.ProjectId }));
    }

    // Apagar o conteudo usa ExecuteDelete, que o banco em memoria nao tem.
    [PostgresFact]
    public async Task DeletingALooseTaskDeletesItsAttachments()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        var task = await activities.CreateAsync(Task("Planilha de doações"));
        var file = await new ProjectFileService(db, Storage(db)).UploadToActivityAsync(task.Id, File("doacoes.txt"), null, f.A.AdminUserId);
        var storedName = (await db.ProjectFiles.FirstAsync(x => x.Id == file.Id)).StoredName;

        await activities.ArchiveAsync(task.Id);
        await activities.DeleteAsync(task.Id);

        Assert.False(await db.ProjectFiles.AnyAsync(x => x.Id == file.Id));
        Assert.False(await db.StoredFiles.AnyAsync(s => s.StoredName == storedName));
    }

    [Fact]
    public async Task NoticesOfALooseTaskNameTheSector()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var request = Task("Divulgar o mutirão", sector: await SectorAsync(f, "Comunicação"));
        request.AssignedVolunteerId = f.A.VolunteerWithoutAccessId;
        var task = await Activities(db, f.A.Admin).CreateAsync(request);

        var notice = await db.Notifications.SingleAsync(n => n.ActivityId == task.Id);
        Assert.Equal("Comunicação", notice.Context);
        Assert.Null(notice.ProjectId);
    }

    [PostgresFact]
    public async Task SearchFindsLooseTasks()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        await Activities(db, f.A.Admin).CreateAsync(Task("Renovar o domínio do site", sector: f.A.SectorId));

        var found = Assert.Single((await new SearchService(db).SearchAsync("dominio")).Activities);
        Assert.Null(found.ProjectId);
        Assert.Null(found.ProjectName);
        Assert.Equal("Projetos", found.Sector?.Name);
    }

    [Fact]
    public async Task SectorsAreEditableAndDeletingOneLeavesPeopleAndTasksWithoutIt()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid looseId, archivedId;
        await using (var db = f.AuditedContext(f.A.Admin))
        {
            var sectors = new SectorService(db);
            // Nome unico no nucleo, sem diferenca de maiusculas nem de acento; cor desconhecida vira cinza.
            var created = await sectors.CreateAsync(new SaveSectorRequest { Name = "  Captação   de recursos ", Color = "roxo" });
            Assert.Equal(("Captação de recursos", "gray"), (created.Name, created.Color));
            var duplicate = await Assert.ThrowsAsync<AppException>(() =>
                sectors.CreateAsync(new SaveSectorRequest { Name = "PROJETOS" }));
            Assert.Equal("Já existe o setor “Projetos”.", duplicate.Message);

            // "Projetos" tambem se renomeia; a tarefa mostra o nome novo.
            var activities = Activities(db, f.A.Admin);
            looseId = (await activities.CreateAsync(Task("Reunião de obras", sector: f.A.SectorId))).Id;
            archivedId = (await activities.CreateAsync(Task("Reunião antiga", sector: f.A.SectorId))).Id;
            await activities.ArchiveAsync(archivedId);
            var renamed = await sectors.UpdateAsync(f.A.SectorId, new SaveSectorRequest { Name = "Obras", Color = "orange" });
            Assert.Equal((1, 1), (renamed.VolunteersCount, renamed.ActivitiesCount));
            Assert.Equal(("Obras", "orange"), ((await activities.GetAsync(looseId)).Sector?.Name, (await activities.GetAsync(looseId)).Sector?.Color));

            // A outra pessoa nao ve setores do outro nucleo.
            Assert.Equal(new[] { "Captação de recursos", "Obras" }, (await sectors.ListAsync()).Select(s => s.Name));

            await sectors.DeleteAsync(f.A.SectorId);
        }

        await using (var db = f.Context(f.A.Admin))
        {
            Assert.Null((await db.Volunteers.FirstAsync(v => v.Id == f.A.VolunteerId)).SectorId);
            Assert.Null((await db.Activities.FirstAsync(a => a.Id == looseId)).SectorId);
            db.IncludeArchivedActivities = true;
            Assert.Null((await db.Activities.FirstAsync(a => a.Id == archivedId)).SectorId);

            // O historico diz qual setor a tarefa tinha, pelo nome de quando foi excluido.
            var history = await db.AuditEntries.Where(e => e.EntityType == "Setor").Select(e => e.Action).ToListAsync();
            Assert.Contains(AuditAction.Deleted, history);
        }

        // O setor do outro nucleo continua la.
        await using (var db = f.Context(f.B.Admin))
            Assert.Single(await db.Sectors.ToListAsync());
    }
}
