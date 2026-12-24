using System.Security.Claims;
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
/// A sessao da tela conferida no banco a cada pedido (SessionValidation): desativar o acesso, trocar a senha e mudar o
/// perfil valem na hora, sem esperar o token vencer.
/// </summary>
public class SessionTests
{
    private const string NewPassword = "OutraSenha@1";

    private static JwtTokenService Jwt() => new(Options.Create(new JwtOptions
    {
        Key = new string('k', 40), Issuer = "teste", Audience = "teste", ExpiresMinutes = 60
    }));

    /// <summary>Quem o token de agora diz que e (o que o JwtBearer entrega depois de conferir a assinatura).</summary>
    private static async Task<ClaimsPrincipal> TokenAsync(TwoNucleos f, Guid userId)
    {
        await using var db = f.SystemContext();
        return new ClaimsPrincipal(new ClaimsIdentity(
            JwtTokenService.ClaimsOf(await db.Users.SingleAsync(u => u.Id == userId)), "teste"));
    }

    private static async Task<ClaimsPrincipal?> CheckAsync(TwoNucleos f, ClaimsPrincipal token)
    {
        await using var db = f.Context(TestUser.Anonymous);
        return await SessionValidation.ValidateAsync(db, token);
    }

    private static async Task ChangeAsync(TwoNucleos f, Guid userId, Action<User> change)
    {
        await using var db = f.SystemContext();
        change(await db.Users.SingleAsync(u => u.Id == userId));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AChangeOfRoleIsWorthInTheNextRequest()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await TokenAsync(f, f.A.AdminUserId);

        var principal = await CheckAsync(f, token);
        Assert.True(principal!.IsInRole(nameof(UserRole.Administrador)));
        Assert.Equal(f.A.OrganizationId.ToString(), principal.FindFirst(CurrentUser.OrganizationClaim)!.Value);

        await ChangeAsync(f, f.A.AdminUserId, u => u.Role = UserRole.Usuario);
        principal = await CheckAsync(f, token);
        Assert.True(principal!.IsInRole(nameof(UserRole.Usuario)));
        Assert.False(principal.IsInRole(nameof(UserRole.Administrador)));
    }

    [Fact]
    public async Task ADeactivatedAccessStopsAtOnceAndReactivatingDoesNotBringTheSessionBack()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await TokenAsync(f, f.A.AdminUserId);
        var other = new TestUser { Id = Guid.NewGuid(), Role = UserRole.Administrador, OrganizationId = f.A.OrganizationId };

        async Task SetActiveAsync(bool active)
        {
            await using var db = f.Context(other);
            await new UserService(db, []).UpdateAsync(f.A.AdminUserId,
                new UpdateUserRequest { Role = UserRole.Administrador, IsActive = active }, other.Id!.Value);
        }

        await SetActiveAsync(false);
        Assert.Null(await CheckAsync(f, token));
        await SetActiveAsync(true);
        Assert.Null(await CheckAsync(f, token));
        // Quem entra de novo recebe um token que vale.
        Assert.NotNull(await CheckAsync(f, await TokenAsync(f, f.A.AdminUserId)));
    }

    [Fact]
    public async Task ChangingThePasswordEndsTheOtherSessionsAndKeepsThisOne()
    {
        var f = await TwoNucleos.CreateAsync();
        var before = await TokenAsync(f, f.A.AdminUserId);

        LoginResponse login;
        await using (var db = f.Context(f.A.Admin))
            login = await new AuthService(db, Jwt()).ChangePasswordAsync(f.A.AdminUserId,
                new ChangePasswordRequest { CurrentPassword = TwoNucleos.Password, NewPassword = NewPassword });

        Assert.Null(await CheckAsync(f, before));
        var claims = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(login.Token).Claims;
        var now = await TokenAsync(f, f.A.AdminUserId);
        Assert.Equal(now.FindFirst(CurrentUser.SessionClaim)!.Value, claims.Single(c => c.Type == CurrentUser.SessionClaim).Value);
        Assert.NotNull(await CheckAsync(f, now));
    }

    [Fact]
    public async Task ANewPasswordByLinkAlsoEndsTheOpenSessions()
    {
        var f = await TwoNucleos.CreateAsync();
        var before = await TokenAsync(f, f.A.AdminUserId);
        AccessLinkDto link;
        await using (var db = f.Context(f.A.Admin))
            link = await new AccessService(db, Jwt(), f.A.Admin).NewLinkAsync(f.A.AdminUserId);
        // Gerar o link ainda nao encerra nada: a senha so muda quando a pessoa o usa.
        Assert.NotNull(await CheckAsync(f, before));

        await using (var db = f.Context(TestUser.Anonymous))
            await new AccessService(db, Jwt(), TestUser.Anonymous)
                .UseAsync(link.Token, new UseAccessLinkRequest { Password = NewPassword, AcceptTerms = true });
        Assert.Null(await CheckAsync(f, before));
    }

    [Fact]
    public async Task ATokenFromBeforeTheCheckKeepsWorkingUntilSomethingChanges()
    {
        var f = await TwoNucleos.CreateAsync();
        var full = await TokenAsync(f, f.A.AdminUserId);
        var old = new ClaimsPrincipal(new ClaimsIdentity(full.Claims.Where(c => c.Type != CurrentUser.SessionClaim), "teste"));

        Assert.NotNull(await CheckAsync(f, old));
        await ChangeAsync(f, f.A.AdminUserId, u => u.EndSessions());
        Assert.Null(await CheckAsync(f, old));
    }

    [Fact]
    public async Task ADeletedAccessOrAnAccountWithoutNucleoHasNoSession()
    {
        var f = await TwoNucleos.CreateAsync();
        Assert.Null(await CheckAsync(f, new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.Null(await CheckAsync(f, new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "teste"))));

        var national = new User
        {
            Name = "Nacional", Email = "nacional@teste.org", PasswordHash = "x", Role = UserRole.Usuario, IsNational = true
        };
        await using (var db = f.SystemContext())
        {
            db.Users.Add(national);
            await db.SaveChangesAsync();
        }
        var token = await TokenAsync(f, national.Id);
        Assert.NotNull((await CheckAsync(f, token))!.FindFirst(CurrentUser.NationalClaim));
        // Saiu da gestao nacional: a conta sem nucleo nao serve para mais nada.
        await ChangeAsync(f, national.Id, u => u.IsNational = false);
        Assert.Null(await CheckAsync(f, token));
    }
}
