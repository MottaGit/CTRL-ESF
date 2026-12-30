using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class ProjectService
{
    private readonly EsfDbContext _db;
    private readonly NotificationService _notifications;
    private readonly IExternalFolders? _folders;

    public ProjectService(EsfDbContext db, NotificationService notifications, IExternalFolders? folders = null)
    {
        _db = db;
        _notifications = notifications;
        _folders = folders;
    }

    public async Task<List<ProjectListItemDto>> ListAsync(ProjectQuery q)
    {
        var today = Mapping.Today;
        var query = _db.Projects.AsNoTracking();

        if (!q.IncludeArchived)
            query = query.Where(p => !p.IsArchived);

        if (q.Status.HasValue)
            query = query.Where(p => p.Status == q.Status.Value);

        if (q.ProgramId.HasValue)
            query = query.Where(p => p.ProgramId == q.ProgramId.Value);
        else if (q.NoProgram)
            query = query.Where(p => p.ProgramId == null);

        if (q.OwnerVolunteerId.HasValue)
            query = query.Where(p => p.OwnerVolunteerId == q.OwnerVolunteerId.Value);

        if (q.MemberVolunteerId is { } member)
            query = query.Where(p => p.OwnerVolunteerId == member || p.Volunteers.Any(v => v.VolunteerId == member));

        if (q.TagId is { } tagId)
            query = query.Where(p => p.Tags.Any(t => t.TagId == tagId));

        if (q.OnlyLate)
            query = query.Where(p => p.EndDateForecast != null
                                     && p.EndDateForecast < today
                                     && p.Status != ProjectStatus.Concluido
                                     && p.Status != ProjectStatus.Cancelado);

        if (q.OnlyStale)
        {
            var staleIds = DashboardService.StaleProjectsQuery(_db, DateTime.UtcNow.AddDays(-DashboardService.StaleDays))
                .Select(p => p.Id);
            query = query.Where(p => staleIds.Contains(p.Id));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            // Sem diferenciar maiusculas nem acentos ("agua" acha "Água"), como a busca geral.
            var pattern = SearchText.ContainsPattern(SearchText.Fold(q.Search.Trim()));
            query = query.Where(p =>
                EF.Functions.Like(EsfDbContext.Fold(p.Name), pattern, SearchText.Escape)
                || (p.Description != null && EF.Functions.Like(EsfDbContext.Fold(p.Description), pattern, SearchText.Escape))
                || (p.Beneficiaries != null && EF.Functions.Like(EsfDbContext.Fold(p.Beneficiaries), pattern, SearchText.Escape))
                || (p.District != null && EF.Functions.Like(EsfDbContext.Fold(p.District), pattern, SearchText.Escape))
                || (p.City != null && EF.Functions.Like(EsfDbContext.Fold(p.City), pattern, SearchText.Escape))
                || (p.Program != null && EF.Functions.Like(EsfDbContext.Fold(p.Program.Name), pattern, SearchText.Escape)));
        }

        query = q.Sort switch
        {
            "name" => query.OrderBy(p => p.Name),
            "status" => query.OrderBy(p => p.Status).ThenBy(p => p.Name),
            "progress" => query.OrderBy(p => p.Name),
            "deadline" => query.OrderBy(p => p.EndDateForecast ?? DateOnly.MaxValue).ThenBy(p => p.Name),
            _ => query.OrderByDescending(p => p.UpdatedAt)
        };

        var items = await query
            .Select(p => new ProjectListItemDto(
                p.Id,
                p.Name,
                p.ProgramId,
                p.Program != null ? p.Program.Name : null,
                p.Status,
                p.OwnerVolunteerId,
                p.OwnerVolunteer != null ? p.OwnerVolunteer.Name : null,
                p.District,
                p.City,
                p.StartDate,
                p.EndDateForecast,
                p.EndDateForecast != null
                    && p.EndDateForecast < today
                    && p.Status != ProjectStatus.Concluido
                    && p.Status != ProjectStatus.Cancelado,
                p.IsArchived,
                p.Activities.Count,
                p.Activities.Count(a => a.Status == ActivityStatus.Concluida),
                p.Volunteers.Count,
                p.UpdatedAt,
                p.Updates.Max(u => (DateTime?)u.CreatedAt),
                _db.SignedDocuments
                    .Where(d => d.ProjectId == p.Id && d.Kind == SignedDocumentKind.BeneficiaryImageAuthorization)
                    .Max(d => (DateOnly?)d.SignedOn),
                p.Program != null ? p.Program.Icon : p.Icon ?? ProgramAppearance.NoProgramIcon,
                p.Program != null ? p.Program.Color : p.Color ?? ProgramAppearance.NoProgramColor,
                p.Latitude,
                p.Longitude,
                new List<TagDto>()))
            .ToListAsync();

        var tags = await TagService.OfProjectsAsync(_db, items.Select(p => p.Id).ToList());
        items = items.Select(p => tags.TryGetValue(p.Id, out var list) ? p with { Tags = list } : p).ToList();

        // O progresso e calculado em memoria, entao a ordenacao por ele tambem (a lista ja vem por nome).
        return q.Sort == "progress"
            ? items.OrderByDescending(p => p.Progress).ToList()
            : items;
    }

    public async Task<ProjectDetailDto> GetDetailAsync(Guid id)
    {
        var project = await LoadFullAsync(id) ?? throw AppException.NotFound("Projeto");
        var imageAuthorizedOn = await _db.SignedDocuments
            .Where(d => d.ProjectId == id && d.Kind == SignedDocumentKind.BeneficiaryImageAuthorization)
            .MaxAsync(d => (DateOnly?)d.SignedOn);
        var counts = await ActivityCounts.ForAsync(_db, project.Activities.Select(a => a.Id).ToList());
        var updatesCount = await _db.ProjectUpdates.CountAsync(u => u.ProjectId == id);
        var filesCount = await _db.ProjectFiles.CountAsync(f => f.ProjectId == id);
        var folderUrl = _folders is null ? null : await _folders.OfProjectAsync(id);
        var tags = await TagService.OfProjectsAsync(_db, new[] { id });
        return Mapping.ToDetailDto(project, updatesCount, filesCount, imageAuthorizedOn, counts, folderUrl,
            tags.GetValueOrDefault(id));
    }

    /// <summary>
    /// O projeto com tarefas, equipe e indicadores (o que a tela usa em todas as abas). Registros e arquivos, que so
    /// crescem, ficam nas rotas proprias das abas Andamento e Arquivos.
    /// </summary>
    /// <remarks>
    /// Uma consulta por colecao (AsSplitQuery): numa so, o banco devolveria uma linha para cada combinacao de tarefa,
    /// pessoa e indicador.
    /// </remarks>
    public async Task<Project?> LoadFullAsync(Guid id)
    {
        return await _db.Projects
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Program)
            .Include(p => p.OwnerVolunteer)
            .Include(p => p.Activities).ThenInclude(a => a.AssignedVolunteer)
            .Include(p => p.Volunteers).ThenInclude(pv => pv.Volunteer)
            .Include(p => p.Indicators)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<ProjectDetailDto> CreateAsync(SaveProjectRequest request)
    {
        EnsureForecastAfterStart(request.StartDate, request.EndDateForecast);
        await EnsureProgramExistsAsync(request.ProgramId);
        await EnsureOwnerExistsAsync(request.OwnerVolunteerId);

        var project = new Project();
        Apply(project, request);
        project.CreatedAt = DateTime.UtcNow;
        project.UpdatedAt = DateTime.UtcNow;

        // Ficha do programa: descricao e objetivo em branco comecam com os do programa (sempre, com ou sem o modelo).
        if (project.ProgramId is { } programId)
        {
            var program = await _db.Programs.AsNoTracking()
                .Where(p => p.Id == programId)
                .Select(p => new { p.Description, p.Objective })
                .FirstAsync();
            project.Description ??= program.Description;
            project.Objective ??= program.Objective;
        }

        _db.Projects.Add(project);
        await TagService.ApplyAsync(_db, project, request.TagIds);
        var nationals = await NationalIndicatorService.AddActiveToNewProjectAsync(_db, project);
        if (request.UseTemplate && project.ProgramId is { } templateProgramId)
            await ApplyProgramTemplateAsync(project, templateProgramId, nationals);
        await ProjectTeam.EnsureMemberAsync(_db, project.Id, project.OwnerVolunteerId);
        if (project.OwnerVolunteerId.HasValue)
            await _notifications.ProjectOwnerAsync(project.OwnerVolunteerId.Value, project.Id, project.Name);
        await _db.SaveChangesAsync();

        return await GetDetailAsync(project.Id);
    }

    /// <summary>
    /// Muda so os campos que vieram no pedido: a tela de quem salva pode estar aberta ha horas, e o que outra pessoa
    /// mudou nos outros campos fica. O status muda por UpdateStatusAsync.
    /// </summary>
    public async Task<ProjectDetailDto> UpdateAsync(Guid id, UpdateProjectRequest request)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id) ?? throw AppException.NotFound("Projeto");

        if (request.Has(nameof(request.Name)))
            project.Name = Clean(request.Name) ?? throw new AppException("Informe o nome do projeto.");
        if (request.Has(nameof(request.Description))) project.Description = Clean(request.Description);
        if (request.Has(nameof(request.Objective))) project.Objective = Clean(request.Objective);
        if (request.Has(nameof(request.Beneficiaries))) project.Beneficiaries = Clean(request.Beneficiaries);
        if (request.Has(nameof(request.TargetAudience))) project.TargetAudience = Clean(request.TargetAudience);
        if (request.Has(nameof(request.Notes))) project.Notes = Clean(request.Notes);
        if (request.Has(nameof(request.Address))) project.Address = Clean(request.Address);
        if (request.Has(nameof(request.District))) project.District = Clean(request.District);
        if (request.Has(nameof(request.City))) project.City = Clean(request.City);
        if (request.Has(nameof(request.State))) project.State = Clean(request.State);
        if (request.Has(nameof(request.Latitude))) project.Latitude = request.Latitude;
        if (request.Has(nameof(request.Longitude))) project.Longitude = request.Longitude;
        if (request.Has(nameof(request.ProgramId)))
        {
            await EnsureProgramExistsAsync(request.ProgramId);
            project.ProgramId = request.ProgramId;
        }
        if (request.Has(nameof(request.Icon)) || request.Has(nameof(request.Color)))
            SetLook(project, request.Has(nameof(request.Icon)) ? request.Icon : project.Icon,
                request.Has(nameof(request.Color)) ? request.Color : project.Color);
        ApplyDates(project, request);
        await TagService.ChangeAsync(_db, project, request.AddTagIds, request.RemoveTagIds);
        if (request.Has(nameof(request.OwnerVolunteerId)) && request.OwnerVolunteerId != project.OwnerVolunteerId)
        {
            await EnsureOwnerExistsAsync(request.OwnerVolunteerId);
            project.OwnerVolunteerId = request.OwnerVolunteerId;
            await ProjectTeam.EnsureMemberAsync(_db, project.Id, project.OwnerVolunteerId);
            if (project.OwnerVolunteerId.HasValue)
                await _notifications.ProjectOwnerAsync(project.OwnerVolunteerId.Value, project.Id, project.Name);
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return await GetDetailAsync(id);
    }

    /// <summary>
    /// As datas que vieram, conferidas com as que ficam no projeto: a outra pode ter mudado depois que a tela abriu.
    /// </summary>
    private static void ApplyDates(Project project, UpdateProjectRequest request)
    {
        var newStart = request.Has(nameof(request.StartDate));
        var newForecast = request.Has(nameof(request.EndDateForecast));
        var newClosing = request.Has(nameof(request.ClosedOn));

        if (newStart) project.StartDate = request.StartDate ?? throw new AppException("Informe a data de início.");
        if (newForecast) project.EndDateForecast = request.EndDateForecast;
        if (newStart || newForecast) EnsureForecastAfterStart(project.StartDate, project.EndDateForecast);

        if (newClosing)
        {
            if (request.ClosedOn.HasValue && !IsClosed(project.Status))
                throw new AppException("O projeto não está mais encerrado: recarregue a tela para ver a situação atual.");
            project.ClosedOn = request.ClosedOn;
        }
        if ((newStart || newClosing) && project.ClosedOn is { } day) project.ClosedOn = ValidClosedOn(project, day);
    }

    /// <summary>
    /// Muda o status. Concluir ou cancelar grava o dia em que isso aconteceu (o informado ou hoje); voltar a um status
    /// aberto apaga esse dia. Escolher de novo o mesmo status encerrado, sem dia, mantem o que ja havia.
    /// </summary>
    public async Task<ProjectDetailDto> UpdateStatusAsync(Guid id, ProjectStatus status, DateOnly? closedOn = null)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id) ?? throw AppException.NotFound("Projeto");

        var changed = project.Status != status;
        project.Status = status;
        if (!IsClosed(status))
            project.ClosedOn = null;
        else if (closedOn.HasValue)
            project.ClosedOn = ValidClosedOn(project, closedOn.Value);
        else if (changed || project.ClosedOn is null)
            project.ClosedOn = Mapping.Today;
        project.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return await GetDetailAsync(id);
    }

    public async Task<ProjectDetailDto> SetArchivedAsync(Guid id, bool archived)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id) ?? throw AppException.NotFound("Projeto");

        project.IsArchived = archived;
        project.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return await GetDetailAsync(id);
    }

    /// <summary>Exclusao definitiva. Atividades, indicadores, vinculos e registros de arquivos vao em cascata.</summary>
    public async Task<List<string>> DeleteAsync(Guid id)
    {
        var project = await _db.Projects
            .Include(p => p.Files)
            .Include(p => p.Updates).ThenInclude(u => u.Attachments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id) ?? throw AppException.NotFound("Projeto");

        var storedNames = project.Files.Select(f => f.StoredName)
            .Concat(project.Updates.SelectMany(u => u.Attachments).Select(f => f.StoredName))
            .Concat(await SignedDocumentService.StoredNamesAsync(_db, null, id))
            .ToList();

        _db.Projects.Remove(project);
        await _db.SaveChangesAsync();

        return storedNames;
    }

    /// <summary>
    /// Modelo do programa num projeto novo: cria as atividades (sem responsavel; prazo contado do inicio) e os
    /// indicadores (em branco; os nacionais que o projeto ja recebeu nao se repetem).
    /// </summary>
    private async Task ApplyProgramTemplateAsync(Project project, Guid programId, HashSet<Guid> nationalsAlreadyIn)
    {
        var program = await _db.Programs.AsNoTracking()
            .Include(p => p.TemplateActivities)
            .Include(p => p.TemplateIndicators)
            .AsSplitQuery()
            .FirstAsync(p => p.Id == programId);

        var now = DateTime.UtcNow;
        foreach (var item in program.TemplateActivities.OrderBy(a => a.Position))
        {
            _db.Activities.Add(new Activity
            {
                ProjectId = project.Id,
                Title = item.Title,
                Description = item.Description,
                Priority = item.Priority,
                Status = ActivityStatus.AFazer,
                DueDate = item.DueDays.HasValue ? project.StartDate.AddDays(item.DueDays.Value) : null,
                CreatedAt = now
            });
        }

        foreach (var item in program.TemplateIndicators.OrderBy(x => x.Position))
        {
            if (item.NationalIndicatorId is { } nationalId && nationalsAlreadyIn.Contains(nationalId)) continue;
            _db.Indicators.Add(new Indicator
            {
                ProjectId = project.Id,
                NationalIndicatorId = item.NationalIndicatorId,
                Name = item.Name,
                Unit = item.Unit,
                Value = null,
                // Mesma ordem do modelo (a lista de indicadores segue a data de criacao).
                CreatedAt = now.AddTicks(item.Position)
            });
        }
    }

    private static bool IsClosed(ProjectStatus status) => status is ProjectStatus.Concluido or ProjectStatus.Cancelado;

    /// <summary>O dia do encerramento nao pode ser depois de hoje, e a conclusao nao pode ser antes do inicio.</summary>
    private static DateOnly ValidClosedOn(Project project, DateOnly day)
    {
        var concluded = project.Status == ProjectStatus.Concluido;
        if (day > Mapping.Today)
            throw new AppException(concluded
                ? "A data de conclusão não pode ser depois de hoje."
                : "A data do cancelamento não pode ser depois de hoje.");
        if (concluded && day < project.StartDate)
            throw new AppException("A data de conclusão não pode ser antes da data de início.");
        return day;
    }

    private static void EnsureForecastAfterStart(DateOnly? start, DateOnly? forecast)
    {
        if (forecast < start)
            throw new AppException("A previsão de término não pode ser anterior à data de início.");
    }

    /// <summary>Sem programa vale (projeto avulso); com programa, ele precisa existir no nucleo.</summary>
    private async Task EnsureProgramExistsAsync(Guid? programId)
    {
        if (programId is { } id && !await _db.Programs.AnyAsync(p => p.Id == id))
            throw new AppException("O programa informado não existe.");
    }

    private async Task EnsureOwnerExistsAsync(Guid? volunteerId)
    {
        if (volunteerId.HasValue && !await _db.Volunteers.AnyAsync(v => v.Id == volunteerId.Value))
            throw new AppException("O responsável informado não existe.");
    }

    /// <summary>Preenche o projeto novo.</summary>
    private static void Apply(Project project, SaveProjectRequest r)
    {
        project.Name = r.Name.Trim();
        project.Description = Clean(r.Description);
        project.ProgramId = r.ProgramId;
        SetLook(project, r.Icon, r.Color);
        project.OwnerVolunteerId = r.OwnerVolunteerId;
        project.Objective = Clean(r.Objective);
        project.Beneficiaries = Clean(r.Beneficiaries);
        project.TargetAudience = Clean(r.TargetAudience);
        project.Notes = Clean(r.Notes);
        project.Address = Clean(r.Address);
        project.District = Clean(r.District);
        project.City = Clean(r.City);
        project.State = Clean(r.State);
        project.Latitude = r.Latitude;
        project.Longitude = r.Longitude;
        project.StartDate = r.StartDate!.Value;
        project.EndDateForecast = r.EndDateForecast;
        project.Status = r.Status!.Value;
        // Projeto que ja nasce encerrado: o dia informado ou hoje.
        if (IsClosed(project.Status))
            project.ClosedOn = r.ClosedOn is { } day ? ValidClosedOn(project, day) : Mapping.Today;
    }

    /// <summary>
    /// Icone e cor proprios. Guardados mesmo com programa (a tela so os mostra sem): se o projeto sair dele, voltam.
    /// </summary>
    private static void SetLook(Project project, string? icon, string? color)
    {
        project.Icon = ProgramAppearance.KnownIcon(icon);
        project.Color = project.Icon is null ? null : ProgramAppearance.KnownColor(color) ?? ProgramAppearance.NoProgramColor;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
