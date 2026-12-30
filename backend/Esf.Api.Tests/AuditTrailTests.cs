using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>Historico de alteracoes: o que e acompanhado existe mesmo, e a troca de setor da pessoa aparece.</summary>
public class AuditTrailTests
{
    private static VolunteerService Volunteers(EsfDbContext db, ICurrentUser user) =>
        new(db, new FileStorageService(db, Options.Create(new StorageOptions())), new NotificationService(db, user), [], user);

    private static SaveVolunteerRequest Form(string name, string email, Guid? sectorId) =>
        new() { Name = name, Email = email, Status = VolunteerStatus.Ativo, SectorId = sectorId };

    /// <summary>
    /// Os campos sao escritos pelo nome: quando a coluna muda de nome e a lista nao, a mudanca some do historico sem
    /// erro nenhum (foi o que houve com o setor do voluntario, de Sector para SectorId).
    /// </summary>
    [Fact]
    public async Task EveryTrackedFieldExists()
    {
        await using var db = (await TwoNucleos.CreateAsync()).SystemContext();

        var missing = AuditTrail.Fields.SelectMany(t => t.Value.Keys.Select(field => (Type: t.Key, Field: field)))
            .Concat(AuditTrail.MaskedFields.SelectMany(t => t.Value.Select(field => (Type: t.Key, Field: field))))
            .Where(x => db.Model.FindEntityType(x.Type)?.FindProperty(x.Field) is null)
            .Select(x => $"{x.Type.Name}.{x.Field}");

        Assert.Empty(missing);
    }

    [Fact]
    public async Task ChangingTheSectorOfAVolunteerIsInTheHistory()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.AuditedContext(f.A.Admin);
        var finances = (await new SectorService(db).CreateAsync(new SaveSectorRequest { Name = "Financeiro", Color = "blue" })).Id;

        await Volunteers(db, f.A.Admin).UpdateAsync(f.A.VolunteerId, Form("Voluntario a", "voluntario.a@teste.org", finances));

        var rows = await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityId == f.A.VolunteerId && e.Action == AuditAction.Updated).ToListAsync();
        var entry = Assert.Single(await new AuditService(db).ToDtosAsync(rows));
        Assert.Contains(new AuditChange("Setor", "Projetos", "Financeiro"), entry.Changes);
    }

    [Fact]
    public async Task VolunteerOnlyGetsASectorOfTheNucleo()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var volunteers = Volunteers(db, f.A.Admin);

        foreach (var sector in new[] { f.B.SectorId, Guid.NewGuid() })
        {
            await Assert.ThrowsAsync<AppException>(() => volunteers.CreateAsync(Form("Pessoa nova", "nova@teste.org", sector)));
            await Assert.ThrowsAsync<AppException>(() => volunteers.UpdateAsync(f.A.VolunteerId, Form("Voluntario a", "voluntario.a@teste.org", sector)));
        }

        Assert.Equal(f.A.SectorId, (await volunteers.CreateAsync(Form("Pessoa nova", "nova@teste.org", f.A.SectorId))).Sector?.Id);
        Assert.Null((await volunteers.UpdateAsync(f.A.VolunteerId, Form("Voluntario a", "voluntario.a@teste.org", null))).Sector);
    }
}
