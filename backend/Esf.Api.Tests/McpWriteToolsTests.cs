using System.Reflection;
using Esf.Api.Common;
using Esf.Api.Controllers;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Mcp;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelContextProtocol;

namespace Esf.Api.Tests;

/// <summary>
/// Ferramentas do MCP que gravam: so com chave de "consultar e gravar", com as regras da tela, so no nucleo da dona da
/// chave e com "via IA" no historico.
/// </summary>
public class McpWriteToolsTests
{
    private const string KeyName = "Claude de teste";

    internal static McpWriteTools WriteTools(EsfDbContext db, ICurrentUser user, bool canWrite = true, bool isAssistant = false)
    {
        var notifications = new NotificationService(db, user);
        var comments = new ActivityCommentService(db, user, notifications);
        return new McpWriteTools(db, user, new McpAccess { CanWrite = canWrite, KeyName = KeyName, IsAssistant = isAssistant },
            new ActivityService(db, notifications, comments, new FileStorageService(db, Options.Create(new StorageOptions()))), comments,
            new ProjectUpdateService(db, new FileStorageService(db, Options.Create(new StorageOptions())), user),
            new IndicatorService(db), new ProjectHoursService(db, user), new TagService(db), notifications);
    }

    /// <summary>O administrador do nucleo agindo por uma IA (como o CurrentUser monta a partir da chave).</summary>
    private static TestUser ViaAi(Nucleo nucleo) => new()
    {
        Id = nucleo.AdminUserId,
        Name = "Admin",
        Role = UserRole.Administrador,
        OrganizationId = nucleo.OrganizationId,
        Via = KeyName
    };

    [Fact]
    public async Task CreatesAndUpdatesTasksWithViaAiInTheHistory()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);

        Guid taskId;
        await using (var db = f.AuditedContext(ai))
        {
            var tools = WriteTools(db, ai);
            var task = await tools.CriarTarefa("Comprar cimento", f.A.ProjectId, prazo: Mapping.Today.AddDays(3),
                responsavelId: f.A.VolunteerId, urgente: true);
            taskId = task.Id;
            Assert.Equal(ActivityStatus.AFazer, task.Situacao);
            Assert.True(task.Urgente);
            Assert.Equal("Voluntario a", task.Responsavel);

            // So o que vier muda.
            var updated = await tools.AtualizarTarefa(taskId, titulo: "Comprar cimento e areia", semPrazo: true);
            Assert.Equal("Comprar cimento e areia", updated.Titulo);
            Assert.Null(updated.Prazo);
            Assert.True(updated.Urgente);
            Assert.Equal(f.A.VolunteerId, updated.ResponsavelId);

            var blocked = await tools.MudarSituacaoDaTarefa(taskId, ActivityStatus.Bloqueada, "Falta orçamento");
            Assert.Equal("Falta orçamento", blocked.Bloqueio);

            Assert.Equal("Pode deixar", (await tools.ComentarTarefa(taskId, "Pode deixar")).Texto);
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var entries = await db.AuditEntries.Where(e => e.EntityId == taskId).ToListAsync();
            Assert.NotEmpty(entries);
            Assert.All(entries, e => Assert.Equal(KeyName, e.Via));
            Assert.All(entries, e => Assert.Equal(f.A.AdminUserId, e.UserId));

            // Na tela, o historico mostra o nome da chave.
            var page = await new AuditService(db).ListAsync(new Dtos.AuditQuery());
            Assert.Contains(page.Items, item => item.EntityId == taskId && item.Via == KeyName);
        }

        // Feito na tela: sem "via".
        await using (var db = f.AuditedContext(f.A.Admin))
        {
            var notifications = new NotificationService(db, f.A.Admin);
            await new ActivityService(db, notifications, new ActivityCommentService(db, f.A.Admin, notifications),
            new FileStorageService(db, Options.Create(new StorageOptions())))
                .UpdateStatusAsync(taskId, ActivityStatus.EmAndamento);
        }
        await using (var db = f.Context(f.A.Admin))
        {
            var last = await db.AuditEntries.Where(e => e.EntityId == taskId).OrderByDescending(e => e.At).FirstAsync();
            Assert.Null(last.Via);
        }
    }

    [Fact]
    public async Task CreatesSectorTasksWithoutProjectAndListsThemBySector()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.Context(ai);
        var tools = WriteTools(db, ai);

        await new SectorService(db).CreateAsync(new Dtos.SaveSectorRequest { Name = "Comunicação" });
        // O setor vai pelo nome, sem diferenca de acento.
        var post = await tools.CriarTarefa("Post sobre o mutirão", setor: "comunicacao");
        Assert.Null(post.ProjetoId);
        Assert.Equal("Comunicação", post.Setor);

        // Mudar so o setor mantem o resto (inclusive ficar sem projeto).
        var moved = await tools.AtualizarTarefa(post.Id, setor: "Projetos");
        Assert.Equal("Projetos", moved.Setor);
        Assert.Null(moved.ProjetoId);
        Assert.Equal("Post sobre o mutirão", moved.Titulo);
        Assert.Equal("Projetos", (await tools.AtualizarTarefa(post.Id, titulo: "Post do mutirão")).Setor);

        var read = McpReadToolsTests.ReadTools(db, ai);
        Assert.Equal(post.Id, Assert.Single(await read.ListarTarefas(setor: "Projetos")).Id);
        Assert.Equal(post.Id, Assert.Single(await read.ListarTarefas(semProjeto: true)).Id);
        Assert.Equal(f.A.ActivityId, Assert.Single(await read.ListarTarefas(semProjeto: false)).Id);
        Assert.Empty(await read.ListarTarefas(setor: "Comunicação"));
        // Setor que nao existe: o erro diz quais existem.
        var unknown = await Assert.ThrowsAsync<McpException>(() => read.ListarTarefas(setor: "Financeiro"));
        Assert.Contains("Comunicação, Projetos", unknown.Message);
    }

    [Fact]
    public async Task CreatesATaskWithChecklistAndTagsAllAtOnce()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.AuditedContext(ai);
        var tools = WriteTools(db, ai);
        var read = McpReadToolsTests.ReadTools(db, ai);
        var other = f.A.VolunteerWithoutAccessId;

        Assert.Equal("Revisão", await tools.CriarEtiqueta("Revisão", "purple"));
        var due = Mapping.Today.AddDays(5);
        var task = await tools.CriarTarefa("Revisar os posts de janeiro", setor: "Projetos", prazo: due, checklist:
        [
            new ItemNovo("Conferir as datas"),
            new ItemNovo("  Revisar o texto  ", other, due.AddDays(-2)),
            new ItemNovo("Conferir a arte", other)
        ], etiquetas: ["revisao", "Obra"]);

        Assert.Equal(new[] { "Obra", "Revisão" }, task.Etiquetas);
        Assert.Equal(3, task.ChecklistTotal);
        var items = (await read.VerTarefa(task.Id)).Checklist;
        Assert.Equal(new[] { "Conferir as datas", "Revisar o texto", "Conferir a arte" }, items.Select(i => i.Texto));
        Assert.Equal(("Sem acesso a", due.AddDays(-2)), (items[1].Responsavel, items[1].Prazo));

        // Dois itens para a mesma pessoa: um aviso so.
        var notice = Assert.Single(await db.Notifications.Where(n => n.VolunteerId == other).ToListAsync());
        Assert.Contains("passou para você 2 itens", notice.Message);
        Assert.All(await db.AuditEntries.Where(e => e.ActivityId == task.Id).ToListAsync(), e => Assert.Equal(KeyName, e.Via));

        // O responsavel pela tarefa recebe so o aviso dela, nao mais um pelos itens dele.
        var second = await tools.CriarTarefa("Publicar os posts", setor: "Projetos", responsavelId: other,
            checklist: [new ItemNovo("Agendar", other)]);
        Assert.Equal(NotificationType.ActivityAssigned,
            Assert.Single(await db.Notifications.Where(n => n.ActivityId == second.Id && n.VolunteerId == other).ToListAsync()).Type);
    }

    [Fact]
    public async Task InvalidChecklistOrTagCreatesNothing()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);

        async Task<string> FailsAsync(List<ItemNovo>? checklist, List<string>? tags = null)
        {
            await using var db = f.Context(ai);
            return (await Assert.ThrowsAsync<McpException>(() =>
                WriteTools(db, ai).CriarTarefa("Nao pode ficar pela metade", f.A.ProjectId, checklist: checklist, etiquetas: tags))).Message;
        }

        Assert.Equal("Escreva o item.", await FailsAsync([new ItemNovo("Bom"), new ItemNovo(" ")]));
        Assert.Contains("300 caracteres", await FailsAsync([new ItemNovo(new string('a', 301))]));
        Assert.Contains("no máximo 50", await FailsAsync(Enumerable.Range(1, 51).Select(i => new ItemNovo($"Item {i}")).ToList()));
        // Voluntario de outro nucleo e etiqueta que nao existe.
        Assert.Contains("não existe", await FailsAsync([new ItemNovo("Bom"), new ItemNovo("De fora", f.B.VolunteerId)]));
        Assert.Contains("As do núcleo: Obra", await FailsAsync(null, ["Inventada"]));

        await using var check = f.Context(ai);
        Assert.Equal(1, await check.Activities.CountAsync());
        Assert.Equal(1, await check.ActivityChecklistItems.CountAsync());
    }

    [Fact]
    public async Task AddsAndPlansChecklistItems()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.Context(ai);
        var tools = WriteTools(db, ai);
        var due = Mapping.Today.AddDays(2);

        // Vao para o fim, na ordem.
        var added = await tools.AdicionarItensAoChecklist(f.A.ActivityId, [new ItemNovo("Segundo"), new ItemNovo("Terceiro")]);
        Assert.Equal(new[] { "Segundo", "Terceiro" }, added.Select(i => i.Texto));
        Assert.Equal(new[] { "Item a", "Segundo", "Terceiro" },
            (await McpReadToolsTests.ReadTools(db, ai).VerTarefa(f.A.ActivityId)).Checklist.Select(i => i.Texto));

        // So o que vier muda: o prazo fica ao trocar o responsavel, e os dois ficam ao trocar o texto.
        var id = added[0].Id;
        await tools.AtualizarItemDoChecklist(id, prazo: due);
        var planned = await tools.AtualizarItemDoChecklist(id, responsavelId: f.A.VolunteerWithoutAccessId);
        Assert.Equal((due, "Sem acesso a"), (planned.Prazo, planned.Responsavel));
        var renamed = await tools.AtualizarItemDoChecklist(id, texto: "Segundo passo");
        Assert.Equal(("Segundo passo", due, "Sem acesso a"), (renamed.Texto, renamed.Prazo, renamed.Responsavel));
        var cleared = await tools.AtualizarItemDoChecklist(id, semPrazo: true);
        Assert.Null(cleared.Prazo);
        Assert.Equal("Sem acesso a", cleared.Responsavel);
        // Marcar como feito devolve o item com quem cuida.
        Assert.Equal("Sem acesso a", (await tools.MarcarItemDoChecklist(id, true)).Responsavel);

        await Assert.ThrowsAsync<McpException>(() => tools.AtualizarItemDoChecklist(id));
        await Assert.ThrowsAsync<McpException>(() => tools.AdicionarItensAoChecklist(f.A.ActivityId, []));
        await Assert.ThrowsAsync<McpException>(() => tools.AdicionarItensAoChecklist(f.B.ActivityId, [new ItemNovo("De fora")]));
        await using var system = f.SystemContext();
        var foreign = await system.ActivityChecklistItems.FirstAsync(i => i.ActivityId == f.B.ActivityId);
        await Assert.ThrowsAsync<McpException>(() => tools.AtualizarItemDoChecklist(foreign.Id, prazo: due));
    }

    [Fact]
    public async Task ChangesTagsAndProjectAndArchivesAndRestores()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.Context(ai);
        var tools = WriteTools(db, ai);
        var read = McpReadToolsTests.ReadTools(db, ai);

        // As etiquetas que ninguem citou ficam.
        await tools.CriarEtiqueta("Post");
        Assert.Equal(new[] { "Obra", "Post" }, (await tools.AtualizarTarefa(f.A.ActivityId, adicionarEtiquetas: ["post"])).Etiquetas);
        Assert.Equal("Post", Assert.Single((await tools.AtualizarTarefa(f.A.ActivityId, removerEtiquetas: ["Obra"])).Etiquetas));
        await Assert.ThrowsAsync<McpException>(() => tools.CriarEtiqueta("POST"));

        Assert.Null((await tools.AtualizarTarefa(f.A.ActivityId, semProjeto: true)).ProjetoId);
        Assert.Equal(f.A.ProjectId, (await tools.AtualizarTarefa(f.A.ActivityId, projetoId: f.A.ProjectId)).ProjetoId);
        await Assert.ThrowsAsync<McpException>(() => tools.AtualizarTarefa(f.A.ActivityId, projetoId: f.B.ProjectId));

        Assert.True((await tools.ArquivarTarefa(f.A.ActivityId)).Arquivada);
        Assert.Empty(await read.ListarTarefas());
        Assert.Equal(f.A.ActivityId, Assert.Single(await read.ListarTarefas(soArquivadas: true)).Id);
        Assert.False((await tools.RestaurarTarefa(f.A.ActivityId)).Arquivada);
        Assert.Empty(await read.ListarTarefas(soArquivadas: true));
        Assert.Equal(f.A.ActivityId, Assert.Single(await read.ListarTarefas()).Id);
        await Assert.ThrowsAsync<McpException>(() => tools.ArquivarTarefa(f.B.ActivityId));
    }

    [Fact]
    public async Task CommentsReachTheMentionedPeople()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.Context(ai);
        var tools = WriteTools(db, ai);

        await tools.ComentarTarefa(f.A.ActivityId, "@Sem acesso a, falta a sua parte", [f.A.VolunteerWithoutAccessId]);
        Assert.Equal(NotificationType.CommentMention, Assert.Single(await db.Notifications
            .Where(n => n.VolunteerId == f.A.VolunteerWithoutAccessId).ToListAsync()).Type);

        // Quem nao existe no nucleo: erro, em vez de um comentario que nao avisa ninguem.
        await Assert.ThrowsAsync<McpException>(() => tools.ComentarTarefa(f.A.ActivityId, "Oi", [f.B.VolunteerId]));
        Assert.Equal(2, await db.ActivityComments.CountAsync());
    }

    [Fact]
    public async Task ProgressNotesHoursChecklistAndIndicators()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.AuditedContext(ai);
        var tools = WriteTools(db, ai);

        var note = await tools.RegistrarAndamento(f.A.ProjectId, "Visita feita.\n\nMedimos o terreno.",
            ProjectUpdateKind.VisitaTecnica, horas: 3);
        Assert.Equal("Visita técnica", note.Tipo);
        Assert.Equal("Visita feita. Medimos o terreno.", note.Texto);
        var html = await db.ProjectUpdates.Where(u => u.Id == note.Id).Select(u => u.Text).FirstAsync();
        Assert.Equal("<p>Visita feita.</p><p>Medimos o terreno.</p>", html);

        // As horas do registro e as lancadas a parte (o administrador esta na equipe pelo voluntario dele).
        await tools.LancarHoras(f.A.ProjectId, 1.5m, oQueFez: "Planilha de compras");
        Assert.Equal(4.5m, await db.ProjectHourEntries.Where(h => h.ProjectId == f.A.ProjectId).SumAsync(h => h.Hours));

        var itemId = await db.ActivityChecklistItems.Where(i => i.ActivityId == f.A.ActivityId).Select(i => i.Id).FirstAsync();
        Assert.True((await tools.MarcarItemDoChecklist(itemId, true)).Feito);

        var indicatorId = await db.Indicators.Where(i => i.ProjectId == f.A.ProjectId).Select(i => i.Id).FirstAsync();
        var indicator = await tools.AtualizarValorDoIndicador(indicatorId, 12);
        Assert.Equal(12m, indicator.Valor);
        Assert.Equal("Familias atendidas", indicator.Nome);
        Assert.Null((await tools.AtualizarValorDoIndicador(indicatorId, null)).Valor);
    }

    [Fact]
    public async Task ReadOnlyKeysDoNotWriteAndOtherNucleosAreOutOfReach()
    {
        var f = await TwoNucleos.CreateAsync();
        var ai = ViaAi(f.A);
        await using var db = f.Context(ai);

        var readOnly = WriteTools(db, ai, canWrite: false);
        var error = await Assert.ThrowsAsync<McpException>(() => readOnly.CriarTarefa("Nao pode", f.A.ProjectId));
        Assert.Contains("só permite consultar", error.Message);
        await Assert.ThrowsAsync<McpException>(() => readOnly.RegistrarAndamento(f.A.ProjectId, "Nao pode"));
        var itemId = await db.ActivityChecklistItems.Select(i => i.Id).FirstAsync();
        foreach (var write in new Func<Task>[]
                 {
                     () => readOnly.AdicionarItensAoChecklist(f.A.ActivityId, [new ItemNovo("Nao pode")]),
                     () => readOnly.AtualizarItemDoChecklist(itemId, texto: "Nao pode"),
                     () => readOnly.ArquivarTarefa(f.A.ActivityId),
                     () => readOnly.RestaurarTarefa(f.A.ActivityId),
                     () => readOnly.CriarEtiqueta("Nao pode"),
                     () => readOnly.MarcarAvisoComoLido(Guid.NewGuid())
                 })
            Assert.Contains("só permite consultar", (await Assert.ThrowsAsync<McpException>(write)).Message);
        Assert.Equal(1, await db.Activities.CountAsync());

        var tools = WriteTools(db, ai);
        await Assert.ThrowsAsync<McpException>(() => tools.CriarTarefa("Outro nucleo", f.B.ProjectId));
        await Assert.ThrowsAsync<McpException>(() => tools.MudarSituacaoDaTarefa(f.B.ActivityId, ActivityStatus.Concluida));
        await Assert.ThrowsAsync<McpException>(() => tools.ComentarTarefa(f.B.ActivityId, "Oi"));
        await Assert.ThrowsAsync<McpException>(() => tools.RegistrarAndamento(f.B.ProjectId, "Oi"));

        // As regras dos formularios da tela valem aqui tambem.
        var invalid = await Assert.ThrowsAsync<McpException>(() => tools.CriarTarefa("Oi", f.A.ProjectId));
        Assert.Equal("O título deve ter entre 3 e 200 caracteres.", invalid.Message);

        await using var system = f.SystemContext();
        Assert.Equal(ActivityStatus.AFazer, (await system.Activities.FirstAsync(a => a.Id == f.B.ActivityId)).Status);
    }

    /// <summary>
    /// As ferramentas que gravam nao conferem perfil porque as rotas da tela que elas espelham nao exigem. Se uma dessas
    /// rotas passar a exigir (ex.: so coordenacao), este teste falha: confira o perfil na ferramenta tambem.
    /// </summary>
    [Theory]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.Create))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.Update))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.UpdateStatus))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.AddComment))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.UpdateChecklistItem))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.AddChecklistItem))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.PlanChecklistItem))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.Archive))]
    [InlineData(typeof(ActivitiesController), nameof(ActivitiesController.Restore))]
    [InlineData(typeof(TagsController), nameof(TagsController.Create))]
    [InlineData(typeof(NotificationsController), nameof(NotificationsController.MarkRead))]
    [InlineData(typeof(ProjectUpdatesController), nameof(ProjectUpdatesController.Create))]
    [InlineData(typeof(ProjectHoursController), nameof(ProjectHoursController.Create))]
    [InlineData(typeof(IndicatorsController), nameof(IndicatorsController.Update))]
    public void ScreenRoutesBehindWriteToolsRequireNoProfile(Type controller, string action)
    {
        var method = controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance)!;
        var policies = controller.GetCustomAttributes<AuthorizeAttribute>()
            .Concat(method.GetCustomAttributes<AuthorizeAttribute>())
            .Select(a => a.Policy)
            .Where(p => p is not null);
        Assert.Empty(policies);
    }
}
