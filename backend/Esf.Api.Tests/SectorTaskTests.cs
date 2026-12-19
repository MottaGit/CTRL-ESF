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
/// Tarefas de todos os setores: a tarefa tem setor e o projeto e opcional (a tarefa so do setor fica no nucleo de quem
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

    private static SaveActivityRequest Task(string title, Guid? projectId = null, VolunteerSector? sector = null) => new()
    {
        Title = title,
        Status = ActivityStatus.AFazer,
        Priority = ActivityPriority.Media,
        ProjectId = projectId,
        Sector = sector
    };

    private static IFormFile File(string name)
    {
        var stream = new MemoryStream("conteudo"u8.ToArray());
        return new FormFile(stream, 0, stream.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = "text/plain" };
    }

    private static async Task SetSectorAsync(TwoNucleos f, Guid volunteerId, VolunteerSector sector)
    {
        await using var db = f.SystemContext();
        (await db.Volunteers.FirstAsync(v => v.Id == volunteerId)).Sector = sector;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task TaskWithoutProjectGetsTheCreatorsSectorAndNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        await SetSectorAsync(f, f.A.VolunteerId, VolunteerSector.Comunicacao);
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);

        var loose = await activities.CreateAsync(Task("Post do dia do voluntariado"));
        Assert.Null(loose.ProjectId);
        Assert.Null(loose.ProjectName);
        Assert.Equal(VolunteerSector.Comunicacao, loose.Sector);
        Assert.Equal(f.A.OrganizationId, (await db.Activities.FirstAsync(a => a.Id == loose.Id)).OrganizationId);

        // Setor escolhido vale mais que o de quem cria; na tarefa de projeto tambem.
        var finance = await activities.CreateAsync(Task("Prestação de contas", sector: VolunteerSector.Financeiro));
        Assert.Equal(VolunteerSector.Financeiro, finance.Sector);
        var inProject = await activities.CreateAsync(f.A.ProjectId, Task("Arte da obra"));
        Assert.Equal(VolunteerSector.Comunicacao, inProject.Sector);
        Assert.Equal(f.A.ProjectId, inProject.ProjectId);

        // Sem setor no pedido, salvar mantem o que estava.
        var saved = await activities.UpdateAsync(finance.Id, Task("Prestação de contas do trimestre"));
        Assert.Equal(VolunteerSector.Financeiro, saved.Sector);
        Assert.Null(saved.ProjectId);
    }

    [Fact]
    public async Task TaskTemplatesAndOldTasksStayInProjetos()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var existing = await Activities(db, f.A.Admin).GetAsync(f.A.ActivityId);
        Assert.Equal(VolunteerSector.Projetos, existing.Sector);
        Assert.Equal(f.A.ProjectId, existing.ProjectId);
    }

    [Fact]
    public async Task VisitNeedsAProject()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var visit = Task("Visita sem projeto");
        visit.Kind = ActivityKind.Visita;
        visit.DueDate = Mapping.Today.AddDays(2);
        visit.VisitShift = Shift.Manha;
        visit.AssignedVolunteerId = f.A.VolunteerId;
        visit.CompanionVolunteerId = f.A.VolunteerWithoutAccessId;

        var error = await Assert.ThrowsAsync<AppException>(() => Activities(db, f.A.Admin).CreateAsync(visit));
        Assert.Equal("A visita é feita num projeto: escolha o projeto.", error.Message);
    }

    [Fact]
    public async Task LooseTasksShowUpOnTheBoardHomeAndWorkload()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid looseId;
        await using (var db = f.Context(f.A.Admin))
        {
            var loose = Task("Organizar a reunião geral", sector: VolunteerSector.Gestao);
            loose.AssignedVolunteerId = f.A.VolunteerId;
            loose.DueDate = Mapping.Today.AddDays(-2);
            looseId = (await Activities(db, f.A.Admin).CreateAsync(loose)).Id;
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var board = await Activities(db, f.A.Admin).ListBoardAsync();
            Assert.Contains(board, a => a.Id == looseId && a.ProjectId is null && a.Sector == VolunteerSector.Gestao);
            Assert.Contains(board, a => a.Id == f.A.ActivityId);

            var home = await new DashboardService(db).GetAsync(f.A.AdminUserId);
            Assert.Contains(home.MyTasks, a => a.Id == looseId);
            // A tarefa do projeto e a solta estao atrasadas.
            Assert.Equal(2, home.Org.LateTasks);

            var load = Assert.Single(await new VolunteerService(db, Storage(db), new NotificationService(db, f.A.Admin)).LoadAsync(),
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
            looseId = (await activities.CreateAsync(Task("Contrato com a gráfica", sector: VolunteerSector.Juridico))).Id;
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
        var request = Task("Orçamento do material", f.A.ProjectId);
        request.AssignedVolunteerId = f.A.VolunteerWithoutAccessId;
        var moved = await activities.UpdateAsync(task.Id, request);
        Assert.Equal(f.A.ProjectId, moved.ProjectId);
        Assert.Contains(await files.ListByProjectAsync(f.A.ProjectId), x => x.ActivityId == task.Id);
        Assert.True(await db.ProjectVolunteers.AnyAsync(pv => pv.ProjectId == f.A.ProjectId && pv.VolunteerId == f.A.VolunteerWithoutAccessId));

        // Saiu do projeto: o anexo sai junto.
        await activities.UpdateAsync(task.Id, Task("Orçamento do material"));
        Assert.DoesNotContain(await files.ListByProjectAsync(f.A.ProjectId), x => x.ActivityId == task.Id);
        Assert.Single((await activities.GetDetailsAsync(task.Id)).Attachments);

        // Projeto de outro nucleo nao vale.
        await Assert.ThrowsAsync<AppException>(() => activities.UpdateAsync(task.Id, Task("Orçamento do material", f.B.ProjectId)));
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
        var request = Task("Divulgar o mutirão", sector: VolunteerSector.Comunicacao);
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
        await Activities(db, f.A.Admin).CreateAsync(Task("Renovar o domínio do site", sector: VolunteerSector.Gestao));

        var found = Assert.Single((await new SearchService(db).SearchAsync("dominio")).Activities);
        Assert.Null(found.ProjectId);
        Assert.Null(found.ProjectName);
        Assert.Equal(VolunteerSector.Gestao, found.Sector);
    }
}
