using System.Text.Json;
using System.Text.Json.Serialization;
using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Tests;

/// <summary>
/// Programa e indicador mudam so o campo que veio no pedido: quem arquiva, ou anota um numero, com a tela aberta ha
/// horas nao desfaz o que outra pessoa mudou. Os pedidos passam pelo JSON, como na API, porque e o leitor dele que separa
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
}
