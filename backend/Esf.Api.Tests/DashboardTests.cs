using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Tests;

/// <summary>Inicio da coordenacao: os numeros da organizacao e quem esta sem tarefa.</summary>
public class DashboardTests
{
    [Fact]
    public async Task IdleListsActiveVolunteersWithoutOpenTasks()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid inTeamId;
        await using (var db = f.SystemContext())
        {
            var inTeam = new Volunteer { OrganizationId = f.A.OrganizationId, Name = "Ana na equipe" };
            var away = new Volunteer { OrganizationId = f.A.OrganizationId, Name = "Afastado", Status = VolunteerStatus.Afastado };
            var anonymized = new Volunteer { OrganizationId = f.A.OrganizationId, Name = "Voluntario anonimizado", AnonymizedAt = DateTime.UtcNow };
            // Tarefa concluida nao conta: a pessoa continua sem tarefa em aberto.
            var done = new Activity { ProjectId = f.A.ProjectId, Title = "Feita", Status = ActivityStatus.Concluida, AssignedVolunteerId = inTeam.Id };
            db.AddRange(inTeam, away, anonymized, done,
                new ProjectVolunteer { ProjectId = f.A.ProjectId, VolunteerId = inTeam.Id });
            await db.SaveChangesAsync();
            inTeamId = inTeam.Id;
        }

        await using var context = f.Context(f.A.Admin);
        var dashboard = await new DashboardService(context).GetAsync(f.A.AdminUserId);

        // Quem tem tarefa em aberto (o voluntario do admin) fica de fora; sem projeto vem antes de quem esta em um.
        Assert.Equal(new[] { f.A.VolunteerWithoutAccessId, inTeamId }, dashboard.Idle.Select(v => v.VolunteerId));
        Assert.Equal(new[] { 0, 1 }, dashboard.Idle.Select(v => v.Projects));

        Assert.Equal(1, dashboard.Org.LateTasks);
        Assert.Equal(0, dashboard.Org.BlockedTasks);
    }

    [Fact]
    public async Task MyProjectsBringTheLatestRegisterByDayWithItsFirstPhoto()
    {
        var f = await TwoNucleos.CreateAsync();
        var today = Mapping.Today;
        await using (var db = f.SystemContext())
        {
            // Vale o dia do que aconteceu, como na aba Andamento: o registro antigo publicado por ultimo nao passa na frente.
            foreach (var update in await db.ProjectUpdates.Where(u => u.ProjectId == f.A.ProjectId).ToListAsync())
                update.HappenedOn = today.AddDays(-9);
            var latest = new ProjectUpdate
            {
                ProjectId = f.A.ProjectId, Text = "<p>Telhado <strong>pronto</strong>.</p><p>Falta a rede de &#225;gua.</p>",
                AuthorUserId = f.A.AdminUserId, HappenedOn = today.AddDays(-1), CreatedAt = DateTime.UtcNow.AddDays(-1)
            };
            var publishedLater = new ProjectUpdate
            {
                ProjectId = f.A.ProjectId, Text = "<p>Visita antiga</p>", AuthorUserId = f.A.AdminUserId,
                HappenedOn = today.AddDays(-5), CreatedAt = DateTime.UtcNow
            };
            db.AddRange(latest, publishedLater,
                Attachment(f.A.ProjectId, latest.Id, "planilha.pdf", "application/pdf", 1),
                Attachment(f.A.ProjectId, latest.Id, "telhado.jpg", "image/jpeg", 2, PreviewState.Ready),
                Attachment(f.A.ProjectId, latest.Id, "parede.jpg", "image/jpeg", 3));
            await db.SaveChangesAsync();
        }

        await using var context = f.Context(f.A.Admin);
        var project = Assert.Single((await new DashboardService(context).GetAsync(f.A.AdminUserId)).MyProjects);

        Assert.Equal("Banheiros", project.ProgramName);
        var last = Assert.IsType<Dtos.HomeUpdateDto>(project.LastUpdate);
        Assert.Equal("Telhado pronto. Falta a rede de água.", last.Text);
        Assert.Equal(today.AddDays(-1), last.Day);
        // O nome e o do voluntario ligado ao acesso; a foto e a primeira imagem, ja na miniatura.
        Assert.Equal("Voluntario a", last.AuthorName);
        Assert.EndsWith("/telhado.t.jpg", last.PhotoUrl);
    }

    [Fact]
    public async Task ProjectStepsShowDoneFirstThenOpenByDueDate()
    {
        var f = await TwoNucleos.CreateAsync();
        var today = Mapping.Today;
        await using (var db = f.SystemContext())
        {
            Activity Step(string title, ActivityStatus status, DateOnly? due, DateTime? completedAt = null, DateTime? archivedAt = null) =>
                new() { ProjectId = f.A.ProjectId, Title = title, Status = status, DueDate = due, CompletedAt = completedAt, ArchivedAt = archivedAt };
            db.AddRange(
                Step("Sem prazo", ActivityStatus.AFazer, null),
                Step("Compra", ActivityStatus.Bloqueada, today.AddDays(4)),
                Step("Segunda feita", ActivityStatus.Concluida, today.AddDays(-20), DateTime.UtcNow.AddDays(-2)),
                Step("Primeira feita", ActivityStatus.Concluida, today.AddDays(-3), DateTime.UtcNow.AddDays(-8)),
                Step("Arquivada", ActivityStatus.AFazer, today, archivedAt: DateTime.UtcNow));
            // Sem registro nenhum: a tela convida a registrar.
            db.RemoveRange(await db.ProjectUpdates.Where(u => u.ProjectId == f.A.ProjectId).ToListAsync());
            await db.SaveChangesAsync();
        }

        await using var context = f.Context(f.A.Admin);
        var project = Assert.Single((await new DashboardService(context).GetAsync(f.A.AdminUserId)).MyProjects);

        // "Tarefa a" venceu ontem. A arquivada fica fora, e a concluida depois do prazo nao conta como atrasada.
        Assert.Equal(new[] { "Primeira feita", "Segunda feita", "Tarefa a", "Compra", "Sem prazo" }, project.Steps.Select(s => s.Title));
        Assert.Equal(new[] { false, false, true, false, false }, project.Steps.Select(s => s.IsLate));
        Assert.Equal(5, project.Tasks);
        Assert.Equal(40, project.Progress);
        Assert.Null(project.LastUpdate);
        Assert.Null(project.LastUpdateAt);
    }

    [Theory]
    [InlineData("<p>Telhado pronto.</p>", 20, "Telhado pronto.")]
    [InlineData("<p>Telhado pronto, falta a rede</p>", 17, "Telhado pronto…")]
    [InlineData("<p>Impermeabilizacao</p>", 8, "Imperme…")]
    public void ExcerptCutsBetweenWords(string html, int max, string expected) =>
        Assert.Equal(expected, RichText.Excerpt(html, max));

    private static ProjectFile Attachment(Guid projectId, Guid updateId, string name, string type, int minute,
        PreviewState preview = PreviewState.None) => new()
    {
        ProjectId = projectId, ProjectUpdateId = updateId, FileName = name, StoredName = name, ContentType = type,
        UploadedAt = DateTime.UtcNow.AddMinutes(minute), PreviewState = preview
    };
}
