using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class VolunteerService
{
    private static readonly HashSet<string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    /// <summary>Caractere de escape do padrao de busca (o mesmo de SearchText.ContainsPattern).</summary>

    /// <summary>O que aparece no lugar do nome de quem foi anonimizado.</summary>
    private const string RemovedName = "Voluntário removido";

    private readonly EsfDbContext _db;
    private readonly FileStorageService _storage;
    private readonly NotificationService _notifications;
    private readonly IEnumerable<IAccessDeactivated> _onDeactivated;
    private readonly IEnumerable<IVolunteerAnonymized> _onAnonymized;
    private readonly ICurrentUser? _currentUser;

    public VolunteerService(EsfDbContext db, FileStorageService storage, NotificationService notifications,
        IEnumerable<IAccessDeactivated> onDeactivated, ICurrentUser? currentUser = null,
        IEnumerable<IVolunteerAnonymized>? onAnonymized = null)
    {
        _db = db;
        _storage = storage;
        _notifications = notifications;
        _onDeactivated = onDeactivated;
        _currentUser = currentUser;
        _onAnonymized = onAnonymized ?? [];
    }

    /// <summary>
    /// Tarefas em aberto que contam como carga da pessoa: as sem projeto e as de projetos em planejamento ou em
    /// andamento, nao arquivados (o mesmo recorte do Inicio, da escolha do responsavel e da saida do nucleo).
    /// </summary>
    private IQueryable<Activity> OpenTasksOf(Guid volunteerId) =>
        _db.Activities.Involving(volunteerId).Current().Where(a => a.Status != ActivityStatus.Concluida);

    public async Task<List<VolunteerDto>> ListAsync(string? search, bool onlyActive, Guid? sectorId)
    {
        var query = _db.Volunteers.AsNoTracking();

        if (onlyActive)
            query = query.Where(v => v.Status == VolunteerStatus.Ativo);

        if (sectorId.HasValue)
            query = query.Where(v => v.SectorId == sectorId.Value);

        // Sem diferenciar maiusculas nem acentos ("joao" acha "Joao"), como a busca geral; olha tambem as
        // competencias, para achar quem sabe AutoCAD.
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = SearchText.ContainsPattern(SearchText.Fold(search.Trim()));
            query = query.Where(v =>
                EF.Functions.Like(EsfDbContext.Fold(v.Name), pattern, SearchText.Escape)
                || (v.Email != null && EF.Functions.Like(EsfDbContext.Fold(v.Email), pattern, SearchText.Escape))
                || (v.Skills != null && EF.Functions.Like(EsfDbContext.Fold(v.Skills), pattern, SearchText.Escape)));
        }

        // As observacoes da coordenacao vao so para ela e, na propria linha, para a pessoa.
        var seesAllNotes = IsManager;
        var ownId = seesAllNotes ? null : await OwnVolunteerIdAsync();

        return await query
            .OrderBy(v => v.Name)
            .Select(v => new VolunteerDto(
                v.Id,
                v.Name,
                v.Email,
                v.Phone,
                v.Sector != null ? new SectorDto(v.Sector.Id, v.Sector.Name, v.Sector.Color) : null,
                v.Skills,
                seesAllNotes || v.Id == ownId ? v.Notes : null,
                v.Status,
                v.Projects.Select(pv => new VolunteerProjectDto(
                    pv.ProjectId,
                    pv.Project!.Name,
                    pv.Project!.Status,
                    pv.Project!.Program != null ? pv.Project.Program.Name : null,
                    pv.RoleInProject)).ToList(),
                v.CreatedAt,
                v.BirthDay,
                v.BirthMonth,
                v.PhotoStoredName != null ? Mapping.UploadsUrlPrefix + "/" + v.PhotoStoredName : null,
                _db.SignedDocuments
                    .Where(d => d.VolunteerId == v.Id && d.Kind == SignedDocumentKind.VolunteerTerm)
                    .Max(d => (DateOnly?)d.SignedOn),
                v.AnonymizedAt != null,
                _db.Users
                    .Where(u => u.VolunteerId == v.Id)
                    .Select(u => new VolunteerAccessDto(u.Id, u.Role, u.IsActive, u.PasswordHash == "" && u.GoogleSubject == null,
                        _db.AccessLinks.Where(l => l.UserId == u.Id && l.UsedAt == null).Max(l => (DateTime?)l.ExpiresAt)))
                    .FirstOrDefault(),
                // A lista nao leva bairro nem turnos: ficam na pagina do voluntario.
                null))
            .ToListAsync();
    }

    /// <summary>
    /// Situacao e tarefas em aberto de cada voluntario (os anonimizados ficam de fora). Conta como o Inicio: tarefas
    /// sem projeto e as de projetos em planejamento ou em andamento, nao arquivados.
    /// </summary>
    public async Task<List<VolunteerLoadDto>> LoadAsync()
    {
        var today = Mapping.Today;
        // O volume e pequeno: a soma e feita em memoria.
        var tasks = await _db.Activities
            .Current()
            .Where(a => a.AssignedVolunteerId != null && a.Status != ActivityStatus.Concluida)
            .Select(a => new { VolunteerId = a.AssignedVolunteerId!.Value, a.DueDate })
            .ToListAsync();
        var open = tasks
            .Select(a => (a.VolunteerId, Late: a.DueDate.HasValue && a.DueDate.Value < today))
            .GroupBy(x => x.VolunteerId)
            .ToDictionary(g => g.Key, g => (Open: g.Count(), Late: g.Count(x => x.Late)));

        var volunteers = await _db.Volunteers
            .AsNoTracking()
            .Where(v => v.AnonymizedAt == null)
            .Select(v => new { v.Id, v.Status })
            .ToListAsync();

        return volunteers.Select(v =>
        {
            var (openCount, lateCount) = open.GetValueOrDefault(v.Id);
            return new VolunteerLoadDto(v.Id, v.Status, openCount, lateCount);
        }).ToList();
    }

    public async Task<VolunteerDto> GetAsync(Guid id)
    {
        var volunteer = await _db.Volunteers
            .AsNoTracking()
            .Include(v => v.Projects).ThenInclude(pv => pv.Project).ThenInclude(p => p!.Program)
            .FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");

        var projects = volunteer.Projects.Select(Mapping.ToProjectDto).ToList();
        return Mapping.ToDto(volunteer, projects, await TermSignedOnAsync(id), await AccessOfAsync(id),
            await CanSeePrivateDataAsync(id));
    }

    private bool IsManager => _currentUser?.Role is UserRole.Administrador or UserRole.Coordenador;

    private async Task<Guid?> OwnVolunteerIdAsync()
    {
        var userId = _currentUser?.Id;
        return userId.HasValue
            ? await _db.Users.Where(u => u.Id == userId).Select(u => u.VolunteerId).FirstOrDefaultAsync()
            : null;
    }

    /// <summary>
    /// Observacoes, bairro, deslocamento e turnos: a coordenacao ve os de todos; os demais, so os proprios.
    /// </summary>
    private async Task<bool> CanSeePrivateDataAsync(Guid volunteerId) =>
        IsManager || await OwnVolunteerIdAsync() == volunteerId;

    public async Task<VolunteerAvailabilityDto> GetAvailabilityAsync(Guid id)
    {
        var volunteer = await _db.Volunteers.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id)
                        ?? throw AppException.NotFound("Voluntário");
        if (!await CanSeePrivateDataAsync(id))
            throw AppException.Forbidden("Só a coordenação e a própria pessoa veem onde ela mora e quando está livre.");
        return Mapping.ToAvailabilityDto(volunteer);
    }

    /// <summary>
    /// Salva bairro, cidade, deslocamento e turnos livres (a propria pessoa, em Minha conta, ou a coordenacao). O
    /// ponto do bairro vem do navegador, que o procura no mapa; sem bairro nem cidade, nao ha ponto.
    /// </summary>
    public async Task<VolunteerAvailabilityDto> SaveAvailabilityAsync(Guid id, SaveAvailabilityRequest request)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id)
                        ?? throw AppException.NotFound("Voluntário");
        if (!await CanSeePrivateDataAsync(id))
            throw AppException.Forbidden("Só a coordenação e a própria pessoa mudam onde ela mora e quando está livre.");
        EnsureNotAnonymized(volunteer);

        var district = string.IsNullOrWhiteSpace(request.District) ? null : request.District.Trim();
        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        var samePlace = district == volunteer.HomeDistrict && city == volunteer.HomeCity;
        volunteer.HomeDistrict = district;
        volunteer.HomeCity = city;
        if (district is null && city is null)
        {
            volunteer.HomeLatitude = null;
            volunteer.HomeLongitude = null;
        }
        // O navegador so procura o bairro no mapa quando ele muda: sem ponto novo, o mesmo lugar fica com o de antes.
        else if (request.Latitude.HasValue && request.Longitude.HasValue)
        {
            // Uns 100 m: basta para a distancia ate a obra e nunca aponta a casa da pessoa.
            volunteer.HomeLatitude = Math.Round(request.Latitude.Value, 3);
            volunteer.HomeLongitude = Math.Round(request.Longitude.Value, 3);
        }
        else if (!samePlace)
        {
            volunteer.HomeLatitude = null;
            volunteer.HomeLongitude = null;
        }
        volunteer.Transport = request.Transport;
        volunteer.AvailabilityMask = VolunteerAvailability.ToMask(request.Slots);
        volunteer.AvailabilityUpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Mapping.ToAvailabilityDto(volunteer);
    }

    /// <summary>Depois de anonimizado, o cadastro nao volta a receber dados pessoais.</summary>
    private static void EnsureNotAnonymized(Volunteer volunteer)
    {
        if (volunteer.AnonymizedAt.HasValue)
            throw new AppException("Os dados deste voluntário foram anonimizados e não podem mais ser editados.");
    }

    /// <summary>Data do termo de adesao assinado mais recente (null: pendente).</summary>
    private Task<DateOnly?> TermSignedOnAsync(Guid volunteerId) =>
        _db.SignedDocuments
            .Where(d => d.VolunteerId == volunteerId && d.Kind == SignedDocumentKind.VolunteerTerm)
            .MaxAsync(d => (DateOnly?)d.SignedOn);

    /// <summary>Acesso a plataforma ligado ao voluntario (null: sem acesso).</summary>
    private Task<VolunteerAccessDto?> AccessOfAsync(Guid volunteerId) =>
        _db.Users.AsNoTracking()
            .Where(u => u.VolunteerId == volunteerId)
            .Select(u => new VolunteerAccessDto(u.Id, u.Role, u.IsActive, u.PasswordHash == "" && u.GoogleSubject == null,
                _db.AccessLinks.Where(l => l.UserId == u.Id && l.UsedAt == null).Max(l => (DateTime?)l.ExpiresAt)))
            .FirstOrDefaultAsync();

    public async Task<VolunteerDto> CreateAsync(SaveVolunteerRequest request)
    {
        ValidateBirthday(request.BirthDay, request.BirthMonth);
        if (request.ActiveSince > Mapping.Today)
            throw new AppException("A data de entrada no núcleo não pode ser depois de hoje.");
        await SectorService.EnsureExistsAsync(_db, request.SectorId);
        var volunteer = new Volunteer();
        Apply(volunteer, request);
        volunteer.CreatedAt = DateTime.UtcNow;

        _db.Volunteers.Add(volunteer);
        // Quem ja estava no nucleo antes do cadastro nao comeca com as horas zeradas.
        VolunteerStatusHistoryService.Start(_db, volunteer, request.ActiveSince ?? Mapping.Today);
        await _db.SaveChangesAsync();

        return Mapping.ToDto(volunteer, new List<VolunteerProjectDto>(), withPrivate: true);
    }

    /// <summary>
    /// Muda so os campos que vieram no pedido: a tela de quem salva pode estar aberta ha horas, e o que outra pessoa
    /// mudou nos outros campos (a situacao, por exemplo) fica.
    /// </summary>
    public async Task<VolunteerDto> UpdateAsync(Guid id, UpdateVolunteerRequest request)
    {
        var volunteer = await _db.Volunteers
            .Include(v => v.Projects).ThenInclude(pv => pv.Project).ThenInclude(p => p!.Program)
            .FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");

        EnsureNotAnonymized(volunteer);
        var previousStatus = volunteer.Status;
        var previousEmail = volunteer.Email;
        if (request.Has(nameof(request.SectorId)))
        {
            await SectorService.EnsureExistsAsync(_db, request.SectorId);
            volunteer.SectorId = request.SectorId;
        }
        Apply(volunteer, request);
        await SyncAccessAsync(volunteer, previousEmail);
        // Mudou a situacao pelo cadastro: entra no historico a partir de hoje.
        if (volunteer.Status != previousStatus)
            await VolunteerStatusHistoryService.ApplyPeriodAsync(_db, volunteer, volunteer.Status, Mapping.Today, null);
        // Saiu do nucleo: o formulario pergunta se o acesso fica desativado e se as tarefas ficam sem responsavel.
        // Tudo no mesmo SaveChanges da situacao.
        if (volunteer.Status is VolunteerStatus.Inativo or VolunteerStatus.ExMembro)
        {
            if (request.DeactivateAccess) await DeactivateAccessAsync(volunteer.Id);
            if (request.ReleaseTasks)
                foreach (var task in await OpenTasksOf(volunteer.Id).ToListAsync())
                    task.AssignedVolunteerId = null;
        }
        await _db.SaveChangesAsync();

        var projects = volunteer.Projects.Select(Mapping.ToProjectDto).ToList();
        return Mapping.ToDto(volunteer, projects, await TermSignedOnAsync(id), await AccessOfAsync(id),
            withPrivate: true);
    }

    /// <summary>
    /// Desativa o acesso de quem saiu do nucleo. Ninguem desativa o proprio, e o de um administrador so outro
    /// administrador desativa (como em Configuracoes > Acessos).
    /// </summary>
    private async Task DeactivateAccessAsync(Guid volunteerId)
    {
        var access = await _db.Users.FirstOrDefaultAsync(u => u.VolunteerId == volunteerId);
        if (access is null || !access.IsActive) return;
        if (access.Id == _currentUser?.Id)
            throw new AppException("Você não pode desativar o próprio acesso.");
        if (access.Role == UserRole.Administrador && _currentUser?.IsAdmin != true)
            throw AppException.Forbidden("Só um administrador desativa o acesso de outro administrador.");
        access.Deactivate();
        // Como em Configuracoes > Acessos: cada modulo encerra o que a pessoa tinha (as chaves de IA).
        foreach (var module in _onDeactivated)
            await module.OnAccessDeactivatedAsync(_db, access.Id, _currentUser?.Id);
    }

    /// <summary>
    /// O acesso usa o nome e o e-mail do cadastro: o nome acompanha sempre; o e-mail novo vira o login (so quando o
    /// e-mail muda, para nao trocar o login de quem tinha outro por uma edicao qualquer).
    /// </summary>
    private async Task SyncAccessAsync(Volunteer volunteer, string? previousEmail)
    {
        var access = await _db.Users.FirstOrDefaultAsync(u => u.VolunteerId == volunteer.Id);
        if (access is null) return;

        access.Name = volunteer.Name;
        if (volunteer.Email == previousEmail) return;

        if (string.IsNullOrEmpty(volunteer.Email))
            throw new AppException("Este voluntário tem acesso à plataforma: o e-mail é o login e não pode ficar em branco.");
        // O e-mail e o login em toda a plataforma: nao pode repetir nem em outro nucleo.
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Id != access.Id && u.Email.ToLower() == volunteer.Email))
            throw AppException.Conflict("Já existe um acesso com este e-mail.");
        // Com o "Entrar com Google", quem pusesse o proprio e-mail aqui entraria no lugar da pessoa: a mesma regra do link.
        if (_currentUser is null || AccessService.PowerProblem(_currentUser, access) is not null)
            throw AppException.Forbidden(
                "Este acesso tem permissões que você não tem, e o e-mail é o login dele: peça a um administrador (ou à gestão nacional, se for de lá) para trocar.");
        access.ChangeEmail(volunteer.Email);
    }

    /// <summary>
    /// LGPD: troca a exclusao. Apaga nome, contatos, habilidades, observacoes, aniversario, foto, bairro, deslocamento
    /// e turnos, desativa e anonimiza o acesso, apaga os avisos da pessoa e o que os modulos guardam dela (a
    /// candidatura); mantem projetos, atividades e os documentos assinados (guardados para defesa da organizacao), agora
    /// sem identificar a pessoa.
    /// </summary>
    public async Task<VolunteerDto> AnonymizeAsync(Guid id)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");
        if (volunteer.AnonymizedAt.HasValue) throw new AppException("Os dados deste voluntário já foram anonimizados.");
        await EraseTracesAsync(volunteer);

        var photo = volunteer.PhotoStoredName;
        volunteer.Name = RemovedName;
        volunteer.Email = null;
        volunteer.Phone = null;
        volunteer.Skills = null;
        volunteer.Notes = null;
        volunteer.BirthDay = null;
        volunteer.BirthMonth = null;
        volunteer.PhotoStoredName = null;
        volunteer.HomeDistrict = null;
        volunteer.HomeCity = null;
        volunteer.HomeLatitude = null;
        volunteer.HomeLongitude = null;
        volunteer.Transport = null;
        volunteer.AvailabilityMask = 0;
        volunteer.AvailabilityUpdatedAt = null;
        volunteer.AnonymizedAt = DateTime.UtcNow;
        if (volunteer.Status != VolunteerStatus.ExMembro)
            await VolunteerStatusHistoryService.ApplyPeriodAsync(_db, volunteer, VolunteerStatus.ExMembro, Mapping.Today, null);

        await _db.SaveChangesAsync();
        await _db.Notifications.Where(n => n.VolunteerId == id).ExecuteDeleteAsync();
        await _storage.DeleteAsync(photo);

        return await GetAsync(id);
    }

    /// <summary>
    /// Apaga o que identifica a pessoa fora do cadastro dela, sem salvar: o acesso, o nome guardado no historico de
    /// alteracoes e o que os modulos tem (a candidatura). Recusa quem apagaria o proprio acesso e, para o coordenador, o
    /// de um administrador.
    /// </summary>
    private async Task EraseTracesAsync(Volunteer volunteer)
    {
        await DeactivateAccessAsync(volunteer.Id);
        var users = await _db.Users.Where(u => u.VolunteerId == volunteer.Id).ToListAsync();
        var userIds = users.Select(u => u.Id).ToList();

        // Pelo acesso e, se ele ja tinha sido excluido, pelo nome (de quem ainda tem acesso, o nome igual nao conta).
        var name = volunteer.Name;
        var history = await _db.AuditEntries
            .Where(e => (e.UserId != null && userIds.Contains(e.UserId.Value))
                        || (e.UserName == name && !_db.Users.Any(u => u.Id == e.UserId))
                        || (e.EntityType == "Usuário"
                            && (userIds.Contains(e.EntityId)
                                || (e.EntityLabel == name && !_db.Users.Any(u => u.Id == e.EntityId)))))
            .ToListAsync();
        foreach (var entry in history)
        {
            if (entry.UserName == name || (entry.UserId.HasValue && userIds.Contains(entry.UserId.Value)))
                entry.UserName = RemovedName;
            if (entry.EntityType == "Usuário" && (entry.EntityLabel == name || userIds.Contains(entry.EntityId)))
                entry.EntityLabel = RemovedName;
        }

        foreach (var user in users) user.Anonymize(RemovedName);

        var person = new AnonymizedVolunteer(volunteer.Id, volunteer.Email, userIds, RemovedName);
        foreach (var module in _onAnonymized)
            await module.OnVolunteerAnonymizedAsync(_db, person);
    }

    public async Task DeleteAsync(Guid id)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");
        await EraseTracesAsync(volunteer);

        // Os documentos assinados saem junto (cascata); os arquivos deles sao apagados depois.
        var documentFiles = await SignedDocumentService.StoredNamesAsync(_db, id, null);

        _db.Volunteers.Remove(volunteer);
        await _db.SaveChangesAsync();

        if (volunteer.PhotoStoredName is not null) await _storage.DeleteAsync(volunteer.PhotoStoredName);
        await _storage.DeleteManyAsync(documentFiles);
    }

    /// <summary>Troca a foto do voluntario (a imagem ja chega recortada pelo navegador).</summary>
    public async Task<VolunteerDto> SetPhotoAsync(Guid id, IFormFile file)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");
        EnsureNotAnonymized(volunteer);

        if (file is null || !PhotoExtensions.Contains(Path.GetExtension(file.FileName))
            || !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new AppException("Envie uma imagem JPG, PNG ou WEBP.");

        var saved = await _storage.SaveAsync(file);
        var previous = volunteer.PhotoStoredName;

        volunteer.PhotoStoredName = saved.StoredName;
        await _db.SaveChangesAsync();

        if (previous is not null) await _storage.DeleteAsync(previous);
        return await GetAsync(id);
    }

    public async Task<VolunteerDto> RemovePhotoAsync(Guid id)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == id) ?? throw AppException.NotFound("Voluntário");

        var previous = volunteer.PhotoStoredName;
        volunteer.PhotoStoredName = null;
        await _db.SaveChangesAsync();

        if (previous is not null) await _storage.DeleteAsync(previous);
        return await GetAsync(id);
    }

    public async Task<List<ProjectVolunteerDto>> ListByProjectAsync(Guid projectId)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId))
            throw AppException.NotFound("Projeto");

        var links = await _db.ProjectVolunteers
            .AsNoTracking()
            .Include(pv => pv.Volunteer)
            .Where(pv => pv.ProjectId == projectId)
            .OrderBy(pv => pv.Volunteer!.Name)
            .ToListAsync();

        return links.Select(Mapping.ToDto).ToList();
    }

    public async Task<ProjectVolunteerDto> AddToProjectAsync(Guid projectId, AddProjectVolunteerRequest request)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId))
            throw AppException.NotFound("Projeto");

        var volunteerId = request.VolunteerId!.Value;
        if (!await _db.Volunteers.AnyAsync(v => v.Id == volunteerId))
            throw AppException.NotFound("Voluntário");

        if (await _db.ProjectVolunteers.AnyAsync(pv => pv.ProjectId == projectId && pv.VolunteerId == volunteerId))
            throw AppException.Conflict("Este voluntário já participa do projeto.");

        var link = new ProjectVolunteer
        {
            ProjectId = projectId,
            VolunteerId = volunteerId,
            RoleInProject = string.IsNullOrWhiteSpace(request.RoleInProject) ? null : request.RoleInProject.Trim(),
            JoinedAt = DateTime.UtcNow
        };

        _db.ProjectVolunteers.Add(link);
        await _notifications.AddedToTeamAsync(volunteerId, projectId);
        await _db.SaveChangesAsync();

        await _db.Entry(link).Reference(l => l.Volunteer).LoadAsync();
        return Mapping.ToDto(link);
    }

    /// <summary>Funcao no projeto de quem ja esta na equipe; desvincular e vincular de novo perderia o "Desde".</summary>
    public async Task<ProjectVolunteerDto> UpdateRoleInProjectAsync(Guid projectId, Guid volunteerId, string? roleInProject)
    {
        var link = await _db.ProjectVolunteers
                       .Include(pv => pv.Volunteer)
                       .FirstOrDefaultAsync(pv => pv.ProjectId == projectId && pv.VolunteerId == volunteerId)
                   ?? throw AppException.NotFound("Vínculo do voluntário");

        link.RoleInProject = string.IsNullOrWhiteSpace(roleInProject) ? null : roleInProject.Trim();
        await _db.SaveChangesAsync();
        return Mapping.ToDto(link);
    }

    public async Task RemoveFromProjectAsync(Guid projectId, Guid volunteerId)
    {
        var link = await _db.ProjectVolunteers
            .FirstOrDefaultAsync(pv => pv.ProjectId == projectId && pv.VolunteerId == volunteerId)
            ?? throw AppException.NotFound("Vínculo do voluntário");

        if (await _db.Projects.AnyAsync(p => p.Id == projectId && p.OwnerVolunteerId == volunteerId))
            throw new AppException("Este voluntário é o responsável pelo projeto. Troque o responsável antes de desvinculá-lo.");

        _db.ProjectVolunteers.Remove(link);
        await _db.SaveChangesAsync();
    }

    /// <summary>Preenche o voluntario novo.</summary>
    private static void Apply(Volunteer volunteer, SaveVolunteerRequest r)
    {
        volunteer.Name = r.Name.Trim();
        volunteer.Email = CleanEmail(r.Email);
        volunteer.Phone = Clean(r.Phone);
        volunteer.SectorId = r.SectorId;
        volunteer.Skills = Clean(r.Skills);
        volunteer.Notes = Clean(r.Notes);
        volunteer.Status = r.Status!.Value;
        volunteer.BirthDay = r.BirthDay;
        volunteer.BirthMonth = r.BirthMonth;
    }

    /// <summary>So os campos que vieram (o setor, que precisa do banco, fica no UpdateAsync).</summary>
    private static void Apply(Volunteer volunteer, UpdateVolunteerRequest r)
    {
        if (r.Has(nameof(r.Name))) volunteer.Name = Clean(r.Name) ?? throw new AppException("Informe o nome.");
        if (r.Has(nameof(r.Email))) volunteer.Email = CleanEmail(r.Email);
        if (r.Has(nameof(r.Phone))) volunteer.Phone = Clean(r.Phone);
        if (r.Has(nameof(r.Skills))) volunteer.Skills = Clean(r.Skills);
        if (r.Has(nameof(r.Notes))) volunteer.Notes = Clean(r.Notes);
        if (r.Has(nameof(r.Status))) volunteer.Status = r.Status ?? throw new AppException("Selecione a situação.");
        if (r.Has(nameof(r.BirthDay)) || r.Has(nameof(r.BirthMonth)))
        {
            if (r.Has(nameof(r.BirthDay))) volunteer.BirthDay = r.BirthDay;
            if (r.Has(nameof(r.BirthMonth))) volunteer.BirthMonth = r.BirthMonth;
            ValidateBirthday(volunteer.BirthDay, volunteer.BirthMonth);
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? CleanEmail(string? value) => Clean(value)?.ToLowerInvariant();

    /// <summary>Aniversario: dia e mes juntos (ou nenhum), formando uma data que existe (29/02 vale).</summary>
    private static void ValidateBirthday(int? day, int? month)
    {
        if (day.HasValue != month.HasValue)
            throw new AppException("Informe o dia e o mês do aniversário.");

        if (day.HasValue && day.Value > DateTime.DaysInMonth(2000, month!.Value))
            throw new AppException("Esse dia não existe no mês escolhido.");
    }
}
