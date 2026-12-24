using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>O que a politica de privacidade promete: quem ve as observacoes, o contato dos nucleos e a anonimizacao.</summary>
public class PrivacyTests
{
    private static VolunteerService Volunteers(EsfDbContext db, ICurrentUser user) =>
        new(db, new FileStorageService(db, Options.Create(new StorageOptions())), new NotificationService(db, user), [], user,
            [new ApplicationService(db, user)]);

    /// <summary>Um acesso de usuario para o voluntario que ainda nao tem, e observacoes nos dois voluntarios do nucleo.</summary>
    private static async Task<TestUser> MemberAsync(TwoNucleos f)
    {
        await using var db = f.SystemContext();
        var user = new User
        {
            OrganizationId = f.A.OrganizationId, Name = "Sem acesso a", Email = "sem.acesso.a@teste.org", PasswordHash = "x",
            Role = UserRole.Usuario, VolunteerId = f.A.VolunteerWithoutAccessId
        };
        db.Users.Add(user);
        foreach (var volunteer in await db.Volunteers.Where(v => v.OrganizationId == f.A.OrganizationId).ToListAsync())
            volunteer.Notes = $"Sobre {volunteer.Name}";
        await db.SaveChangesAsync();
        return new TestUser { Id = user.Id, Name = user.Name, Role = UserRole.Usuario, OrganizationId = f.A.OrganizationId };
    }

    [Fact]
    public async Task NotesAreOnlyForTheCoordinationAndForThePerson()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f);

        await using (var db = f.Context(member))
        {
            var list = await Volunteers(db, member).ListAsync(null, false, null);
            Assert.Null(list.Single(v => v.Id == f.A.VolunteerId).Notes);
            Assert.Equal("Sobre Sem acesso a", list.Single(v => v.Id == f.A.VolunteerWithoutAccessId).Notes);
            Assert.Null((await Volunteers(db, member).GetAsync(f.A.VolunteerId)).Notes);
            Assert.NotNull((await Volunteers(db, member).GetAsync(f.A.VolunteerWithoutAccessId)).Notes);
        }

        var coordinator = new TestUser { Id = Guid.NewGuid(), Role = UserRole.Coordenador, OrganizationId = f.A.OrganizationId };
        await using (var db = f.Context(coordinator))
        {
            Assert.All(await Volunteers(db, coordinator).ListAsync(null, false, null), v => Assert.NotNull(v.Notes));
            Assert.NotNull((await Volunteers(db, coordinator).GetAsync(f.A.VolunteerId)).Notes);
        }
    }

    [Fact]
    public async Task AnyoneSeesWhoAnswersForTheDataOfEachNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var db = f.SystemContext())
        {
            (await db.Organizations.SingleAsync(o => o.Id == f.A.OrganizationId)).Email = "contato.a@teste.org";
            await db.SaveChangesAsync();
        }

        await using var anonymous = f.Context(TestUser.Anonymous);
        var contacts = await new OrganizationService(anonymous,
            new FileStorageService(anonymous, Options.Create(new StorageOptions()))).ListContactsAsync();
        Assert.Equal(["Nucleo A", "Nucleo B"], contacts.Select(c => c.Name));
        Assert.Equal("contato.a@teste.org", contacts[0].Email);
    }

    [Fact]
    public async Task ErasingAPersonErasesTheApplicationTheyEnteredWith()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var application = new VolunteerApplication
        {
            Code = "ESF-TESTE", Name = "Sem acesso a", Email = "sem.acesso.a@teste.org", Phone = "(51) 99999-0000",
            Instagram = "semacesso", Stage = ApplicationStage.Aprovada, VolunteerId = f.A.VolunteerWithoutAccessId
        };
        application.Events.Add(new VolunteerApplicationEvent { Stage = ApplicationStage.Aprovada, Note = "Conversa boa" });
        // A mesma pessoa ja tinha se inscrito antes; e cuidou da candidatura de outra, que continua.
        var before = new VolunteerApplication
        {
            Code = "ESF-ANTES", Name = "Sem acesso a", Email = "SEM.acesso.a@teste.org", Stage = ApplicationStage.Triagem
        };
        var someoneElse = new VolunteerApplication
        {
            Code = "ESF-OUTRA", Name = "Outra pessoa", Email = "outra@teste.org", Stage = ApplicationStage.Triagem
        };
        var userId = Guid.NewGuid();
        someoneElse.Events.Add(new VolunteerApplicationEvent
        {
            Stage = ApplicationStage.Triagem, Note = "Ligar", ByUserId = userId, ByName = "Sem acesso a"
        });
        db.VolunteerApplications.AddRange(application, before, someoneElse);
        await db.SaveChangesAsync();

        await new ApplicationService(db, f.A.Admin).OnVolunteerAnonymizedAsync(db,
            new AnonymizedVolunteer(f.A.VolunteerWithoutAccessId, "sem.acesso.a@teste.org", [userId], "Voluntário removido"));
        await db.SaveChangesAsync();

        var older = await db.VolunteerApplications.AsNoTracking().SingleAsync(a => a.Id == before.Id);
        Assert.Equal(("Candidatura anonimizada", null, ApplicationStage.NaoAprovada), (older.Name, older.Email, older.Stage));
        var other = await db.VolunteerApplications.AsNoTracking().Include(a => a.Events).SingleAsync(a => a.Id == someoneElse.Id);
        Assert.Equal(("Outra pessoa", null), (other.Name, other.AnonymizedAt));
        Assert.Equal(("Voluntário removido", "Ligar"), (Assert.Single(other.Events).ByName, other.Events.Single().Note));

        var stored = await db.VolunteerApplications.AsNoTracking().Include(a => a.Events).SingleAsync(a => a.Id == application.Id);
        Assert.Equal(("Candidatura anonimizada", null, null, null), (stored.Name, stored.Email, stored.Phone, stored.Instagram));
        Assert.NotNull(stored.AnonymizedAt);
        Assert.Null(Assert.Single(stored.Events).Note);
    }

    /// <summary>
    /// Excluir de vez (so pela API) leva a mesma coisa que a anonimizacao: a candidatura, e o acesso, que antes seguia
    /// ativo sem cadastro.
    /// </summary>
    [Fact]
    public async Task DeletingAPersonAlsoErasesTheAccessAndTheApplication()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f);
        await using (var db = f.Context(f.A.Admin))
        {
            db.VolunteerApplications.Add(new VolunteerApplication
            {
                Code = "ESF-TESTE", Name = "Sem acesso a", Email = "sem.acesso.a@teste.org",
                Stage = ApplicationStage.Aprovada, VolunteerId = f.A.VolunteerWithoutAccessId
            });
            // Um acesso antigo da pessoa, ja excluido, deixou o nome dela no historico; o de quem continua fica.
            db.AuditEntries.AddRange(
                new AuditEntry
                {
                    OrganizationId = f.A.OrganizationId, UserId = Guid.NewGuid(), UserName = "Sem acesso a",
                    EntityType = "Tarefa", EntityLabel = "Antiga"
                },
                new AuditEntry
                {
                    OrganizationId = f.A.OrganizationId, UserId = f.A.AdminUserId, UserName = "Admin",
                    EntityType = "Tarefa", EntityLabel = "Outra"
                });
            await db.SaveChangesAsync();
            await Volunteers(db, f.A.Admin).DeleteAsync(f.A.VolunteerWithoutAccessId);
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == member.Id);
            Assert.Equal((false, "Voluntário removido"), (user.IsActive, user.Name));
            Assert.Equal("Candidatura anonimizada", (await db.VolunteerApplications.SingleAsync(a => a.Code == "ESF-TESTE")).Name);
            var names = await db.AuditEntries.Select(e => e.UserName).ToListAsync();
            Assert.Contains("Voluntário removido", names);
            Assert.Contains("Admin", names);
            Assert.DoesNotContain("Sem acesso a", names);
        }
    }

    [Fact]
    public async Task OldNotificationsGoAwayEvenForWhoNeverOpensThem()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.SystemContext();
        var before = await db.Notifications.CountAsync();
        Notification Aged(int days, bool read) => new()
        {
            VolunteerId = f.A.VolunteerId, Message = "Aviso", CreatedAt = DateTime.UtcNow.AddDays(-days),
            ReadAt = read ? DateTime.UtcNow : null
        };
        db.Notifications.AddRange(Aged(61, false), Aged(31, true), Aged(59, false), Aged(29, true));
        await db.SaveChangesAsync();

        Assert.Equal(2, await NotificationService.DeleteExpiredAsync(db, DateTime.UtcNow));
        Assert.Equal(before + 2, await db.Notifications.CountAsync());
    }

    /// <summary>A anonimizacao apaga os avisos com ExecuteDelete, que o banco em memoria nao roda.</summary>
    [PostgresFact]
    public async Task AnAnonymizedPersonCannotEnterAndDisappearsFromTheHistory()
    {
        var f = await TwoNucleos.CreateAsync();
        var member = await MemberAsync(f);
        await using (var db = f.AuditedContext(member))
        {
            db.Activities.Add(new Activity
            {
                ProjectId = f.A.ProjectId, Title = "Feita por quem saiu", Status = ActivityStatus.AFazer, Priority = ActivityPriority.Media
            });
            await db.SaveChangesAsync();
        }

        await using (var db = f.AuditedContext(f.A.Admin))
            await Volunteers(db, f.A.Admin).AnonymizeAsync(f.A.VolunteerWithoutAccessId);

        await using (var db = f.Context(f.A.Admin))
        {
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == member.Id);
            Assert.False(user.IsActive);
            Assert.Equal(("Voluntário removido", string.Empty), (user.Name, user.PasswordHash));
            Assert.DoesNotContain("sem.acesso", user.Email);
            Assert.DoesNotContain(await new UserService(db, []).ListAsync(), u => u.Id == member.Id);

            var rows = await db.AuditEntries.AsNoTracking().ToListAsync();
            Assert.All(rows, r => Assert.DoesNotContain("sem.acesso", r.Changes ?? string.Empty));
            var shown = await new AuditService(db).ToDtosAsync(rows);
            Assert.All(shown, e => Assert.DoesNotContain("Sem acesso a", e.UserName + e.EntityLabel));
            Assert.Contains(shown, e => e.UserName == "Voluntário removido");
        }

        // Ninguem apaga o proprio cadastro com o acesso junto.
        await using (var db = f.Context(f.A.Admin))
            await Assert.ThrowsAsync<AppException>(() => Volunteers(db, f.A.Admin).AnonymizeAsync(f.A.VolunteerId));
    }
}
