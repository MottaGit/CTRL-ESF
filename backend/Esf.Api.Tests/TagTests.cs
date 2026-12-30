using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Etiquetas do nucleo: nome unico sem maiusculas nem acento, cor desconhecida vira cinza, varias numa tarefa e num
/// projeto, filtro de projetos, linha do tempo da tarefa, "Virar tarefa" leva as etiquetas, excluir tira de tudo e
/// a etiqueta de outro nucleo nao entra.
/// </summary>
public class TagTests
{
    private static ActivityService Activities(EsfDbContext db, TestUser user)
    {
        var notifications = new NotificationService(db, user);
        return new ActivityService(db, notifications, new ActivityCommentService(db, user, notifications),
            new FileStorageService(db, Options.Create(new StorageOptions())));
    }

    private static ProjectService Projects(EsfDbContext db, TestUser user) => new(db, new NotificationService(db, user));

    private static SaveActivityRequest Task(string title, Guid? projectId, List<Guid>? tagIds) => new()
    {
        Title = title, ProjectId = projectId, Status = ActivityStatus.AFazer, Priority = ActivityPriority.Media,
        TagIds = tagIds
    };

    [Fact]
    public async Task TagNamesAreUniqueWithoutCaseOrAccentsAndUnknownColorsTurnGray()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var tags = new TagService(db);

        var created = await tags.CreateAsync(new SaveTagRequest { Name = "  Captação   de recursos ", Color = "verde-limão" });
        Assert.Equal("Captação de recursos", created.Name);
        Assert.Equal("gray", created.Color);

        var error = await Assert.ThrowsAsync<AppException>(() => tags.CreateAsync(new SaveTagRequest { Name = "captacao DE recursos" }));
        Assert.Equal(409, error.StatusCode);
        // "Obra" ja existe no nucleo (TwoNucleos), em outro nucleo tambem, e nao atrapalha.
        await Assert.ThrowsAsync<AppException>(() => tags.CreateAsync(new SaveTagRequest { Name = "OBRA" }));

        var renamed = await tags.UpdateAsync(created.Id, new SaveTagRequest { Name = "Captação", Color = "purple" });
        Assert.Equal(("Captação", "purple"), (renamed.Name, renamed.Color));
        Assert.Equal(new[] { "Captação", "Obra" }, (await tags.ListAsync()).Select(t => t.Name));
    }

    [Fact]
    public async Task TaskKeepsTheTagsNobodyTouchedAndTheTimelineShowsThem()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.AuditedContext(f.A.Admin);
        var tags = new TagService(db);
        var obra = (await tags.ListAsync()).Single().Id;
        var compra = (await tags.CreateAsync(new SaveTagRequest { Name = "Compra", Color = "amber" })).Id;
        var activities = Activities(db, f.A.Admin);

        var task = await activities.CreateAsync(Task("Comprar cimento", f.A.ProjectId, new List<Guid> { obra, compra }));
        Assert.Equal(new[] { "Compra", "Obra" }, task.Tags.Select(t => t.Name));

        // Quem so muda o titulo nao mexe nas etiquetas.
        var kept = await activities.UpdateAsync(task.Id, new UpdateActivityRequest { Title = "Comprar cimento e areia" });
        Assert.Equal(2, kept.Tags.Count);

        // Desmarcar tira so aquela; marcar poe so aquela (marcar de novo a que ja esta nao repete).
        var one = await activities.UpdateAsync(task.Id, new UpdateActivityRequest { RemoveTagIds = new List<Guid> { obra } });
        Assert.Equal("Compra", Assert.Single(one.Tags).Name);
        var escola = (await tags.CreateAsync(new SaveTagRequest { Name = "Escola", Color = "purple" })).Id;
        var two = await activities.UpdateAsync(task.Id, new UpdateActivityRequest { AddTagIds = new List<Guid> { escola, compra } });
        Assert.Equal(new[] { "Compra", "Escola" }, two.Tags.Select(t => t.Name));
        one = await activities.UpdateAsync(task.Id, new UpdateActivityRequest { RemoveTagIds = new List<Guid> { escola } });

        // Etiqueta de outro nucleo nao entra.
        await using var other = f.Context(f.B.Admin);
        var foreign = (await new TagService(other).ListAsync()).Single().Id;
        await Assert.ThrowsAsync<AppException>(() =>
            activities.UpdateAsync(task.Id, new UpdateActivityRequest { AddTagIds = new List<Guid> { foreign } }));
        Assert.Equal("amber", one.Tags[0].Color);

        var board = await activities.ListBoardAsync();
        Assert.Equal("Compra", Assert.Single(board.Single(a => a.Id == task.Id).Tags).Name);
        Assert.Equal("Obra", Assert.Single(board.Single(a => a.Id == f.A.ActivityId).Tags).Name);

        var history = await activities.HistoryAsync(task.Id);
        var tagRows = history.Where(e => e.EntityType == "Etiqueta da tarefa").ToList();
        Assert.Equal(3, tagRows.Count(e => e.Action == AuditAction.Created));
        Assert.Contains(tagRows, e => e.Action == AuditAction.Deleted && e.EntityLabel.EndsWith(": Obra"));
    }

    [Fact]
    public async Task ProjectTagsFilterTheListAndSurviveAnUpdateWithoutThem()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var tags = new TagService(db);
        var escola = (await tags.CreateAsync(new SaveTagRequest { Name = "Escola", Color = "purple" })).Id;
        var projects = Projects(db, f.A.Admin);

        var created = await projects.CreateAsync(new SaveProjectRequest
        {
            Name = "Horta da escola", StartDate = Mapping.Today, Status = ProjectStatus.Planejamento,
            TagIds = new List<Guid> { escola }
        });
        Assert.Equal("Escola", Assert.Single(created.Tags).Name);

        var filtered = await projects.ListAsync(new ProjectQuery { TagId = escola });
        Assert.Equal(created.Id, Assert.Single(filtered).Id);
        Assert.Equal("Escola", Assert.Single(filtered[0].Tags).Name);
        // O projeto do TwoNucleos tem a "Obra".
        Assert.Equal("Obra", Assert.Single((await projects.ListAsync(new ProjectQuery())).Single(p => p.Id == f.A.ProjectId).Tags).Name);

        var updated = await projects.UpdateAsync(created.Id, new UpdateProjectRequest { Name = "Horta da escola Vila Nova" });
        Assert.Equal("Escola", Assert.Single(updated.Tags).Name);

        // Marcar uma nao desmarca a que outra pessoa pos; desmarcar tira so aquela.
        var visita = (await tags.CreateAsync(new SaveTagRequest { Name = "Visita", Color = "blue" })).Id;
        updated = await projects.UpdateAsync(created.Id, new UpdateProjectRequest { AddTagIds = [visita] });
        Assert.Equal(new[] { "Escola", "Visita" }, updated.Tags.Select(t => t.Name));
        updated = await projects.UpdateAsync(created.Id, new UpdateProjectRequest { RemoveTagIds = [escola] });
        Assert.Equal("Visita", Assert.Single(updated.Tags).Name);
    }

    [Fact]
    public async Task DeletingATagTakesItOffArchivedTasksAndProjectsToo()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var tags = new TagService(db);
        var obra = (await tags.ListAsync()).Single();
        Assert.Equal((1, 1), (obra.ActivitiesCount, obra.ProjectsCount));
        await Activities(db, f.A.Admin).ArchiveAsync(f.A.ActivityId);

        await tags.DeleteAsync(obra.Id);

        Assert.Empty(await tags.ListAsync());
        Assert.Equal(0, await db.ActivityTags.IgnoreQueryFilters().CountAsync(x => x.TagId == obra.Id));
        Assert.Equal(0, await db.ProjectTags.IgnoreQueryFilters().CountAsync(x => x.TagId == obra.Id));
        // A "Obra" do outro nucleo continua.
        await using var dbB = f.Context(f.B.Admin);
        Assert.Single(await new TagService(dbB).ListAsync());
    }

    [Fact]
    public async Task ATagFromAnotherNucleoIsRefused()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid otherTag;
        await using (var dbB = f.Context(f.B.Admin))
            otherTag = (await new TagService(dbB).ListAsync()).Single().Id;

        await using var db = f.Context(f.A.Admin);
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Activities(db, f.A.Admin).CreateAsync(Task("Tarefa com etiqueta alheia", null, new List<Guid> { otherTag })));
        Assert.Contains("não existe mais", error.Message);
        await Assert.ThrowsAsync<AppException>(() => new TagService(db).UpdateAsync(otherTag, new SaveTagRequest { Name = "Minha" }));
    }

    [Fact]
    public async Task AChecklistItemTurnedIntoATaskKeepsTheTags()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var activities = Activities(db, f.A.Admin);
        var item = await db.ActivityChecklistItems.SingleAsync(i => i.ActivityId == f.A.ActivityId);

        var converted = await activities.ConvertChecklistItemAsync(item.Id);

        Assert.Equal("Obra", Assert.Single(converted.Tags).Name);
    }
}
