using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Mcp;
using Esf.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelContextProtocol;

namespace Esf.Api.Tests;

/// <summary>
/// Assistente do nucleo: a conta com que um agente de IA trabalha sozinho. So administrador cria e liga IA a ela,
/// ninguem entra com ela, a ligacao cai junto com quem a fez, e ela assina o que faz sem se repetir.
/// </summary>
public class AiAssistantTests
{
    private const string Redirect = "https://claude.ai/api/mcp/auth_callback";
    private static readonly McpOptions Settings = new() { PublicUrl = "https://api.esf.test/mcp" };
    private static readonly McpUrls Urls = McpUrls.From(Settings, null);

    private static AiAccessKeyService Keys(EsfDbContext db, ICurrentUser user) => new(db, user, Options.Create(Settings));

    private static AiAssistantService Assistants(EsfDbContext db, ICurrentUser user) => new(db, user, Keys(db, user));

    private static async Task<Guid> AccountAsync(TwoNucleos f, Nucleo nucleo)
    {
        await using var db = f.Context(nucleo.Admin);
        return await db.AiAssistants.Select(a => a.UserId).SingleAsync();
    }

    /// <summary>O assistente como chega nas ferramentas: conta de servico, perfil de usuario comum.</summary>
    private static async Task<TestUser> AsAssistantAsync(TwoNucleos f, Nucleo nucleo) => new()
    {
        Id = await AccountAsync(f, nucleo), Name = "Assistente", Role = UserRole.Usuario,
        OrganizationId = nucleo.OrganizationId, Via = "Claude"
    };

    private static async Task<string> CreateKeyAsync(TwoNucleos f, Nucleo nucleo)
    {
        await using var db = f.Context(nucleo.Admin);
        return (await Keys(db, nucleo.Admin).CreateAsync(new CreateAiKeyRequest
        {
            Name = "Rotina", Scope = AiKeyScope.LeituraEscrita, AsAssistant = true
        })).Token;
    }

    private static async Task<ClaimsPrincipal?> ValidateAsync(TwoNucleos f, string token)
    {
        await using var db = f.Context(TestUser.Anonymous);
        return await AiKeyAuthentication.ValidateAsync(db, token, DateTime.UtcNow);
    }

    [Fact]
    public async Task FirstSaveCreatesAndLaterOnesChangeOnlyWhatCame()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var system = f.SystemContext())
        {
            // Comeca sem assistente (o do TwoNucleos sai).
            system.AiAssistants.RemoveRange(system.AiAssistants);
            system.Users.RemoveRange(system.Users.Where(u => u.IsServiceAccount));
            await system.SaveChangesAsync();
        }

        await using var db = f.AuditedContext(f.A.Admin);
        var service = Assistants(db, f.A.Admin);
        var before = await service.GetAsync(Urls.AssistantMcp);
        Assert.False(before.Exists);
        Assert.Equal("Assistente ESF", before.Name);

        await service.SaveAsync(new UpdateAiAssistantRequest());
        var created = await service.GetAsync(Urls.AssistantMcp);
        Assert.True(created.Exists);
        Assert.Equal(("Assistente ESF", null), (created.Name, created.Guidelines));
        Assert.Equal("https://api.esf.test/mcp?assistente", created.McpUrl);

        await service.SaveAsync(new UpdateAiAssistantRequest { Guidelines = "  Cobre 2 dias antes.  " });
        await service.SaveAsync(new UpdateAiAssistantRequest { Name = "  Bia   do ESF " });
        var saved = await service.GetAsync(Urls.AssistantMcp);
        Assert.Equal(("Bia do ESF", "Cobre 2 dias antes."), (saved.Name, saved.Guidelines));
        Assert.Equal("Voluntario a", saved.GuidelinesUpdatedByName);
        Assert.NotNull(saved.GuidelinesUpdatedAt);

        // Um por nucleo; a conta acompanha o nome e o historico conta quem mudou, sem repetir a linha da conta.
        Assert.Equal("Bia do ESF", (await db.Users.SingleAsync(u => u.IsServiceAccount)).Name);
        var history = await db.AuditEntries.Where(e => e.EntityType == "Assistente").ToListAsync();
        Assert.Equal(3, history.Count);
        Assert.All(history, e => Assert.Equal(f.A.AdminUserId, e.UserId));
        Assert.False(await db.AuditEntries.AnyAsync(e => e.EntityType == "Usuário"));

        await service.SaveAsync(new UpdateAiAssistantRequest { Guidelines = " " });
        Assert.Null((await service.GetAsync(Urls.AssistantMcp)).Guidelines);
        await Assert.ThrowsAsync<AppException>(() => service.SaveAsync(new UpdateAiAssistantRequest { Name = " " }));
    }

    [Fact]
    public async Task NobodyLogsInWithTheAccountAndItIsNotListedAsAnAccess()
    {
        var f = await TwoNucleos.CreateAsync();
        var account = await AccountAsync(f, f.A);
        await using var db = f.Context(f.A.Admin);

        var users = new UserService(db, []);
        Assert.Equal(f.A.AdminUserId, Assert.Single(await users.ListAsync()).Id);
        await Assert.ThrowsAsync<AppException>(() => users.DeleteAsync(account, f.A.AdminUserId));
        await Assert.ThrowsAsync<AppException>(() => users.UpdateAsync(account,
            new UpdateUserRequest { Role = UserRole.Administrador, IsActive = true }, f.A.AdminUserId));

        // Um link de acesso criaria a senha: nao existe para ela.
        var links = await Assert.ThrowsAsync<AppException>(() =>
            new AccessService(db, null!, f.A.Admin).NewLinkFromNucleoAsync(account));
        Assert.Equal(404, links.StatusCode);
    }

    [Fact]
    public async Task OnlyAnAdminConnectsAnAiAndItEntersAsACommonUser()
    {
        var f = await TwoNucleos.CreateAsync();
        var coordinator = new TestUser { Id = f.A.AdminUserId, Name = "Coord", Role = UserRole.Coordenador, OrganizationId = f.A.OrganizationId };
        await using (var db = f.Context(coordinator))
        {
            var refused = await Assert.ThrowsAsync<AppException>(() => Keys(db, coordinator).CreateAsync(
                new CreateAiKeyRequest { Name = "Rotina", Scope = AiKeyScope.LeituraEscrita, AsAssistant = true }));
            Assert.Equal(403, refused.StatusCode);
        }

        var principal = await ValidateAsync(f, await CreateKeyAsync(f, f.A));
        Assert.Equal((await AccountAsync(f, f.A)).ToString(), principal!.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        Assert.Equal(nameof(UserRole.Usuario), principal.FindFirst(ClaimTypes.Role)!.Value);
        Assert.True(McpAccess.From(principal).IsAssistant);

        await using var admin = f.Context(f.A.Admin);
        // Fica na pagina do assistente, com quem ligou, e nao entre as conexoes da pessoa.
        var key = Assert.Single((await Assistants(admin, f.A.Admin).GetAsync(Urls.AssistantMcp)).Keys);
        Assert.Equal(("Assistente a", "Voluntario a"), (key.UserName, key.ConnectedByName));
        Assert.DoesNotContain(await Keys(admin, f.A.Admin).ListMineAsync(), k => k.Id == key.Id);
        Assert.Contains(await Keys(admin, f.A.Admin).ListNucleoAsync(), k => k.Id == key.Id);
    }

    [Theory]
    [InlineData("perfil")]
    [InlineData("desativado")]
    public async Task TheConnectionFallsWithTheAdminWhoMadeIt(string change)
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await CreateKeyAsync(f, f.A);
        Assert.NotNull(await ValidateAsync(f, token));

        await using (var db = f.SystemContext())
        {
            var admin = await db.Users.FirstAsync(u => u.Id == f.A.AdminUserId);
            if (change == "perfil") admin.Role = UserRole.Coordenador;
            else
            {
                await Keys(db, f.A.Admin).OnAccessDeactivatedAsync(db, admin.Id, null);
                admin.Deactivate();
            }
            await db.SaveChangesAsync();
        }
        Assert.Null(await ValidateAsync(f, token));

        // Reativar o acesso nao traz a conexao de volta.
        if (change == "desativado")
        {
            await using var db = f.SystemContext();
            (await db.Users.FirstAsync(u => u.Id == f.A.AdminUserId)).IsActive = true;
            await db.SaveChangesAsync();
            Assert.Null(await ValidateAsync(f, token));
        }
    }

    [Fact]
    public async Task LoginConnectsAsTheAssistantWhenTheAdminChoosesIt()
    {
        var f = await TwoNucleos.CreateAsync();
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        OAuthService Service(EsfDbContext db, ICurrentUser user) => new(db, user, Options.Create(Settings));

        string clientId;
        await using (var db = f.Context(TestUser.Anonymous))
            clientId = (await Service(db, TestUser.Anonymous).RegisterClientAsync(new OAuthRegistrationRequest
            {
                RedirectUris = new() { Redirect }, ClientName = "Claude"
            })).ClientId;

        OAuthDecisionRequest Request(string resource) => new()
        {
            ResponseType = "code", ClientId = clientId, RedirectUri = Redirect, CodeChallenge = challenge,
            CodeChallengeMethod = "S256", Resource = resource, Approve = true,
            GrantedScope = AiKeyScope.LeituraEscrita, AsAssistant = true
        };

        string code;
        await using (var db = f.Context(f.A.Admin))
        {
            var info = await Service(db, f.A.Admin).CheckAsync(Request(Urls.AssistantMcp), Urls);
            Assert.Equal(("Assistente a", true), (info.AssistantName, info.SuggestsAssistant));
            Assert.False((await Service(db, f.A.Admin).CheckAsync(Request(Urls.Mcp), Urls)).SuggestsAssistant);
            var back = await Service(db, f.A.Admin).DecideAsync(Request(Urls.AssistantMcp), Urls);
            code = QueryHelpers.ParseQuery(new Uri(back.RedirectTo).Query)["code"].ToString();
        }

        // Quem nao e administrador nao ve a opcao nem consegue pedir.
        var member = new TestUser { Id = f.A.AdminUserId, Name = "Membro", Role = UserRole.Usuario, OrganizationId = f.A.OrganizationId };
        await using (var db = f.Context(member))
        {
            Assert.Null((await Service(db, member).CheckAsync(Request(Urls.Mcp), Urls)).AssistantName);
            await Assert.ThrowsAsync<AppException>(() => Service(db, member).DecideAsync(Request(Urls.Mcp), Urls));
        }

        OAuthTokenResponse tokens;
        await using (var db = f.Context(TestUser.Anonymous))
            tokens = await Service(db, TestUser.Anonymous).TokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["code"] = code, ["client_id"] = clientId,
                ["redirect_uri"] = Redirect, ["code_verifier"] = verifier, ["resource"] = Urls.AssistantMcp
            }, Urls);
        Assert.True(McpAccess.From(await ValidateAsync(f, tokens.AccessToken)).IsAssistant);

        // Deixou de ser administrador: nem o token vale, nem da para renovar.
        await using (var db = f.SystemContext())
        {
            (await db.Users.FirstAsync(u => u.Id == f.A.AdminUserId)).Role = UserRole.Coordenador;
            await db.SaveChangesAsync();
        }
        Assert.Null(await ValidateAsync(f, tokens.AccessToken));
        await using (var db = f.Context(TestUser.Anonymous))
            await Assert.ThrowsAsync<OAuthException>(() => Service(db, TestUser.Anonymous).TokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token", ["refresh_token"] = tokens.RefreshToken!, ["client_id"] = clientId
            }, Urls));
    }

    [Fact]
    public async Task ItSignsWithItsOwnNameAndTheAdminIsWarnedToo()
    {
        var f = await TwoNucleos.CreateAsync();
        var assistant = await AsAssistantAsync(f, f.A);
        await using var db = f.AuditedContext(assistant);
        var tools = McpWriteToolsTests.WriteTools(db, assistant, isAssistant: true);

        var comment = await tools.ComentarTarefa(f.A.ActivityId, "Consegue terminar até sexta?");
        Assert.Equal("Assistente a (IA)", comment.Autor);
        // A tarefa e do administrador que ligou a IA: pela conta dele, ele nao receberia o aviso.
        var notice = Assert.Single(await db.Notifications
            .Where(n => n.VolunteerId == f.A.VolunteerId && n.Type == NotificationType.ActivityCommented).ToListAsync());
        Assert.StartsWith("Assistente a (IA) comentou em", notice.Message);

        var task = await tools.CriarTarefa("Revisar os posts", f.A.ProjectId, responsavelId: f.A.VolunteerId);
        var entry = await db.AuditEntries.FirstAsync(e => e.EntityId == task.Id);
        Assert.Equal(("Assistente a", "Claude"), (entry.UserName, entry.Via));
    }

    [Fact]
    public async Task ItDoesNotRepeatOpenTasksNorChargesWithoutAnswer()
    {
        var f = await TwoNucleos.CreateAsync();
        var assistant = await AsAssistantAsync(f, f.A);
        await using var db = f.Context(assistant);
        var tools = McpWriteToolsTests.WriteTools(db, assistant, isAssistant: true);

        var first = await tools.CriarTarefa("Revisão dos posts", setor: "Projetos");
        var repeated = await Assert.ThrowsAsync<McpException>(() => tools.CriarTarefa(" revisao dos POSTS ", setor: "Projetos"));
        Assert.Contains(first.Id.ToString(), repeated.Message);
        // Noutro lugar, ou depois de concluida (a do mes seguinte), pode.
        await tools.CriarTarefa("Revisão dos posts", f.A.ProjectId);
        await tools.MudarSituacaoDaTarefa(first.Id, ActivityStatus.Concluida);
        await tools.CriarTarefa("Revisão dos posts", setor: "Projetos");

        await tools.ComentarTarefa(f.A.ActivityId, "Consegue até sexta?");
        await Assert.ThrowsAsync<McpException>(() => tools.ComentarTarefa(f.A.ActivityId, "E aí?"));
        db.ActivityComments.Add(new ActivityComment
        {
            ActivityId = f.A.ActivityId, Text = "Consigo", AuthorUserId = f.A.AdminUserId, CreatedAt = DateTime.UtcNow.AddSeconds(1)
        });
        await db.SaveChangesAsync();
        await tools.ComentarTarefa(f.A.ActivityId, "Combinado");

        // Cobranca de ontem sem resposta: hoje pode lembrar de novo.
        foreach (var comment in await db.ActivityComments.Where(c => c.ActivityId == f.A.ActivityId).ToListAsync())
            comment.CreatedAt = comment.CreatedAt.AddDays(-1);
        await db.SaveChangesAsync();
        await tools.ComentarTarefa(f.A.ActivityId, "Bom dia, conseguiu?");

        // As travas sao do agente sozinho: a IA de uma pessoa segue o que ela pedir.
        var person = McpWriteToolsTests.WriteTools(db, f.A.Admin);
        await person.CriarTarefa("Igual", f.A.ProjectId);
        await person.CriarTarefa("Igual", f.A.ProjectId);
    }

    [Fact]
    public async Task ItReadsTheGuidelinesOfItsNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var db = f.Context(f.A.Admin))
            await Assistants(db, f.A.Admin).SaveAsync(new UpdateAiAssistantRequest { Guidelines = "Só a Comunicação." });

        var assistant = await AsAssistantAsync(f, f.A);
        await using (var db = f.Context(assistant))
        {
            var guidelines = await McpReadToolsTests.ReadTools(db, assistant, isAssistant: true).MinhasOrientacoes();
            Assert.Equal(("Assistente a", "Nucleo A", "Só a Comunicação.", Mapping.Today),
                (guidelines.Nome, guidelines.Nucleo, guidelines.OrientacoesDoNucleo, guidelines.Hoje));
            Assert.NotEmpty(guidelines.Regras);
        }

        var other = await AsAssistantAsync(f, f.B);
        await using (var db = f.Context(other))
            Assert.Contains("não escreveu orientações",
                (await McpReadToolsTests.ReadTools(db, other, isAssistant: true).MinhasOrientacoes()).OrientacoesDoNucleo);

        // Na conexao de uma pessoa, nao ha orientacoes: a IA segue a pessoa.
        await using var personDb = f.Context(f.A.Admin);
        await Assert.ThrowsAsync<McpException>(() => McpReadToolsTests.ReadTools(personDb, f.A.Admin).MinhasOrientacoes());
    }
}
