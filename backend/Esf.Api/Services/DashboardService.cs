using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class DashboardService
{
    /// <summary>Projeto em andamento sem relato ha mais que isso aparece como "parado".</summary>
    public const int StaleDays = 30;

    /// <summary>Limite de "Minhas tarefas" (a tela agrupa por prazo e mostra as primeiras).</summary>
    private const int MyTasksLimit = 50;

    /// <summary>Limite de "Seus itens" (passos de checklist da pessoa).</summary>
    private const int MyItemsLimit = 30;

    /// <summary>Tamanho do texto do ultimo registro de cada projeto (a tela mostra poucas linhas).</summary>
    private const int UpdateTextLimit = 280;

    private readonly EsfDbContext _db;

    public DashboardService(EsfDbContext db) => _db = db;

    public async Task<DashboardDto> GetAsync(Guid? currentUserId)
    {
        var today = Mapping.Today;

        // Tarefas em aberto que estao valendo: as sem projeto (dos setores) e as de projetos em planejamento ou em
        // andamento, nao arquivados. O volume de uma organizacao como esta e pequeno, entao o resto e calculado em memoria.
        var open = await _db.Activities
            .AsNoTracking()
            .Include(a => a.Project).ThenInclude(p => p!.Program)
            .Include(a => a.AssignedVolunteer)
            .Current()
            .Where(a => a.Status != ActivityStatus.Concluida)
            .ToListAsync();

        bool IsLate(Activity a) => a.DueDate.HasValue && a.DueDate.Value < today;
        bool IsBlocked(Activity a) => a.Status == ActivityStatus.Bloqueada;

        var idle = await IdleVolunteersAsync(open);

        var staleSince = DateTime.UtcNow.AddDays(-StaleDays);
        var staleProjects = await StaleProjectsQuery(_db, staleSince).CountAsync();

        var org = new OrgSummaryDto(open.Count(IsLate), open.Count(IsBlocked), staleProjects);

        MyActivitiesDto? mine = null;
        var myTasks = new List<ActivityDto>();
        var myProjects = new List<HomeProjectDto>();
        var myVolunteerId = currentUserId.HasValue
            ? await _db.Users.Where(u => u.Id == currentUserId.Value).Select(u => u.VolunteerId).FirstOrDefaultAsync()
            : null;

        if (myVolunteerId.HasValue)
        {
            var volunteerId = myVolunteerId.Value;
            // Na visita, o acompanhante tambem tem a tarefa.
            var myOpen = open.Where(a => a.Involves(volunteerId)).ToList();
            mine = new MyActivitiesDto(myOpen.Count, myOpen.Count(IsLate), myOpen.Count(IsBlocked));

            var tasks = myOpen
                .OrderBy(a => a.DueDate ?? DateOnly.MaxValue)
                .ThenByDescending(a => a.Priority)
                .ThenBy(a => a.Title)
                .Take(MyTasksLimit)
                .ToList();
            var counts = await ActivityCounts.ForAsync(_db, tasks.Select(a => a.Id).ToList());
            myTasks = tasks.Select(a => Mapping.ToDto(a, counts.GetValueOrDefault(a.Id))).ToList();

            myProjects = await MyProjectsAsync(volunteerId, today);
        }

        var myItems = myVolunteerId.HasValue ? await MyChecklistItemsAsync(myVolunteerId.Value) : new List<MyChecklistItemDto>();

        return new DashboardDto(mine, myTasks, myProjects, myItems, org, idle, await SetupAsync());
    }

    /// <summary>
    /// Projetos da pessoa (responsavel ou na equipe), cada um com o ultimo registro de andamento e as tarefas na ordem
    /// da faixa: concluidas primeiro, depois as em aberto por prazo (sem prazo no fim).
    /// </summary>
    private async Task<List<HomeProjectDto>> MyProjectsAsync(Guid volunteerId, DateOnly today)
    {
        var projects = await _db.Projects
            .AsNoTracking()
            .Where(p => !p.IsArchived
                        && (p.Status == ProjectStatus.Planejamento || p.Status == ProjectStatus.EmAndamento)
                        && (p.OwnerVolunteerId == volunteerId || p.Volunteers.Any(v => v.VolunteerId == volunteerId)))
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Icon = p.Program != null ? p.Program.Icon : p.Icon ?? ProgramAppearance.NoProgramIcon,
                Color = p.Program != null ? p.Program.Color : p.Color ?? ProgramAppearance.NoProgramColor,
                ProgramName = p.Program != null ? p.Program.Name : null,
                p.District,
                p.City,
                p.EndDateForecast,
                p.Status,
                LastUpdateAt = p.Updates.Max(u => (DateTime?)u.CreatedAt),
                Tasks = p.Activities
                    .Select(a => new { a.Id, a.Title, a.Status, a.DueDate, a.CompletedAt })
                    .ToList()
            })
            .ToListAsync();

        var lastUpdates = await LastUpdatesAsync(projects.Select(p => p.Id).ToList());

        return projects
            .Select(p =>
            {
                var steps = p.Tasks
                    .OrderBy(t => t.Status != ActivityStatus.Concluida)
                    .ThenBy(t => t.Status == ActivityStatus.Concluida ? t.CompletedAt : null)
                    .ThenBy(t => t.DueDate ?? DateOnly.MaxValue)
                    .ThenBy(t => t.Title)
                    .Select(t => new HomeStepDto(t.Id, t.Title, t.Status,
                        t.Status != ActivityStatus.Concluida && t.DueDate < today))
                    .ToList();
                var done = steps.Count(t => t.Status == ActivityStatus.Concluida);
                return new HomeProjectDto(p.Id, p.Name, p.Icon, p.Color, p.Status,
                    Mapping.ProjectProgress(p.Status, steps.Count, done), p.LastUpdateAt, steps.Count,
                    p.ProgramName, p.District, p.City, p.EndDateForecast, lastUpdates.GetValueOrDefault(p.Id), steps);
            })
            .ToList();
    }

    /// <summary>
    /// Registro mais recente de cada projeto, na mesma ordem da aba Andamento: o dia do que aconteceu e, no empate, a
    /// publicacao. O dia (ProjectUpdate.Day) nao existe no banco, entao a escolha e feita em memoria, so com as datas.
    /// </summary>
    private async Task<Dictionary<Guid, HomeUpdateDto>> LastUpdatesAsync(List<Guid> projectIds)
    {
        var dates = await _db.ProjectUpdates
            .AsNoTracking()
            .Where(u => projectIds.Contains(u.ProjectId))
            .Select(u => new ProjectUpdate { Id = u.Id, ProjectId = u.ProjectId, HappenedOn = u.HappenedOn, CreatedAt = u.CreatedAt })
            .ToListAsync();
        var lastIds = dates
            .GroupBy(u => u.ProjectId)
            .Select(g => g.OrderByDescending(u => u.Day).ThenByDescending(u => u.CreatedAt).First().Id)
            .ToList();

        var updates = await _db.ProjectUpdates
            .AsNoTracking()
            .Include(u => u.AuthorUser).ThenInclude(a => a!.Volunteer)
            .Include(u => u.Attachments)
            .Where(u => lastIds.Contains(u.Id))
            .ToListAsync();

        return updates.ToDictionary(u => u.ProjectId, u =>
        {
            var photo = u.Attachments.OrderBy(f => f.UploadedAt).Select(Mapping.ToDto).FirstOrDefault(f => f.IsImage);
            return new HomeUpdateDto(RichText.Excerpt(u.Text, UpdateTextLimit), Mapping.PersonName(u.AuthorUser), u.Day,
                photo?.ThumbnailUrl ?? photo?.Url);
        });
    }

    /// <summary>
    /// "Seus itens": passos de checklist passados para a pessoa, ainda nao feitos, em tarefas em aberto que estao valendo.
    /// Com prazo primeiro (o mais proximo antes), depois os sem prazo na ordem do checklist.
    /// </summary>
    private async Task<List<MyChecklistItemDto>> MyChecklistItemsAsync(Guid volunteerId)
    {
        var open = _db.Activities.AsNoTracking().Current().Where(a => a.Status != ActivityStatus.Concluida);
        return await _db.ActivityChecklistItems
            .AsNoTracking()
            .Where(i => i.AssignedVolunteerId == volunteerId && !i.Done && open.Any(a => a.Id == i.ActivityId))
            .OrderBy(i => i.DueDate == null)
            .ThenBy(i => i.DueDate)
            .ThenBy(i => i.Activity!.Title)
            .ThenBy(i => i.Position)
            .Take(MyItemsLimit)
            .Select(i => new MyChecklistItemDto(i.Id, i.Text, i.DueDate, i.ActivityId, i.Activity!.Title,
                i.Activity.ProjectId, i.Activity.Project != null ? i.Activity.Project.Name : null,
                i.Activity.Sector != null ? new SectorDto(i.Activity.Sector.Id, i.Activity.Sector.Name, i.Activity.Sector.Color) : null))
            .ToListAsync();
    }

    /// <summary>
    /// Voluntarios ativos (nao anonimizados) sem nenhuma tarefa em aberto, para a coordenacao chamar quem esta parado.
    /// Quem nao esta em nenhum projeto em planejamento ou em andamento vem primeiro; depois, por nome.
    /// </summary>
    private async Task<List<IdleVolunteerDto>> IdleVolunteersAsync(List<Activity> open)
    {
        var busy = open.SelectMany(ActivityPeople.Of).ToHashSet();

        var volunteers = await _db.Volunteers
            .AsNoTracking()
            .Where(v => v.Status == VolunteerStatus.Ativo && v.AnonymizedAt == null)
            .Select(v => new { v.Id, v.Name, v.PhotoStoredName })
            .ToListAsync();

        var projects = await _db.Projects
            .AsNoTracking()
            .Where(p => !p.IsArchived
                        && (p.Status == ProjectStatus.Planejamento || p.Status == ProjectStatus.EmAndamento))
            .Select(p => new { p.OwnerVolunteerId, Team = p.Volunteers.Select(v => v.VolunteerId).ToList() })
            .ToListAsync();

        int ProjectsOf(Guid volunteerId) =>
            projects.Count(p => p.OwnerVolunteerId == volunteerId || p.Team.Contains(volunteerId));

        return volunteers
            .Where(v => !busy.Contains(v.Id))
            .Select(v => new IdleVolunteerDto(v.Id, v.Name, Mapping.PhotoUrl(v.PhotoStoredName), ProjectsOf(v.Id)))
            .OrderBy(v => v.Projects > 0)
            .ThenBy(v => v.Name)
            .ToList();
    }

    /// <summary>Primeiros passos, so enquanto o nucleo nao tem nenhum projeto (nem arquivado).</summary>
    private async Task<SetupDto?> SetupAsync()
    {
        if (await _db.Projects.AnyAsync()) return null;

        var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync();
        return new SetupDto(
            !string.IsNullOrWhiteSpace(organization?.Cnpj) && !string.IsNullOrWhiteSpace(organization?.SignatoryName),
            await _db.Programs.AnyAsync(),
            await _db.Users.CountAsync(u => !u.IsServiceAccount) > 1);
    }

    /// <summary>
    /// Projetos parados: em andamento, nao arquivados, criados ha mais de 30 dias e sem relato desde entao
    /// (o ultimo relato, ou a criacao quando nunca houve um, e anterior ao corte).
    /// </summary>
    public static IQueryable<Project> StaleProjectsQuery(EsfDbContext db, DateTime since) =>
        db.Projects.AsNoTracking().Where(p =>
            p.Status == ProjectStatus.EmAndamento
            && !p.IsArchived
            && p.CreatedAt < since
            && (p.Updates.Max(u => (DateTime?)u.CreatedAt) ?? p.CreatedAt) < since);
}
