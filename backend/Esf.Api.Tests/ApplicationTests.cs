using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Tests;

/// <summary>
/// Inscricao de voluntarios: o formulario publico do nucleo, o acompanhamento pelo link da pessoa, a separacao entre
/// nucleos, a aprovacao (sem duplicar voluntario) e a guarda dos dados de quem nao entrou.
/// </summary>
public class ApplicationTests
{
    private static ApplicationAnswers Answers() => new()
    {
        EducationLevel = "Graduação", EducationStatus = "Em andamento", Course = "Engenharia Civil", Institution = "UFRGS",
        Sources = ["Instagram"],
        Ways = ["campo", "projetos"],
        Commitments = new() { ["permanencia"] = "Depende" },
        Pairs = [0, 3, 2, 1, 0],
        GroupRoles = ["tecnica", "organiza"],
        LeadDone = "Já coordenei atividades ou pequenos grupos.",
        Skills = new() { ["cad"] = 3, ["execucao"] = 2 },
        VolunteeredBefore = true,
        VolunteerExperience = "Reforço escolar num cursinho popular.",
        Interests = "Violão e trilhas.",
        Causes = ["moradia", "educacao"],
        Hours = "4 a 6 h",
        ProudOf = "Coordenei a reforma de uma horta comunitária.",
        Motivation = "Quero usar o que aprendo no curso em obras reais."
    };

    private static SubmitApplicationRequest Request(string email = "ana@exemplo.com") => new()
    {
        Name = "Ana Souza",
        Email = email,
        Phone = "(51) 99999-0000",
        Instagram = "https://instagram.com/anasouza/",
        HomeDistrict = "Partenon",
        HomeCity = "Porto Alegre",
        Availability = [new AvailabilitySlotDto(WeekDay.Sabado, Shift.Manha)],
        Answers = Answers(),
        IsAdult = true,
        AcceptsPrivacy = true
    };

    /// <summary>Liga o link de inscricao do nucleo (como a equipe faz) e devolve o codigo.</summary>
    private static async Task<string> OpenFormAsync(TwoNucleos f, Nucleo n)
    {
        await using var db = f.Context(n.Admin);
        var settings = await new ApplicationService(db, n.Admin).UpdateFormSettingsAsync(new UpdateApplicationFormRequest { Open = true });
        return settings.Token!;
    }

    private static ApplicationService Public(EsfDbContext db) => new(db, TestUser.Anonymous);

    [Fact]
    public async Task PublicFormCreatesTheApplicationInTheNucleoOfTheLink()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);

        await using (var db = f.Context(TestUser.Anonymous))
        {
            var form = await Public(db).GetFormAsync(token);
            Assert.Equal("Nucleo A", form.OrganizationName);
            Assert.Equal(8, form.Catalog.Ways.Count);
            Assert.Equal(1, form.Catalog.Commitments.Count);
            Assert.Equal(8, form.Catalog.Causes.Count);
        }

        ApplicationCreatedDto created;
        await using (var db = f.Context(TestUser.Anonymous))
            created = await Public(db).SubmitAsync(token, Request());
        Assert.StartsWith("ESF-", created.Code);

        await using (var db = f.Context(f.A.Admin))
        {
            var list = await new ApplicationService(db, f.A.Admin).ListAsync(null, null);
            var item = Assert.Single(list);
            Assert.Equal(ApplicationStage.Inscrita, item.Stage);
            Assert.Equal(ApplicationArea.Projetos, item.TopArea);
            Assert.Equal(["Moradia", "Educação"], item.Causes);

            var detail = await new ApplicationService(db, f.A.Admin).GetAsync(item.Id);
            Assert.Equal("@anasouza", detail.Instagram);
            Assert.Contains(detail.Fit[0].Evidence, e => e == "Frente (1ª escolha): campo e execução");
            Assert.Equal(["Campo e execução", "Projetos e engenharia"], detail.Ways);
            Assert.Contains(detail.Commitments, c => c.Label.Contains("6 meses") && c.Answer == "Depende");
            Assert.Contains("No grupo: resolve a parte técnica", detail.Fit[0].Evidence);
            Assert.Equal(("Reforço escolar num cursinho popular.", "Violão e trilhas."), (detail.VolunteerExperience, detail.Interests));
            Assert.True(detail.Fit[0].Percent > detail.Fit[3].Percent);
            Assert.Equal([new AvailabilitySlotDto(WeekDay.Sabado, Shift.Manha)], detail.Availability);
        }

        // O outro nucleo nao ve a candidatura, e ela nao vira voluntario nem entra nas listas de voluntarios.
        await using (var db = f.Context(f.B.Admin))
            Assert.Empty(await new ApplicationService(db, f.B.Admin).ListAsync(null, null));
        await using (var db = f.Context(f.A.Admin))
            Assert.DoesNotContain(await db.Volunteers.ToListAsync(), v => v.Email == "ana@exemplo.com");
    }

    [Fact]
    public async Task PausedOrUnknownLinkDoesNotOpen()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        await using (var db = f.Context(f.A.Admin))
            await new ApplicationService(db, f.A.Admin).UpdateFormSettingsAsync(new UpdateApplicationFormRequest { Open = false });

        await using var anon = f.Context(TestUser.Anonymous);
        var paused = await Assert.ThrowsAsync<AppException>(() => Public(anon).GetFormAsync(token));
        Assert.Equal(404, paused.StatusCode);
        await Assert.ThrowsAsync<AppException>(() => Public(anon).SubmitAsync(token, Request()));
        await Assert.ThrowsAsync<AppException>(() => Public(anon).GetFormAsync("nao-existe"));
    }

    [Fact]
    public async Task InvalidAnswersAreRefusedAndTheBaitFieldSavesNothing()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        await using var db = f.Context(TestUser.Anonymous);

        var oneCause = Request();
        oneCause.Answers!.Causes = ["moradia"];
        Assert.Contains("duas causas", (await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, oneCause))).Message);

        var minor = Request();
        minor.IsAdult = false;
        await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, minor));

        var unknownWay = Request();
        unknownWay.Answers!.Ways = ["inventada"];
        await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, unknownWay));

        var tooManyWays = Request();
        tooManyWays.Answers!.Ways = ["campo", "projetos", "gestao"];
        Assert.Contains("frentes", (await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, tooManyWays))).Message);

        var missingCommitment = Request();
        missingCommitment.Answers!.Commitments.Remove("permanencia");
        Assert.Contains("6 meses", (await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, missingCommitment))).Message);

        var oneRole = Request();
        oneRole.Answers!.GroupRoles = ["tecnica"];
        Assert.Contains("duas opções", (await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, oneRole))).Message);

        var noVolunteering = Request();
        noVolunteering.Answers!.VolunteeredBefore = null;
        Assert.Contains("trabalho voluntário", (await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, noVolunteering))).Message);

        var robot = Request();
        robot.Website = "http://spam.example";
        var fake = await Public(db).SubmitAsync(token, robot);
        Assert.StartsWith("ESF-", fake.Code);

        Assert.Equal(0, await db.VolunteerApplications.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task SameEmailCannotHaveTwoOpenApplications()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        await using var db = f.Context(TestUser.Anonymous);
        await Public(db).SubmitAsync(token, Request("ana@exemplo.com"));

        var again = await Assert.ThrowsAsync<AppException>(() => Public(db).SubmitAsync(token, Request("ANA@exemplo.com")));
        Assert.Equal(409, again.StatusCode);
    }

    [Fact]
    public async Task CandidateFollowsUpdatesContactAndWithdrawsByTheirLink()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        ApplicationCreatedDto created;
        await using (var db = f.Context(TestUser.Anonymous))
            created = await Public(db).SubmitAsync(token, Request());

        Guid id;
        await using (var db = f.Context(f.A.Admin))
        {
            var team = new ApplicationService(db, f.A.Admin);
            id = (await team.ListAsync(null, null)).Single().Id;
            await team.ChangeStageAsync(id, new ChangeApplicationStageRequest
            {
                Stage = ApplicationStage.Entrevista,
                Note = "Interna: perfil técnico",
                InterviewAt = new DateTime(2027, 3, 20, 22, 0, 0, DateTimeKind.Utc),
                InterviewPlace = "On-line",
                MessageToCandidate = "Te mandamos o link pelo WhatsApp."
            });
        }

        await using (var db = f.Context(TestUser.Anonymous))
        {
            var status = await Public(db).GetStatusAsync(created.AccessToken);
            Assert.Equal("Ana", status.FirstName);
            Assert.Equal(ApplicationStage.Entrevista, status.Stage);
            Assert.Equal("On-line", status.InterviewPlace);
            Assert.Equal("Te mandamos o link pelo WhatsApp.", status.Message);
            Assert.Equal(["Campo e execução", "Projetos e engenharia"], status.Ways);
            Assert.Equal([ApplicationStage.Inscrita, ApplicationStage.Entrevista], status.Steps.Select(s => s.Stage));

            var updated = await Public(db).UpdateContactAsync(created.AccessToken,
                new UpdateApplicationContactRequest { Email = "Nova@Exemplo.com", Phone = "(51) 98888-0000", Instagram = "@ana.nova" });
            Assert.Equal("nova@exemplo.com", updated.Email);

            var withdrawn = await Public(db).WithdrawAsync(created.AccessToken);
            Assert.Equal(ApplicationStage.Desistiu, withdrawn.Stage);
            await Assert.ThrowsAsync<AppException>(() => Public(db).WithdrawAsync(created.AccessToken));
            await Assert.ThrowsAsync<AppException>(() => Public(db).GetStatusAsync("segredo-errado"));
        }

        // A observacao interna fica so com a equipe.
        await using (var db = f.Context(f.A.Admin))
        {
            var detail = await new ApplicationService(db, f.A.Admin).GetAsync(id);
            Assert.Contains(detail.Events, e => e.Note == "Interna: perfil técnico" && e.ByName == "Admin");
            Assert.Contains(detail.Events, e => e.Stage == ApplicationStage.Desistiu && e.ByName == null);
        }
    }

    [Fact]
    public async Task ApprovingCreatesTheVolunteerWithTheApplicationData()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        await using (var db = f.Context(TestUser.Anonymous))
            await Public(db).SubmitAsync(token, Request());

        await using (var db = f.Context(f.A.Admin))
        {
            var team = new ApplicationService(db, f.A.Admin);
            var id = (await team.ListAsync(null, null)).Single().Id;
            await Assert.ThrowsAsync<AppException>(() =>
                team.ChangeStageAsync(id, new ChangeApplicationStageRequest { Stage = ApplicationStage.Aprovada }));

            var result = await team.ApproveAsync(id, new ApproveApplicationRequest { SectorId = f.A.SectorId });
            Assert.False(result.ExistingVolunteer);

            var volunteer = await db.Volunteers.SingleAsync(v => v.Id == result.VolunteerId);
            Assert.Equal(("Ana Souza", "ana@exemplo.com", VolunteerStatus.Ativo), (volunteer.Name, volunteer.Email, volunteer.Status));
            Assert.Equal(f.A.SectorId, volunteer.SectorId);
            Assert.Equal("Partenon", volunteer.HomeDistrict);
            Assert.NotEqual(0, volunteer.AvailabilityMask);
            Assert.Contains("Desenho técnico e CAD (posso ensinar)", volunteer.Skills);
            Assert.Contains("Fora daqui: Violão e trilhas.", volunteer.Skills);
            Assert.True(await db.VolunteerStatusChanges.AnyAsync(c => c.VolunteerId == volunteer.Id && c.Status == VolunteerStatus.Ativo));

            var detail = await team.GetAsync(id);
            Assert.Equal((ApplicationStage.Aprovada, result.VolunteerId), (detail.Stage, detail.VolunteerId!.Value));
            await Assert.ThrowsAsync<AppException>(() => team.ApproveAsync(id, new ApproveApplicationRequest()));
        }
    }

    [Fact]
    public async Task ApprovingAFormerMemberReactivatesInsteadOfDuplicating()
    {
        var f = await TwoNucleos.CreateAsync();
        Guid formerId;
        await using (var db = f.SystemContext())
        {
            var former = await db.Volunteers.SingleAsync(v => v.Id == f.A.VolunteerWithoutAccessId);
            former.Status = VolunteerStatus.ExMembro;
            formerId = former.Id;
            await db.SaveChangesAsync();
        }
        string email;
        await using (var db = f.SystemContext())
            email = (await db.Volunteers.SingleAsync(v => v.Id == formerId)).Email!;

        var token = await OpenFormAsync(f, f.A);
        await using (var db = f.Context(TestUser.Anonymous))
            await Public(db).SubmitAsync(token, Request(email.ToUpperInvariant()));

        await using (var db = f.Context(f.A.Admin))
        {
            var team = new ApplicationService(db, f.A.Admin);
            var countBefore = await db.Volunteers.CountAsync();
            var result = await team.ApproveAsync((await team.ListAsync(null, null)).Single().Id, new ApproveApplicationRequest());

            Assert.True(result.ExistingVolunteer);
            Assert.Equal(formerId, result.VolunteerId);
            Assert.Equal(countBefore, await db.Volunteers.CountAsync());
            Assert.Equal(VolunteerStatus.Ativo, (await db.Volunteers.SingleAsync(v => v.Id == formerId)).Status);
        }
    }

    [Fact]
    public async Task WhoDidNotEnterLosesPersonalDataAfterTheRetentionPeriod()
    {
        var f = await TwoNucleos.CreateAsync();
        var token = await OpenFormAsync(f, f.A);
        ApplicationCreatedDto created;
        await using (var db = f.Context(TestUser.Anonymous))
        {
            created = await Public(db).SubmitAsync(token, Request("fica@exemplo.com"));
            await Public(db).SubmitAsync(token, Request("sai@exemplo.com"));
            await Public(db).SubmitAsync(token, Request("parada@exemplo.com"));
        }

        await using (var db = f.Context(f.A.Admin))
        {
            var team = new ApplicationService(db, f.A.Admin);
            var leaving = (await team.ListAsync(null, "sai@")).Single().Id;
            await team.ChangeStageAsync(leaving, new ChangeApplicationStageRequest { Stage = ApplicationStage.NaoAprovada, Note = "Sem horário" });
        }

        // Tres candidaturas antigas: a recusada, a que ninguem respondeu e a aprovada (que virou voluntario). E uma recente.
        await using (var db = f.SystemContext())
        {
            Assert.Equal(0, await ApplicationService.AnonymizeExpiredAsync(db, DateTime.UtcNow));
            var staying = await db.VolunteerApplications.SingleAsync(a => a.Email == "fica@exemplo.com");
            staying.StageChangedAt = DateTime.UtcNow.AddDays(300);
            db.VolunteerApplications.Add(new VolunteerApplication
            {
                OrganizationId = f.A.OrganizationId, Code = "ESF-APROV", Name = "Aprovada", Email = "aprovada@exemplo.com",
                Stage = ApplicationStage.Aprovada, VolunteerId = f.A.VolunteerId
            });
            await db.SaveChangesAsync();
            Assert.Equal(2, await ApplicationService.AnonymizeExpiredAsync(db, DateTime.UtcNow.AddDays(366)));
        }

        await using (var db = f.SystemContext())
        {
            var erased = await db.VolunteerApplications.Include(a => a.Events).Where(a => a.AnonymizedAt != null).ToListAsync();
            Assert.Equal(2, erased.Count);
            Assert.All(erased, gone =>
            {
                Assert.Equal(("Candidatura anonimizada", null, null, null), (gone.Name, gone.Email, gone.Phone, gone.TokenHash));
                // A parada sai da fila de quem espera resposta.
                Assert.Equal(ApplicationStage.NaoAprovada, gone.Stage);
                Assert.DoesNotContain("Coordenei", gone.AnswersJson);
                Assert.All(gone.Events, e => Assert.Null(e.Note));
                Assert.True(gone.FitProjetos > 0);
            });
            Assert.NotNull((await db.VolunteerApplications.SingleAsync(a => a.Stage == ApplicationStage.Aprovada)).Email);
        }

        // A que teve movimento ha menos tempo segue com o link valendo.
        await using (var db = f.Context(TestUser.Anonymous))
            Assert.Equal("Ana", (await Public(db).GetStatusAsync(created.AccessToken)).FirstName);
    }
}
