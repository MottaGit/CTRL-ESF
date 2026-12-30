using System.Text.Json;
using System.Text.Json.Serialization;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Programa, indicador, projeto e voluntario mudam so o campo que veio no pedido: quem salva com a tela aberta ha horas
/// nao desfaz o que outra pessoa mudou. Os pedidos passam pelo JSON, como na API, porque e o leitor dele que separa
/// "vazio" de "ausente".
/// </summary>
public class PartialUpdateTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    [Fact]
    public async Task ArchivingAProgramKeepsWhatSomeoneElseWrote()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var programs = new ProgramService(db);
        var before = await programs.GetAsync(f.A.ProgramId);

        await programs.UpdateAsync(f.A.ProgramId, Body<UpdateProgramRequest>(
            """{"name":"Nome novo","color":"green","description":"Constroi banheiros.","objective":"Saneamento.","audience":"Familias"}"""));
        var archived = await programs.UpdateAsync(f.A.ProgramId, Body<UpdateProgramRequest>("""{"status":"Arquivado"}"""));

        Assert.Equal(ProgramStatus.Arquivado, archived.Status);
        Assert.Equal(("Nome novo", before.Icon, "green"), (archived.Name, archived.Icon, archived.Color));
        Assert.Equal(("Constroi banheiros.", "Saneamento.", "Familias"),
            (archived.Description, archived.Objective, archived.Audience));

        // E quem salva a ficha depois nao reativa o programa; vazio apaga so aquele texto.
        var cleared = await programs.UpdateAsync(f.A.ProgramId, Body<UpdateProgramRequest>("""{"objective":null}"""));
        Assert.Equal(ProgramStatus.Arquivado, cleared.Status);
        Assert.Null(cleared.Objective);
        Assert.Equal("Constroi banheiros.", cleared.Description);
    }

    [Theory]
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":"   "}""")]
    [InlineData("""{"status":null}""")]
    public async Task ProgramNeverLosesItsNameOrStatus(string json)
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);

        await Assert.ThrowsAsync<AppException>(() =>
            new ProgramService(db).UpdateAsync(f.A.ProgramId, Body<UpdateProgramRequest>(json)));
    }

    [Fact]
    public async Task ValueAndNameOfAnIndicatorDoNotUndoEachOther()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var indicators = new IndicatorService(db);
        var created = await indicators.CreateAsync(f.A.ProjectId,
            new SaveIndicatorRequest { Name = "Canteiros", Unit = "un.", Value = 10 });

        // Uma pessoa anota o numero; outra, com a tela antiga, corrige o nome e a unidade.
        await indicators.UpdateAsync(created.Id, Body<UpdateIndicatorRequest>("""{"value":15}"""));
        var renamed = await indicators.UpdateAsync(created.Id, Body<UpdateIndicatorRequest>("""{"name":"Canteiros prontos","unit":"canteiros"}"""));
        Assert.Equal(("Canteiros prontos", "canteiros", 15m), (renamed.Name, renamed.Unit, renamed.Value));

        // Vazio volta a "nao informado"; o resto fica.
        var blank = await indicators.UpdateAsync(created.Id, Body<UpdateIndicatorRequest>("""{"value":null}"""));
        Assert.Equal(("Canteiros prontos", "canteiros", null), (blank.Name, blank.Unit, blank.Value));

        await Assert.ThrowsAsync<AppException>(() => indicators.UpdateAsync(created.Id, Body<UpdateIndicatorRequest>("""{"name":null}""")));
    }

    private static ProjectService Projects(EsfDbContext db, TestUser user) => new(db, new NotificationService(db, user));

    private static VolunteerService Volunteers(EsfDbContext db, TestUser user) =>
        new(db, new FileStorageService(db, Options.Create(new StorageOptions())), new NotificationService(db, user), [], user);

    [Fact]
    public async Task TwoPeopleEditingAProjectKeepEachOthersChanges()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var projects = Projects(db, f.A.Admin);
        var before = await projects.GetDetailAsync(f.A.ProjectId);

        await projects.UpdateAsync(f.A.ProjectId, Body<UpdateProjectRequest>(
            $$"""{"objective":"Agua limpa.","district":"Restinga","latitude":-30.1,"longitude":-51.2,"ownerVolunteerId":"{{f.A.VolunteerWithoutAccessId}}"}"""));
        await projects.UpdateStatusAsync(f.A.ProjectId, ProjectStatus.Pausado);
        // Outra pessoa, com a tela de antes disso tudo, anota uma observacao.
        var saved = await projects.UpdateAsync(f.A.ProjectId, Body<UpdateProjectRequest>("""{"notes":"Falta a areia."}"""));

        Assert.Equal(("Falta a areia.", "Agua limpa.", "Restinga"), (saved.Notes, saved.Objective, saved.District));
        Assert.Equal((-30.1, -51.2), (saved.Latitude, saved.Longitude));
        Assert.Equal((ProjectStatus.Pausado, f.A.VolunteerWithoutAccessId), (saved.Status, saved.OwnerVolunteerId));
        Assert.Equal((before.Name, before.ProgramId, before.StartDate), (saved.Name, saved.ProgramId, saved.StartDate));
        Assert.Equal(before.Tags, saved.Tags);

        // Vazio apaga so aquele campo.
        var cleared = await projects.UpdateAsync(f.A.ProjectId, Body<UpdateProjectRequest>("""{"objective":null}"""));
        Assert.Null(cleared.Objective);
        Assert.Equal(("Falta a areia.", "Restinga"), (cleared.Notes, cleared.District));
    }

    [Theory]
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":"   "}""")]
    [InlineData("""{"startDate":null}""")]
    public async Task ProjectNeverLosesItsNameOrStart(string json)
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);

        await Assert.ThrowsAsync<AppException>(() =>
            Projects(db, f.A.Admin).UpdateAsync(f.A.ProjectId, Body<UpdateProjectRequest>(json)));
    }

    /// <summary>A data que veio sozinha e conferida com a que esta no banco, nao com a da tela de quem salva.</summary>
    [Fact]
    public async Task ProjectDatesAreCheckedAgainstTheSavedOnes()
    {
        var f = await TwoNucleos.CreateAsync();
        var today = Mapping.Today;
        async Task<ProjectDetailDto> SaveAsync(UpdateProjectRequest request)
        {
            await using var db = f.Context(f.A.Admin);
            return await Projects(db, f.A.Admin).UpdateAsync(f.A.ProjectId, request);
        }

        await SaveAsync(new UpdateProjectRequest { StartDate = today.AddDays(-30), EndDateForecast = today.AddDays(-10) });
        await Assert.ThrowsAsync<AppException>(() => SaveAsync(new UpdateProjectRequest { StartDate = today.AddDays(-5) }));
        await Assert.ThrowsAsync<AppException>(() => SaveAsync(new UpdateProjectRequest { EndDateForecast = today.AddDays(-40) }));

        // Em aberto nao tem dia de encerramento; concluido, o inicio nao passa dele.
        await Assert.ThrowsAsync<AppException>(() => SaveAsync(new UpdateProjectRequest { ClosedOn = today.AddDays(-20) }));
        await using (var db = f.Context(f.A.Admin))
            await Projects(db, f.A.Admin).UpdateStatusAsync(f.A.ProjectId, ProjectStatus.Concluido, today.AddDays(-20));
        await Assert.ThrowsAsync<AppException>(() => SaveAsync(new UpdateProjectRequest { StartDate = today.AddDays(-15) }));
        Assert.Equal(today.AddDays(-20), (await SaveAsync(new UpdateProjectRequest { StartDate = today.AddDays(-25) })).ClosedOn);
    }

    [Fact]
    public async Task TwoPeopleEditingAVolunteerKeepEachOthersChanges()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var volunteers = Volunteers(db, f.A.Admin);
        var id = f.A.VolunteerWithoutAccessId;
        var before = await volunteers.GetAsync(id);

        await volunteers.UpdateAsync(id, Body<UpdateVolunteerRequest>(
            $$"""{"phone":"(51) 98888-7777","status":"Afastado","sectorId":"{{f.A.SectorId}}","birthDay":31,"birthMonth":1}"""));
        // Outra pessoa, com a tela de antes, anota o que a pessoa sabe fazer: ela nao volta a ser ativa.
        var saved = await volunteers.UpdateAsync(id, Body<UpdateVolunteerRequest>("""{"skills":"Eletrica"}"""));

        Assert.Equal(("Eletrica", "(51) 98888-7777", VolunteerStatus.Afastado), (saved.Skills, saved.Phone, saved.Status));
        Assert.Equal((f.A.SectorId, 31, 1), (saved.Sector!.Id, saved.BirthDay, saved.BirthMonth));
        Assert.Equal((before.Name, before.Email), (saved.Name, saved.Email));

        // O aniversario e conferido como fica: 31 nao existe em fevereiro, e meio aniversario nao vale.
        await Assert.ThrowsAsync<AppException>(() => volunteers.UpdateAsync(id, Body<UpdateVolunteerRequest>("""{"birthMonth":2}""")));
    }

    [Theory]
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":"   "}""")]
    [InlineData("""{"status":null}""")]
    [InlineData("""{"birthDay":5}""")]
    public async Task VolunteerRefusesAnEmptyNameStatusOrHalfABirthday(string json)
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);

        await Assert.ThrowsAsync<AppException>(() =>
            Volunteers(db, f.A.Admin).UpdateAsync(f.A.VolunteerWithoutAccessId, Body<UpdateVolunteerRequest>(json)));
    }
}
