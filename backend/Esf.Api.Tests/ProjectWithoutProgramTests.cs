using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Reports;
using Esf.Api.Services;
using Esf.Api.Spreadsheets;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Projeto sem programa (avulso): cria com os indicadores nacionais e sem modelo, aparece com o pino cinza, filtra por
/// "Sem programa", entra e sai de um programa, vai para o relatorio no grupo "Projetos sem programa" e passa pela
/// planilha com o Programa em branco.
/// </summary>
public class ProjectWithoutProgramTests
{
    private static ProjectService Projects(Data.EsfDbContext db, TestUser user) => new(db, new NotificationService(db, user));

    private static SaveProjectRequest Request(string name, Guid? programId = null) => new()
    {
        Name = name, ProgramId = programId, StartDate = Mapping.Today, Status = ProjectStatus.EmAndamento, UseTemplate = true
    };

    private static async Task<Guid> CreateAsync(TwoNucleos f, string name)
    {
        await using var db = f.Context(f.A.Admin);
        return (await Projects(db, f.A.Admin).CreateAsync(Request(name))).Id;
    }

    [Fact]
    public async Task ProjectWithoutProgramGetsTheNationalsAndAGrayPin()
    {
        var f = await TwoNucleos.CreateAsync();
        await using (var national = f.Context(new TestUser { Id = Guid.NewGuid(), IsNational = true }))
            await new NationalIndicatorService(national).CreateAsync(new SaveNationalIndicatorRequest
            {
                Name = "Pessoas beneficiadas", Unit = "pessoas"
            });
        await using (var system = f.SystemContext())
        {
            // O modelo do programa do nucleo nao vale para o projeto avulso.
            system.ProgramTemplateActivities.Add(new ProgramTemplateActivity { ProgramId = f.A.ProgramId, Title = "Visita" });
            await system.SaveChangesAsync();
        }

        await using var db = f.Context(f.A.Admin);
        var created = await Projects(db, f.A.Admin).CreateAsync(Request("Reforma da sede da associação"));

        Assert.Null(created.ProgramId);
        Assert.Null(created.ProgramName);
        Assert.Equal((ProgramAppearance.NoProgramIcon, ProgramAppearance.NoProgramColor), (created.ProgramIcon, created.ProgramColor));
        Assert.Equal("Pessoas beneficiadas", Assert.Single(created.Indicators).Name);
        Assert.Empty(created.Activities);
        var project = await db.Projects.SingleAsync(p => p.Id == created.Id);
        Assert.Equal(f.A.OrganizationId, project.OrganizationId);

        var listed = await Projects(db, f.A.Admin).ListAsync(new ProjectQuery { NoProgram = true });
        var item = Assert.Single(listed);
        Assert.Equal((created.Id, (string?)null, "gray"), (item.Id, item.ProgramName, item.ProgramColor));
        Assert.Equal(2, (await Projects(db, f.A.Admin).ListAsync(new ProjectQuery())).Count);
        Assert.Equal(f.A.ProjectId, Assert.Single(await Projects(db, f.A.Admin).ListAsync(new ProjectQuery { ProgramId = f.A.ProgramId })).Id);
    }

    [Fact]
    public async Task ProjectEntersAndLeavesAProgram()
    {
        var f = await TwoNucleos.CreateAsync();
        var id = await CreateAsync(f, "Projeto avulso");

        await using var db = f.Context(f.A.Admin);
        var service = Projects(db, f.A.Admin);
        var inProgram = await service.UpdateAsync(id, new UpdateProjectRequest { ProgramId = f.A.ProgramId });
        Assert.Equal(f.A.ProgramId, inProgram.ProgramId);

        var alone = await service.UpdateAsync(id, new UpdateProjectRequest { ProgramId = null });
        Assert.Null(alone.ProgramId);
        // Programa de outro nucleo nao existe aqui.
        await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(id, new UpdateProjectRequest { ProgramId = f.B.ProgramId }));
    }

    [Fact]
    public async Task ProjectWithoutProgramShowsItsOwnIconUntilItJoinsAProgram()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var db = f.Context(f.A.Admin);
        var service = Projects(db, f.A.Admin);
        var request = Request("Horta da escola");
        request.Icon = "horta";
        request.Color = "green";
        var created = await service.CreateAsync(request);

        Assert.Equal(("horta", "green"), (created.ProgramIcon, created.ProgramColor));
        Assert.Equal(("horta", "green"), (created.Icon, created.Color));
        var listed = Assert.Single(await service.ListAsync(new ProjectQuery { NoProgram = true }));
        Assert.Equal(("horta", "green"), (listed.ProgramIcon, listed.ProgramColor));

        // No programa vale o icone dele; o proprio fica guardado e volta quando o projeto sai.
        var program = await db.Programs.SingleAsync(p => p.Id == f.A.ProgramId);
        var inProgram = await service.UpdateAsync(created.Id, new UpdateProjectRequest { ProgramId = f.A.ProgramId });
        Assert.Equal((program.Icon, program.Color), (inProgram.ProgramIcon, inProgram.ProgramColor));
        Assert.Equal("horta", (await service.UpdateAsync(created.Id, new UpdateProjectRequest { ProgramId = null })).ProgramIcon);

        // Chave desconhecida nao entra: volta o pino cinza.
        var unknown = await service.UpdateAsync(created.Id, new UpdateProjectRequest { Icon = "foguete" });
        Assert.Equal((ProgramAppearance.NoProgramIcon, ProgramAppearance.NoProgramColor), (unknown.ProgramIcon, unknown.ProgramColor));
        Assert.Null(unknown.Icon);
    }

    [Fact]
    public async Task VolunteerPageShowsTheProjectWithoutProgram()
    {
        var f = await TwoNucleos.CreateAsync();
        var id = await CreateAsync(f, "Projeto avulso");
        await using var db = f.Context(f.A.Admin);
        db.ProjectVolunteers.Add(new ProjectVolunteer { ProjectId = id, VolunteerId = f.A.VolunteerId });
        await db.SaveChangesAsync();

        var volunteer = await new VolunteerService(db, new FileStorageService(db, Options.Create(new StorageOptions())),
            new NotificationService(db, f.A.Admin), []).GetAsync(f.A.VolunteerId);

        var projects = volunteer.Projects.ToDictionary(p => p.ProjectId, p => p.ProgramName);
        Assert.Null(projects[id]);
        Assert.NotNull(projects[f.A.ProjectId]);
    }

    [Fact]
    public void ReportPutsProjectsWithoutProgramLastAndNamesThem()
    {
        var water = new ProjectProgram { Name = "Água" };
        var alone = new Project { Name = "Alfa avulso" };
        var inWater = new Project { Name = "Zeta", Program = water, ProgramId = water.Id };

        var ordered = ReportService.InReportOrder(new[] { alone, inWater });
        Assert.Equal(new[] { "Zeta", "Alfa avulso" }, ordered.Select(p => p.Name));

        var mixed = new ReportModel { Organization = new Organization { Name = "ESF" }, Projects = ordered };
        Assert.Null(mixed.SingleProgram);
        Assert.Equal(2, mixed.ProgramGroups);
        Assert.Equal(("Relatório dos projetos", "Zeta e Alfa avulso"), (mixed.Kicker, mixed.Title));

        var results = ReportService.ProgramResults(ordered, new List<ProgramTemplateIndicator>(), new());
        Assert.Equal(new[] { "Água", ReportModel.NoProgramName }, results.Select(r => r.Program));
        Assert.Null(mixed.PartnersLine(null));
    }

    [Fact]
    public async Task ReportWithProjectsWithAndWithoutProgramIsGenerated()
    {
        var f = await TwoNucleos.CreateAsync();
        var id = await CreateAsync(f, "Projeto avulso");

        await using var db = f.Context(f.A.Admin);
        var service = new ReportService(db, new FileStorageService(db, Options.Create(new StorageOptions())),
            NullLogger<ReportService>.Instance);
        var alone = await service.GenerateAsync(new ReportRequest { ProjectIds = { id } }, "Admin");
        var both = await service.GenerateAsync(new ReportRequest
        {
            ProjectIds = { f.A.ProjectId, id }, Format = ReportFormat.Resumo
        }, "Admin");

        Assert.True(alone.Content.Length > 0);
        Assert.StartsWith("relatorio-projeto-avulso-", alone.FileName);
        Assert.StartsWith("relatorio-projetos-", both.FileName);
    }

    [Fact]
    public async Task SpreadsheetExportsAndImportsProjectsWithoutProgram()
    {
        var f = await TwoNucleos.CreateAsync();
        await CreateAsync(f, "Projeto avulso");

        byte[] template;
        byte[] export;
        await using (var db = f.Context(f.A.Admin))
        {
            var sheets = new SpreadsheetService(db, f.A.Admin);
            template = (await sheets.TemplateAsync()).Content;
            export = (await sheets.ExportAsync(new ExportSpreadsheetRequest { Projects = true })).Content;
        }

        // A exportacao de volta nao cria nada: o projeto avulso e reconhecido pelo nome.
        var back = await ImportAsync(f, export, confirm: false);
        Assert.All(back.Projects!.Rows, row => Assert.Equal(ImportRowResult.Existing, row.Result));

        var file = SpreadsheetTests.Fill(template, SpreadsheetLayout.ProjectsSheet,
            new() { ["Nome do projeto"] = "Mutirão na sede", ["Situação*"] = "Em andamento", ["Data de início*"] = "10/05/2024" },
            new() { ["Situação*"] = "Em andamento", ["Data de início*"] = "10/05/2024" });
        var preview = await ImportAsync(f, file, confirm: false);
        Assert.Equal(ImportRowResult.New, preview.Projects!.Rows[0].Result);
        Assert.StartsWith("Falta o Nome do projeto", Assert.Single(preview.Projects.Rows[1].Errors));
        Assert.Empty(preview.NewPrograms);

        await ImportAsync(f, file, confirm: true);
        await using (var db = f.Context(f.A.Admin))
            Assert.Null((await db.Projects.SingleAsync(p => p.Name == "Mutirão na sede")).ProgramId);
    }

    private static async Task<ImportResultDto> ImportAsync(TwoNucleos f, byte[] file, bool confirm)
    {
        await using var db = f.Context(f.A.Admin);
        var stream = new MemoryStream(file);
        return await new SpreadsheetImportService(db)
            .ImportAsync(new FormFile(stream, 0, stream.Length, "file", "planilha.xlsx"), confirm);
    }
}
