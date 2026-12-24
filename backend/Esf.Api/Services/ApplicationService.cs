using System.Security.Cryptography;
using System.Text;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Inscricao de voluntarios. Rotas publicas (sem login): o formulario, achado pelo codigo do link do nucleo, e o
/// acompanhamento, achado pelo segredo do link da propria candidatura; as duas fixam o nucleo (OrganizationOverride)
/// e o resto passa pelo filtro. Rotas da equipe (politica Recruitment): lista, ficha, etapas, aprovar e o link.
/// </summary>
public class ApplicationService : IVolunteerAnonymized
{
    /// <summary>Envio do formulario: poucos por endereco (o campo isca pega o resto dos robos).</summary>
    public const string SubmitRateLimitPolicy = "public-application";

    /// <summary>Quem nao entrou tem os dados pessoais apagados depois deste prazo, contado do fim da candidatura.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(365);

    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly EsfDbContext _db;
    private readonly ICurrentUser? _currentUser;

    public ApplicationService(EsfDbContext db, ICurrentUser? currentUser = null)
    {
        _db = db;
        _currentUser = currentUser;
    }

    private static AppException FormUnavailable() =>
        new("Este link de inscrição não existe ou está pausado no momento.", StatusCodes.Status404NotFound);

    private static AppException StatusUnavailable() =>
        new("Este link de acompanhamento não existe mais.", StatusCodes.Status404NotFound);

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));

    // ---------- Publico: formulario ----------

    private async Task<Organization> OpenFormAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 40) throw FormUnavailable();
        // Rota publica: o nucleo e achado pelo codigo do link (unico ponto que ignora o filtro) e fica fixado.
        var org = await _db.Organizations.IgnoreQueryFilters().AsNoTracking()
                      .FirstOrDefaultAsync(o => o.ApplicationsToken == token && o.ApplicationsOpen)
                  ?? throw FormUnavailable();
        _db.OrganizationOverride = org.Id;
        return org;
    }

    public async Task<ApplicationFormDto> GetFormAsync(string token)
    {
        var org = await OpenFormAsync(token);
        return new ApplicationFormDto(org.Name, org.City, PrivacyTerms.CurrentVersion, ApplicationScoring.Catalog());
    }

    public async Task<ApplicationCreatedDto> SubmitAsync(string token, SubmitApplicationRequest request)
    {
        var org = await OpenFormAsync(token);

        // Robo (campo escondido preenchido): responde como se tivesse dado certo, sem gravar nada.
        if (!string.IsNullOrEmpty(request.Website))
            return new ApplicationCreatedDto(NewCode(), WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)));

        if (!request.IsAdult) throw new AppException("A inscrição é só para quem tem 18 anos ou mais.");
        if (!request.AcceptsPrivacy) throw new AppException("Para enviar, confirme que leu como o ESF usa seus dados.");

        var answers = request.Answers ?? throw new AppException("Responda o formulário.");
        ApplicationScoring.Validate(answers);

        var email = request.Email.Trim().ToLowerInvariant();
        var open = new[] { ApplicationStage.Inscrita, ApplicationStage.Triagem, ApplicationStage.Entrevista };
        if (await _db.VolunteerApplications.AnyAsync(a => a.Email == email && open.Contains(a.Stage)))
            throw AppException.Conflict(
                "Já existe uma inscrição em andamento com este e-mail. Acompanhe pelo link que apareceu quando você enviou.");

        var fit = ApplicationScoring.Fit(answers);
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var application = new VolunteerApplication
        {
            OrganizationId = org.Id,
            Code = await UniqueCodeAsync(),
            TokenHash = Hash(secret),
            Name = request.Name.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            Instagram = NormalizeInstagram(request.Instagram),
            HomeDistrict = Blank(request.HomeDistrict),
            HomeCity = Blank(request.HomeCity),
            AvailabilityMask = VolunteerAvailability.ToMask(request.Availability),
            AnswersJson = ApplicationScoring.Serialize(answers),
            FitProjetos = fit[(int)ApplicationArea.Projetos].Percent,
            FitPessoas = fit[(int)ApplicationArea.Pessoas].Percent,
            FitComunicacao = fit[(int)ApplicationArea.Comunicacao].Percent,
            FitAdministrativo = fit[(int)ApplicationArea.Administrativo].Percent,
            PrivacyVersion = PrivacyTerms.CurrentVersion
        };
        application.Events.Add(new VolunteerApplicationEvent { Stage = ApplicationStage.Inscrita });
        _db.VolunteerApplications.Add(application);
        await _db.SaveChangesAsync();

        return new ApplicationCreatedDto(application.Code, secret);
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string NormalizeInstagram(string value)
    {
        var handle = value.Trim();
        foreach (var prefix in new[] { "https://www.instagram.com/", "https://instagram.com/", "instagram.com/", "www.instagram.com/" })
            if (handle.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) handle = handle[prefix.Length..];
        handle = handle.Trim('/').TrimStart('@');
        if (handle.Length == 0) throw new AppException("Informe seu Instagram.");
        return "@" + handle;
    }

    private static string NewCode() =>
        "ESF-" + new string(Enumerable.Range(0, 5).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());

    private async Task<string> UniqueCodeAsync()
    {
        while (true)
        {
            var code = NewCode();
            if (!await _db.VolunteerApplications.IgnoreQueryFilters().AnyAsync(a => a.Code == code)) return code;
        }
    }

    // ---------- Publico: acompanhamento ----------

    private async Task<VolunteerApplication> OpenStatusAsync(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length > 80) throw StatusUnavailable();
        var hash = Hash(secret);
        var application = await _db.VolunteerApplications.IgnoreQueryFilters()
                              .Include(a => a.Events)
                              .FirstOrDefaultAsync(a => a.TokenHash == hash && a.AnonymizedAt == null)
                          ?? throw StatusUnavailable();
        _db.OrganizationOverride = application.OrganizationId;
        return application;
    }

    public async Task<ApplicationStatusDto> GetStatusAsync(string secret)
    {
        var a = await OpenStatusAsync(secret);
        var org = await _db.Organizations.AsNoTracking().FirstAsync(o => o.Id == a.OrganizationId);
        var answers = ApplicationScoring.Deserialize(a.AnswersJson);
        var steps = a.Events.OrderBy(e => e.At).Select(e => new ApplicationStepDto(e.Stage, e.At)).ToList();
        return new ApplicationStatusDto(a.Code, a.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? a.Name,
            org.Name, a.Stage, a.CreatedAt, a.StageChangedAt, a.InterviewAt, a.InterviewPlace, a.MessageToCandidate,
            a.Email ?? "", a.Phone, a.Instagram,
            ApplicationScoring.WayNames(answers), ApplicationScoring.CauseNames(answers),
            answers.Hours, steps);
    }

    public async Task<ApplicationStatusDto> UpdateContactAsync(string secret, UpdateApplicationContactRequest request)
    {
        var a = await OpenStatusAsync(secret);
        a.Email = request.Email.Trim().ToLowerInvariant();
        a.Phone = request.Phone.Trim();
        a.Instagram = NormalizeInstagram(request.Instagram);
        await _db.SaveChangesAsync();
        return await GetStatusAsync(secret);
    }

    public async Task<ApplicationStatusDto> WithdrawAsync(string secret)
    {
        var a = await OpenStatusAsync(secret);
        if (IsClosed(a.Stage)) throw new AppException("Esta candidatura já foi encerrada.");
        Move(a, ApplicationStage.Desistiu, null, byPerson: false);
        await _db.SaveChangesAsync();
        return await GetStatusAsync(secret);
    }

    private static bool IsClosed(ApplicationStage stage) =>
        stage is ApplicationStage.Aprovada or ApplicationStage.NaoAprovada or ApplicationStage.Desistiu;

    private void Move(VolunteerApplication a, ApplicationStage stage, string? note, bool byPerson)
    {
        a.Stage = stage;
        a.StageChangedAt = DateTime.UtcNow;
        // Direto no DbSet: na colecao de uma candidatura ja salva, o Id preenchido faria o EF tratar como existente.
        _db.VolunteerApplicationEvents.Add(new VolunteerApplicationEvent
        {
            ApplicationId = a.Id,
            Stage = stage,
            Note = Blank(note),
            ByUserId = byPerson ? _currentUser?.Id : null,
            ByName = byPerson ? _currentUser?.Name : null
        });
    }

    // ---------- Equipe ----------

    public async Task<List<ApplicationListItemDto>> ListAsync(ApplicationStage? stage, string? search)
    {
        var query = _db.VolunteerApplications.AsNoTracking().AsQueryable();
        if (stage.HasValue) query = query.Where(a => a.Stage == stage.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a => a.Name.ToLower().Contains(term) || a.Code.ToLower().Contains(term)
                                     || (a.Email != null && a.Email.Contains(term)));
        }

        var rows = await query.OrderByDescending(a => a.CreatedAt).ToListAsync();
        return rows.Select(a =>
        {
            var answers = ApplicationScoring.Deserialize(a.AnswersJson);
            return new ApplicationListItemDto(a.Id, a.Code, a.Name, a.Stage, a.CreatedAt, a.StageChangedAt,
                answers.Course, answers.Institution, answers.Hours, ApplicationScoring.CauseNames(answers),
                ApplicationScoring.TopArea(a.FitProjetos, a.FitPessoas, a.FitComunicacao, a.FitAdministrativo),
                a.FitProjetos, a.FitPessoas, a.FitComunicacao, a.FitAdministrativo, a.VolunteerId, a.AnonymizedAt != null);
        }).ToList();
    }

    public async Task<ApplicationDetailDto> GetAsync(Guid id)
    {
        var a = await _db.VolunteerApplications.AsNoTracking()
                    .Include(x => x.Events)
                    .Include(x => x.Volunteer)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(x => x.Id == id)
                ?? throw AppException.NotFound("Candidatura", feminine: true);
        var answers = ApplicationScoring.Deserialize(a.AnswersJson);

        var pairs = ApplicationCatalog.Pairs.Select((p, i) =>
            new ApplicationPairDto(p.Left, p.Right, i < answers.Pairs.Count ? answers.Pairs[i] : 2)).ToList();
        var skills = ApplicationScoring.SkillGroups.SelectMany(g => ApplicationCatalog.Skills
                .Where(s => s.Area == g.Area && answers.Skills.ContainsKey(s.Key))
                .Select(s => new ApplicationSkillDto(g.Name, s.Label, ApplicationCatalog.SkillLevels[answers.Skills[s.Key]])))
            .ToList();
        var education = answers.EducationLevel is null
            ? null
            : answers.EducationStatus is null ? answers.EducationLevel : $"{answers.EducationLevel} ({answers.EducationStatus.ToLowerInvariant()})";

        return new ApplicationDetailDto(a.Id, a.Code, a.Name, a.Email, a.Phone, a.Instagram, a.HomeDistrict, a.HomeCity,
            a.Stage, a.CreatedAt, a.StageChangedAt, education, answers.Course, answers.Institution, answers.Sources,
            ApplicationScoring.Fit(answers),
            ApplicationScoring.WayNames(answers),
            ApplicationScoring.Commitments(answers),
            pairs,
            ApplicationCatalog.GroupRoles.Where(r => answers.GroupRoles.Contains(r.Key)).Select(r => r.Label).ToList(),
            answers.LeadDone, answers.LeadDetail, answers.LeadInterest,
            skills,
            answers.Credentials.Select(c => LegacyCredentials.GetValueOrDefault(c, c)).ToList(),
            answers.SkillsExtra,
            ApplicationScoring.CauseNames(answers), answers.Hours, answers.Mode,
            answers.VolunteeredBefore, answers.VolunteerExperience, answers.Interests,
            VolunteerAvailability.ToSlots(a.AvailabilityMask),
            answers.ProudOf, answers.Motivation,
            a.InterviewAt, a.InterviewPlace, a.MessageToCandidate,
            a.VolunteerId, a.Volunteer?.Name, a.AnonymizedAt != null,
            a.Events.OrderByDescending(e => e.At).Select(e => new ApplicationEventDto(e.Stage, e.At, e.Note, e.ByName)).ToList());
    }

    private async Task<VolunteerApplication> LoadAsync(Guid id) =>
        await _db.VolunteerApplications.FirstOrDefaultAsync(x => x.Id == id)
        ?? throw AppException.NotFound("Candidatura", feminine: true);

    public async Task<ApplicationDetailDto> ChangeStageAsync(Guid id, ChangeApplicationStageRequest request)
    {
        var a = await LoadAsync(id);
        if (a.AnonymizedAt.HasValue) throw new AppException("Esta candidatura foi anonimizada e não muda mais.");
        var stage = request.Stage!.Value;
        if (stage == ApplicationStage.Aprovada)
            throw new AppException("Para aprovar, use \"Aprovar e criar cadastro\": é ele que cria o voluntário.");
        if (a.Stage == ApplicationStage.Aprovada)
            throw new AppException("Esta candidatura já foi aprovada e o cadastro já existe.");

        if (stage == ApplicationStage.Entrevista)
        {
            a.InterviewAt = request.InterviewAt;
            a.InterviewPlace = Blank(request.InterviewPlace);
        }
        a.MessageToCandidate = Blank(request.MessageToCandidate);

        // Mesma etapa: so atualiza a conversa e o recado (e registra a observacao, se houver).
        if (stage != a.Stage || !string.IsNullOrWhiteSpace(request.Note))
            Move(a, stage, request.Note, byPerson: true);
        await _db.SaveChangesAsync();
        return await GetAsync(id);
    }

    /// <summary>
    /// Aprova: cria o voluntario com os dados da inscricao, ou reativa o que ja existe com o mesmo e-mail no nucleo
    /// (ex-membro que volta), sem duplicar. Dar acesso a plataforma fica na ficha do voluntario.
    /// </summary>
    public async Task<ApproveApplicationResultDto> ApproveAsync(Guid id, ApproveApplicationRequest request)
    {
        var a = await LoadAsync(id);
        if (a.AnonymizedAt.HasValue) throw new AppException("Esta candidatura foi anonimizada e não muda mais.");
        if (a.Stage == ApplicationStage.Aprovada) throw new AppException("Esta candidatura já foi aprovada.");
        if (request.SectorId.HasValue && !await _db.Sectors.AnyAsync(s => s.Id == request.SectorId.Value))
            throw AppException.NotFound("Setor");

        var answers = ApplicationScoring.Deserialize(a.AnswersJson);
        var today = Mapping.Today;
        var email = a.Email?.ToLowerInvariant();
        var volunteer = email is null
            ? null
            : await _db.Volunteers.FirstOrDefaultAsync(v => v.Email != null && v.Email.ToLower() == email && v.AnonymizedAt == null);
        var existing = volunteer is not null;

        if (volunteer is null)
        {
            volunteer = new Volunteer
            {
                Name = a.Name,
                Email = a.Email,
                Phone = a.Phone,
                SectorId = request.SectorId,
                HomeDistrict = a.HomeDistrict,
                HomeCity = a.HomeCity,
                AvailabilityMask = a.AvailabilityMask,
                AvailabilityUpdatedAt = a.AvailabilityMask != 0 ? DateTime.UtcNow : null,
                Skills = SkillsSummary(answers),
                Notes = $"Entrou pela candidatura {a.Code}.",
                Status = VolunteerStatus.Ativo,
                CreatedAt = DateTime.UtcNow
            };
            _db.Volunteers.Add(volunteer);
            VolunteerStatusHistoryService.Start(_db, volunteer, today);
        }
        else
        {
            volunteer.Phone ??= a.Phone;
            if (request.SectorId.HasValue) volunteer.SectorId = request.SectorId;
            if (a.AvailabilityMask != 0)
            {
                volunteer.AvailabilityMask = a.AvailabilityMask;
                volunteer.AvailabilityUpdatedAt = DateTime.UtcNow;
            }
            if (volunteer.Status != VolunteerStatus.Ativo)
            {
                volunteer.Status = VolunteerStatus.Ativo;
                await VolunteerStatusHistoryService.ApplyPeriodAsync(_db, volunteer, VolunteerStatus.Ativo, today, null);
            }
        }

        a.VolunteerId = volunteer.Id;
        a.MessageToCandidate = null;
        Move(a, ApplicationStage.Aprovada, request.Note, byPerson: true);
        await _db.SaveChangesAsync();
        return new ApproveApplicationResultDto(volunteer.Id, existing);
    }

    /// <summary>Registros que o formulario perguntava antes (so aparecem nas inscricoes antigas).</summary>
    private static readonly Dictionary<string, string> LegacyCredentials = new()
    {
        ["crea"] = "Registro no CREA",
        ["cau"] = "Registro no CAU",
        ["oab"] = "Inscrição na OAB",
        ["contabil"] = "Formação em contabilidade",
        ["carro"] = "CNH e carro para ir às visitas"
    };

    private static string? SkillsSummary(ApplicationAnswers answers)
    {
        var parts = ApplicationCatalog.Skills.Where(s => answers.Skills.ContainsKey(s.Key))
            .OrderByDescending(s => answers.Skills[s.Key])
            .Select(s => $"{s.Label} ({ApplicationCatalog.SkillLevels[answers.Skills[s.Key]]})")
            .ToList();
        if (answers.SkillsExtra is not null) parts.Add(answers.SkillsExtra);
        if (answers.Interests is not null) parts.Add("Fora daqui: " + answers.Interests);
        var text = string.Join("; ", parts);
        return text.Length == 0 ? null : text.Length > 1000 ? text[..1000] : text;
    }

    // ---------- Link do nucleo ----------

    public async Task<ApplicationFormSettingsDto> GetFormSettingsAsync()
    {
        var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync()
                  ?? throw AppException.Forbidden("Só quem é de um núcleo recebe inscrições.");
        var newCount = await _db.VolunteerApplications.CountAsync(a => a.Stage == ApplicationStage.Inscrita && a.AnonymizedAt == null);
        return new ApplicationFormSettingsDto(org.ApplicationsOpen, org.ApplicationsToken, newCount);
    }

    public async Task<ApplicationFormSettingsDto> UpdateFormSettingsAsync(UpdateApplicationFormRequest request)
    {
        var org = await _db.Organizations.FirstOrDefaultAsync()
                  ?? throw AppException.Forbidden("Só quem é de um núcleo recebe inscrições.");
        org.ApplicationsOpen = request.Open;
        if (request.Open) org.ApplicationsToken ??= WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(12));
        org.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return await GetFormSettingsAsync();
    }

    /// <summary>Troca o codigo do link (o antigo para de funcionar); as inscricoes ja feitas continuam.</summary>
    public async Task<ApplicationFormSettingsDto> NewFormLinkAsync()
    {
        var org = await _db.Organizations.FirstOrDefaultAsync()
                  ?? throw AppException.Forbidden("Só quem é de um núcleo recebe inscrições.");
        org.ApplicationsToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(12));
        org.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return await GetFormSettingsAsync();
    }

    // ---------- Rotina de guarda ----------

    /// <summary>
    /// Apaga os dados pessoais de quem nao entrou depois do prazo de guarda, contado da ultima mudanca de etapa (ou da
    /// inscricao). Vale tambem para a que ficou parada no meio do processo: o formulario promete que tudo some em 12
    /// meses se a pessoa nao entrar. Ficam as datas, a nota por area e as respostas de multipla escolha (sem nada que
    /// identifique), para os numeros. A aprovada acompanha o cadastro do voluntario: some quando ele e anonimizado e,
    /// se ele foi excluido, segue o prazo das outras. Roda de hora em hora com todos os nucleos (AllOrganizations).
    /// </summary>
    public static async Task<int> AnonymizeExpiredAsync(EsfDbContext db, DateTime now)
    {
        var limit = now - Retention;
        var expired = await db.VolunteerApplications
            .Where(a => a.AnonymizedAt == null
                        && ((a.StageChangedAt < limit && (a.Stage != ApplicationStage.Aprovada || a.VolunteerId == null))
                            || (a.Volunteer != null && a.Volunteer.AnonymizedAt != null)))
            .ToListAsync();
        if (expired.Count == 0) return 0;

        await EraseAsync(db, expired, now);
        await db.SaveChangesAsync();
        return expired.Count;
    }

    /// <summary>
    /// O voluntario foi anonimizado: some a candidatura com que ele entrou, as outras feitas com o mesmo e-mail e o nome
    /// dele nas candidaturas de que cuidou.
    /// </summary>
    public async Task OnVolunteerAnonymizedAsync(EsfDbContext db, AnonymizedVolunteer person)
    {
        var email = person.Email?.Trim().ToLowerInvariant();
        var own = await db.VolunteerApplications
            .Where(a => a.AnonymizedAt == null
                        && (a.VolunteerId == person.VolunteerId
                            || (email != null && a.Email != null && a.Email.ToLower() == email)))
            .ToListAsync();
        await EraseAsync(db, own, DateTime.UtcNow);

        foreach (var handled in await db.VolunteerApplicationEvents
                     .Where(e => e.ByUserId != null && person.UserIds.Contains(e.ByUserId.Value)).ToListAsync())
            handled.ByName = person.NewName;
    }

    /// <summary>Apaga o que identifica a pessoa em cada candidatura (sem salvar).</summary>
    private static async Task EraseAsync(EsfDbContext db, List<VolunteerApplication> applications, DateTime now)
    {
        foreach (var a in applications)
        {
            // A que estava em andamento sai do processo: sem nome nem contato, nao ha mais o que responder.
            if (a.Stage is not (ApplicationStage.Aprovada or ApplicationStage.NaoAprovada or ApplicationStage.Desistiu))
                a.Stage = ApplicationStage.NaoAprovada;
            var answers = ApplicationScoring.Deserialize(a.AnswersJson);
            answers.Course = answers.Institution = answers.LeadDetail = answers.SkillsExtra = null;
            answers.VolunteerExperience = answers.Interests = null;
            answers.ProudOf = answers.Motivation = null;
            a.AnswersJson = ApplicationScoring.Serialize(answers);
            a.Name = "Candidatura anonimizada";
            a.Email = a.Phone = a.Instagram = a.HomeDistrict = a.HomeCity = null;
            a.TokenHash = null;
            a.InterviewPlace = a.MessageToCandidate = null;
            a.AnonymizedAt = now;
        }

        var ids = applications.Select(a => a.Id).ToList();
        foreach (var e in await db.VolunteerApplicationEvents.Where(e => ids.Contains(e.ApplicationId)).ToListAsync())
            e.Note = null;
    }
}
