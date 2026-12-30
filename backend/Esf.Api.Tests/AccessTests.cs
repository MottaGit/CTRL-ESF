using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>O acesso usa o nome e o e-mail do cadastro do voluntario; em Acessos so mudam perfil e situacao.</summary>
public class AccessTests
{
    private static FileStorageService Storage(EsfDbContext db) => new(db, Options.Create(new StorageOptions()));

    private static UpdateVolunteerRequest Request(string name, string? email) => new()
    {
        Name = name,
        Email = email,
        Status = VolunteerStatus.Ativo
    };

    [Fact]
    public async Task EditingTheVolunteerChangesNameAndLogin()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var volunteers = new VolunteerService(db, Storage(db), new NotificationService(db, f.A.Admin), [], f.A.Admin);

        await volunteers.UpdateAsync(f.A.VolunteerId, Request("Nome Novo", "novo.a@teste.org"));
        var user = await db.Users.SingleAsync(u => u.Id == f.A.AdminUserId);
        Assert.Equal("Nome Novo", user.Name);
        Assert.Equal("novo.a@teste.org", user.Email);

        // O login de outra pessoa (mesmo de outro nucleo) nao pode ser usado, nem o e-mail em branco.
        await Assert.ThrowsAsync<AppException>(() => volunteers.UpdateAsync(f.A.VolunteerId, Request("Nome Novo", "admin.b@teste.org")));
        await Assert.ThrowsAsync<AppException>(() => volunteers.UpdateAsync(f.A.VolunteerId, Request("Nome Novo", null)));
    }

    [Fact]
    public async Task AccessEditChangesOnlyRoleAndSituation()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var system = f.SystemContext())
        {
            var other = new Domain.Entities.User
            {
                OrganizationId = f.A.OrganizationId,
                Name = "Conta antiga",
                Email = "antiga.a@teste.org",
                PasswordHash = "x",
                Role = UserRole.Usuario
            };
            system.Users.Add(other);
            await system.SaveChangesAsync();
        }

        await using var db = f.Context(f.A.Admin);
        var users = new UserService(db, []);
        var old = await db.Users.SingleAsync(u => u.Email == "antiga.a@teste.org");

        var updated = await users.UpdateAsync(old.Id, new UpdateUserRequest { Role = UserRole.Coordenador, IsActive = true }, f.A.AdminUserId);
        Assert.Equal(UserRole.Coordenador, updated.Role);
        Assert.Equal("Conta antiga", updated.Name);

        // Acesso antigo ligado a um voluntario (sem acesso): passa a usar o nome e o e-mail dele.
        var free = await db.Volunteers.SingleAsync(v => v.Email == "sem.acesso.a@teste.org");
        updated = await users.UpdateAsync(old.Id, new UpdateUserRequest { Role = UserRole.Coordenador, IsActive = true, VolunteerId = free.Id }, f.A.AdminUserId);
        Assert.Equal(free.Name, updated.Name);
        Assert.Equal("sem.acesso.a@teste.org", updated.Email);
    }

    [Fact]
    public async Task CoordinatorGivesAccessButNeverToOrForAnAdministrator()
    {
        var f = await TwoNucleos.CreateAsync();
        var coordinator = new TestUser { Id = Guid.NewGuid(), Name = "Coord", Role = UserRole.Coordenador, OrganizationId = f.A.OrganizationId };
        await using var db = f.Context(coordinator);
        var jwt = new JwtTokenService(Options.Create(new JwtOptions
        {
            Key = new string('k', 40), Issuer = "teste", Audience = "teste", ExpiresMinutes = 60
        }));
        var access = new AccessService(db, jwt, coordinator);

        // O perfil de administrador, nao; usuario, sim.
        await Assert.ThrowsAsync<AppException>(() => access.GrantFromNucleoAsync(f.A.VolunteerWithoutAccessId, UserRole.Administrador));
        var link = await access.GrantFromNucleoAsync(f.A.VolunteerWithoutAccessId, UserRole.Usuario);

        // Link novo para esse usuario, sim; para o administrador do nucleo (criaria a senha dele), nao.
        await access.NewLinkFromNucleoAsync(link.UserId);
        await Assert.ThrowsAsync<AppException>(() => access.NewLinkFromNucleoAsync(f.A.AdminUserId));

        // O cadastro mostra ate quando o link vale (o anterior foi anulado pelo novo).
        var volunteer = await new VolunteerService(db, Storage(db), new NotificationService(db, coordinator), [])
            .GetAsync(f.A.VolunteerWithoutAccessId);
        Assert.True(volunteer.Access!.Pending);
        Assert.NotNull(volunteer.Access.LinkExpiresAt);
        Assert.Single(await db.AccessLinks.Where(l => l.UserId == link.UserId).ToListAsync());
    }

    /// <summary>
    /// Com o link se cria a senha da pessoa, entao ele so sai para quem nao tem permissao que falta a quem gera: o
    /// coordenador nao vira recrutamento, e o administrador do nucleo nao vira gestao nacional.
    /// </summary>
    [Theory]
    [InlineData(UserRole.Coordenador, true, false, false)]
    [InlineData(UserRole.Coordenador, false, true, false)]
    [InlineData(UserRole.Coordenador, false, false, true)]
    [InlineData(UserRole.Administrador, true, false, true)]
    [InlineData(UserRole.Administrador, false, true, false)]
    public async Task ALinkNeverGivesMorePermissionThanItsAuthorHas(UserRole author, bool recruits, bool national, bool allowed)
    {
        var f = await TwoNucleos.CreateAsync();
        Guid userId;
        await using (var system = f.SystemContext())
        {
            var user = new Domain.Entities.User
            {
                OrganizationId = f.A.OrganizationId, Name = "Sem acesso a", Email = "sem.acesso.a@teste.org",
                Role = UserRole.Usuario, CanRecruit = recruits, IsNational = national,
                VolunteerId = f.A.VolunteerWithoutAccessId
            };
            system.Users.Add(user);
            await system.SaveChangesAsync();
            userId = user.Id;
        }

        var current = new TestUser { Id = Guid.NewGuid(), Name = "Quem gera", Role = author, OrganizationId = f.A.OrganizationId };
        await using var db = f.Context(current);
        var access = new AccessService(db, new JwtTokenService(Options.Create(new JwtOptions { Key = new string('k', 40) })), current);

        var batch = Assert.Single(await access.GrantManyFromNucleoAsync([f.A.VolunteerWithoutAccessId], UserRole.Usuario));
        Assert.Equal(allowed, batch.Link is not null);
        if (allowed) await access.NewLinkFromNucleoAsync(userId);
        else await Assert.ThrowsAsync<AppException>(() => access.NewLinkFromNucleoAsync(userId));
    }

    [Fact]
    public async Task ManyVolunteersGetAccessAtOnceAndEachProblemStaysInItsOwnLine()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid noEmail, repeated, fromOtherNucleo;
        await using (var system = f.SystemContext())
        {
            Domain.Entities.Volunteer New(string name, string? email) =>
                new() { OrganizationId = f.A.OrganizationId, Name = name, Email = email };
            var people = new[] { New("Sem e-mail", null), New("Mesmo e-mail", "SEM.acesso.a@teste.org"), New("Login em B", f.B.AdminEmail) };
            system.Volunteers.AddRange(people);
            await system.SaveChangesAsync();
            (noEmail, repeated, fromOtherNucleo) = (people[0].Id, people[1].Id, people[2].Id);
        }

        var coordinator = new TestUser { Id = Guid.NewGuid(), Name = "Coord", Role = UserRole.Coordenador, OrganizationId = f.A.OrganizationId };
        await using var db = f.Context(coordinator);
        var access = new AccessService(db, new JwtTokenService(Options.Create(new JwtOptions { Key = new string('k', 40) })), coordinator);

        await Assert.ThrowsAsync<AppException>(() =>
            access.GrantManyFromNucleoAsync([f.A.VolunteerWithoutAccessId], UserRole.Administrador));

        var ids = new[] { f.A.VolunteerWithoutAccessId, noEmail, repeated, fromOtherNucleo, f.A.VolunteerId, f.B.VolunteerWithoutAccessId };
        var result = (await access.GrantManyFromNucleoAsync(ids, UserRole.Coordenador)).ToDictionary(r => r.VolunteerId);

        // So o primeiro sai: sem e-mail, e-mail repetido (na lista e em outro nucleo), quem ja usa e quem e de outro nucleo, nao.
        var link = result[f.A.VolunteerWithoutAccessId].Link!;
        Assert.Equal(ids.Length, result.Count);
        Assert.All(ids.Skip(1), id => Assert.True(result[id].Link is null && result[id].Error!.Length > 0));
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == link.UserId);
        Assert.Equal((UserRole.Coordenador, f.A.VolunteerWithoutAccessId), (user.Role, user.VolunteerId!.Value));

        // De novo: quem ainda nao entrou recebe outro link (o anterior deixa de valer) e fica com o perfil que tinha.
        var again = Assert.Single(await access.GrantManyFromNucleoAsync([f.A.VolunteerWithoutAccessId], UserRole.Usuario));
        Assert.NotEqual(link.Token, again.Link!.Token);
        await Assert.ThrowsAsync<AppException>(() => access.GetInfoAsync(link.Token));
        Assert.True((await access.GetInfoAsync(again.Link.Token)).FirstAccess);
        Assert.Equal(UserRole.Coordenador, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == link.UserId)).Role);
    }
}
