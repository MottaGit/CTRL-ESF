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
/// "Entrar com Google": entra so quem ja tem acesso com aquele e-mail, e a conta Google da primeira vez e a unica que
/// serve depois.
/// </summary>
public class GoogleLoginTests
{
    private const string NewPassword = "OutraSenha@1";

    /// <summary>No lugar do Google: a credencial e o nome da conta combinada no teste.</summary>
    private sealed class FakeGoogle : IGoogleIdentity
    {
        private readonly Dictionary<string, GoogleAccount> _accounts = new();

        public FakeGoogle With(string credential, string subject, string email, string? hostedDomain = "teste.org")
        {
            _accounts[credential] = GoogleIdentity.Account(subject, email, hostedDomain);
            return this;
        }

        public Task<GoogleAccount?> VerifyAsync(string credential) => Task.FromResult(_accounts.GetValueOrDefault(credential));
    }

    private static JwtTokenService Jwt() => new(Options.Create(new JwtOptions
    {
        Key = new string('k', 40), Issuer = "teste", Audience = "teste", ExpiresMinutes = 60
    }));

    private static FileStorageService Storage(EsfDbContext db) => new(db, Options.Create(new StorageOptions()));

    private static async Task<LoginResponse> EnterAsync(TwoNucleos f, IGoogleIdentity? google, string credential)
    {
        await using var db = f.Context(TestUser.Anonymous);
        return await new AuthService(db, Jwt(), google).LoginWithGoogleAsync(credential);
    }

    private static async Task<AppException> RefusedAsync(TwoNucleos f, IGoogleIdentity? google, string credential, int status)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => EnterAsync(f, google, credential));
        Assert.Equal(status, error.StatusCode);
        return error;
    }

    private static async Task<User> UserAsync(TwoNucleos f, Guid id)
    {
        await using var db = f.SystemContext();
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }

    private static async Task ChangeAsync(TwoNucleos f, Guid id, Action<User> change)
    {
        await using var db = f.SystemContext();
        change(await db.Users.SingleAsync(u => u.Id == id));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task WhoAlreadyHasAccessEntersInTheirOwnNucleoAndKeepsThePassword()
    {
        var f = await TwoNucleos.CreateAsync();
        var google = new FakeGoogle().With("a", "1", "Admin.A@teste.org").With("b", "2", "admin.b@teste.org");

        Assert.Equal(f.A.OrganizationId, (await EnterAsync(f, google, "a")).User.OrganizationId);
        Assert.Equal(f.B.AdminUserId, (await EnterAsync(f, google, "b")).User.Id);
        Assert.Equal("1", (await UserAsync(f, f.A.AdminUserId)).GoogleSubject);

        // As duas formas continuam valendo.
        await using var db = f.Context(TestUser.Anonymous);
        var login = await new AuthService(db, Jwt()).LoginAsync(new LoginRequest { Email = "admin.a@teste.org", Password = TwoNucleos.Password });
        Assert.Equal(f.A.AdminUserId, login.User.Id);
    }

    [Fact]
    public async Task NobodyEntersWithoutAnActiveAccessAndNoneIsCreated()
    {
        var f = await TwoNucleos.CreateAsync();
        // Voluntario do nucleo, mas sem acesso dado pela coordenacao.
        var google = new FakeGoogle().With("sem", "1", "sem.acesso.a@teste.org").With("a", "2", "admin.a@teste.org");
        int before;
        await using (var db = f.SystemContext()) before = await db.Users.CountAsync();

        var error = await RefusedAsync(f, google, "sem", StatusCodes.Status403Forbidden);
        Assert.Contains("sem.acesso.a@teste.org", error.Message);
        await RefusedAsync(f, google, "invalida", StatusCodes.Status401Unauthorized);
        await RefusedAsync(f, null, "a", StatusCodes.Status400BadRequest);

        await ChangeAsync(f, f.A.AdminUserId, u => u.Deactivate());
        await RefusedAsync(f, google, "a", StatusCodes.Status403Forbidden);

        await using (var db = f.SystemContext()) Assert.Equal(before, await db.Users.CountAsync());
        Assert.Null((await UserAsync(f, f.A.AdminUserId)).GoogleSubject);
    }

    [Fact]
    public async Task AnotherGoogleAccountWithTheSameEmailIsRefusedUntilANewLinkIsUsed()
    {
        var f = await TwoNucleos.CreateAsync();
        var google = new FakeGoogle().With("primeira", "1", "admin.a@teste.org").With("outra", "2", "admin.a@teste.org");
        await EnterAsync(f, google, "primeira");
        await RefusedAsync(f, google, "outra", StatusCodes.Status403Forbidden);

        AccessLinkDto link;
        await using (var db = f.Context(f.A.Admin))
            link = await new AccessService(db, Jwt(), f.A.Admin).NewLinkAsync(f.A.AdminUserId);
        await using (var db = f.Context(TestUser.Anonymous))
            await new AccessService(db, Jwt(), TestUser.Anonymous)
                .UseAsync(link.Token, new UseAccessLinkRequest { Password = NewPassword, AcceptTerms = true });

        await EnterAsync(f, google, "outra");
        await RefusedAsync(f, google, "primeira", StatusCodes.Status403Forbidden);
    }

    /// <summary>Conta Google com e-mail de outro servico: o Google nao garante de quem ele e hoje.</summary>
    [Theory]
    [InlineData("alguem@gmail.com", null, true)]
    [InlineData("alguem@esf.org.br", "esf.org.br", true)]
    [InlineData("alguem@hotmail.com", null, false)]
    [InlineData("alguem@gmail.com.exemplo.org", null, false)]
    public async Task OnlyAnEmailThatGoogleAnswersForOpensTheAccess(string email, string? hostedDomain, bool allowed)
    {
        var f = await TwoNucleos.CreateAsync();
        await ChangeAsync(f, f.A.AdminUserId, u => u.ChangeEmail(email));
        var google = new FakeGoogle().With("a", "1", email, hostedDomain);

        if (allowed) Assert.Equal(f.A.AdminUserId, (await EnterAsync(f, google, "a")).User.Id);
        else await RefusedAsync(f, google, "a", StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task TheFirstAccessCanBeByGoogleWithoutPasswordAndTheLinkStopsWorking()
    {
        var f = await TwoNucleos.CreateAsync();
        AccessLinkDto link;
        await using (var db = f.Context(f.A.Admin))
            link = await new AccessService(db, Jwt(), f.A.Admin).GrantFromNucleoAsync(f.A.VolunteerWithoutAccessId, UserRole.Usuario);

        var google = new FakeGoogle().With("novo", "9", "sem.acesso.a@teste.org");
        var login = await EnterAsync(f, google, "novo");
        // A politica ainda vai ser aceita na tela seguinte; o acesso ja nao esta "aguardando".
        Assert.True(login.User.TermsPending);
        Assert.False(login.User.PasswordPending);

        await using (var db = f.Context(TestUser.Anonymous))
        {
            var error = await Assert.ThrowsAsync<AppException>(() => new AccessService(db, Jwt(), TestUser.Anonymous).GetInfoAsync(link.Token));
            Assert.Equal(StatusCodes.Status410Gone, error.StatusCode);
            // Sem senha: a de e-mail e a troca explicam o caminho, em vez de dar erro no servidor.
            var auth = new AuthService(db, Jwt());
            Assert.Contains("Google", (await Assert.ThrowsAsync<AppException>(() =>
                auth.LoginAsync(new LoginRequest { Email = "sem.acesso.a@teste.org", Password = "x" }))).Message);
        }

        var self = new TestUser { Id = link.UserId, Role = UserRole.Usuario, OrganizationId = f.A.OrganizationId };
        await using (var db = f.Context(self))
            Assert.Contains("Google", (await Assert.ThrowsAsync<AppException>(() => new AuthService(db, Jwt()).ChangePasswordAsync(link.UserId,
                new ChangePasswordRequest { CurrentPassword = "x", NewPassword = NewPassword }))).Message);

        // Nas telas da coordenacao: quem ja entrou nao aparece como pendente nem recebe link no lote.
        await using (var db = f.Context(f.A.Admin))
        {
            Assert.False((await new UserService(db, []).ListAsync()).Single(u => u.Id == link.UserId).PasswordPending);
            var volunteers = new VolunteerService(db, Storage(db), new NotificationService(db, f.A.Admin), [], f.A.Admin);
            Assert.False((await volunteers.GetAsync(f.A.VolunteerWithoutAccessId)).Access!.Pending);
            Assert.False((await volunteers.ListAsync(null, false, null)).Single(v => v.Id == f.A.VolunteerWithoutAccessId).Access!.Pending);
            var batch = await new AccessService(db, Jwt(), f.A.Admin).GrantManyFromNucleoAsync([f.A.VolunteerWithoutAccessId], UserRole.Usuario);
            Assert.Equal("Já usa a plataforma.", Assert.Single(batch).Error);
        }
    }

    [Fact]
    public async Task ChangingTheEmailUnlinksTheGoogleAccount()
    {
        var f = await TwoNucleos.CreateAsync();
        var google = new FakeGoogle().With("antigo", "1", "admin.a@teste.org").With("novo", "2", "novo.a@teste.org");
        await EnterAsync(f, google, "antigo");

        await using (var db = f.Context(f.A.Admin))
            await new VolunteerService(db, Storage(db), new NotificationService(db, f.A.Admin), [], f.A.Admin)
                .UpdateAsync(f.A.VolunteerId, new SaveVolunteerRequest { Name = "Admin a", Email = "novo.a@teste.org", Status = VolunteerStatus.Ativo });

        await RefusedAsync(f, google, "antigo", StatusCodes.Status403Forbidden);
        Assert.Equal(f.A.AdminUserId, (await EnterAsync(f, google, "novo")).User.Id);
    }

    /// <summary>
    /// Com o Google, trocar o e-mail de um acesso pelo proprio seria entrar no lugar da pessoa: vale a regra do link.
    /// </summary>
    [Fact]
    public async Task NobodyTakesAStrongerAccessByChangingItsEmail()
    {
        var f = await TwoNucleos.CreateAsync();
        var coordinator = new TestUser { Id = Guid.NewGuid(), Name = "Coord", Role = UserRole.Coordenador, OrganizationId = f.A.OrganizationId };
        SaveVolunteerRequest With(string email) => new() { Name = "Admin a", Email = email, Status = VolunteerStatus.Ativo };

        await using (var db = f.Context(coordinator))
        {
            var volunteers = new VolunteerService(db, Storage(db), new NotificationService(db, coordinator), [], coordinator);
            var error = await Assert.ThrowsAsync<AppException>(() => volunteers.UpdateAsync(f.A.VolunteerId, With("coord.a@teste.org")));
            Assert.Equal(StatusCodes.Status403Forbidden, error.StatusCode);
        }
        Assert.Equal("admin.a@teste.org", (await UserAsync(f, f.A.AdminUserId)).Email);

        // Sem mexer no e-mail, a coordenacao continua editando o cadastro do administrador.
        await using (var db = f.Context(coordinator))
        {
            var current = (await db.Volunteers.AsNoTracking().SingleAsync(v => v.Id == f.A.VolunteerId)).Email!;
            await new VolunteerService(db, Storage(db), new NotificationService(db, coordinator), [], coordinator)
                .UpdateAsync(f.A.VolunteerId, With(current));
        }

        // O administrador do nucleo tambem nao troca o login de quem e da gestao nacional.
        await ChangeAsync(f, f.A.AdminUserId, u => u.IsNational = true);
        var admin = new TestUser { Id = Guid.NewGuid(), Role = UserRole.Administrador, OrganizationId = f.A.OrganizationId };
        await using (var db = f.Context(admin))
        {
            await Assert.ThrowsAsync<AppException>(() =>
                new VolunteerService(db, Storage(db), new NotificationService(db, admin), [], admin)
                    .UpdateAsync(f.A.VolunteerId, With("outro.a@teste.org")));
        }
        await using (var db = f.Context(admin))
        {
            await Assert.ThrowsAsync<AppException>(() => new UserService(db, []).UpdateAsync(f.A.AdminUserId,
                new UpdateUserRequest { Role = UserRole.Administrador, IsActive = true, VolunteerId = f.A.VolunteerWithoutAccessId }, admin.Id!.Value));
        }
    }

    /// <summary>A verificacao de verdade: o que nao foi assinado pelo Google nao passa (nem derruba o servidor).</summary>
    [Fact]
    public async Task ACredentialNotSignedByGoogleIsRefused()
    {
        var google = new GoogleIdentity(Options.Create(new GoogleLoginOptions { ClientId = "teste.apps.googleusercontent.com" }));
        Assert.Null(await google.VerifyAsync("nao-e-um-token"));
    }
}
