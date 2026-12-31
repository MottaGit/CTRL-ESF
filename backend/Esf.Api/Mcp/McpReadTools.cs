using System.ComponentModel;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace Esf.Api.Mcp;

/// <summary>
/// Ferramentas de consulta do servidor MCP. Cada uma chama o servico da tela, entao valem o nucleo e o perfil de quem
/// e dono da chave; nenhuma grava nada.
/// </summary>
[McpServerToolType]
public class McpReadTools
{
    private readonly EsfDbContext _db;
    private readonly ICurrentUser _user;
    private readonly McpAccess _access;
    private readonly ProjectService _projects;
    private readonly ActivityService _activities;
    private readonly ProjectUpdateService _updates;
    private readonly IndicatorService _indicators;
    private readonly ProjectHoursService _hours;
    private readonly DashboardService _dashboard;
    private readonly SearchService _search;
    private readonly VolunteerService _volunteers;
    private readonly TagService _tags;
    private readonly NotificationService _notifications;

    public McpReadTools(EsfDbContext db, ICurrentUser user, McpAccess access, ProjectService projects,
        ActivityService activities, ProjectUpdateService updates, IndicatorService indicators, ProjectHoursService hours,
        DashboardService dashboard, SearchService search, VolunteerService volunteers, TagService tags,
        NotificationService notifications)
    {
        _db = db;
        _user = user;
        _access = access;
        _projects = projects;
        _activities = activities;
        _updates = updates;
        _indicators = indicators;
        _hours = hours;
        _dashboard = dashboard;
        _search = search;
        _volunteers = volunteers;
        _tags = tags;
        _notifications = notifications;
    }

    [McpServerTool(Name = "quem_sou_eu", Title = "Quem sou eu", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Quem está conectado: nome, perfil (Administrador, Coordenador ou Usuario), núcleo e se esta chave " +
                 "permite gravar ou só consultar.")]
    public Task<QuemSouEuView> QuemSouEu() => McpRun.Do(async () =>
    {
        var me = _user.RequireId();
        var user = await _db.Users.Where(u => u.Id == me)
            .Select(u => new { Name = u.Volunteer != null ? u.Volunteer.Name : u.Name, u.VolunteerId })
            .FirstAsync();
        var nucleo = await _db.Organizations.Select(o => o.Name).FirstOrDefaultAsync() ?? "";
        return new QuemSouEuView(user.Name, _user.Role ?? UserRole.Usuario, nucleo, user.VolunteerId, _access.CanWrite,
            _access.KeyName);
    });

    [McpServerTool(Name = "minhas_orientacoes", Title = "Minhas orientações", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Só para o assistente do núcleo: o dia de hoje, o que os administradores pediram para ele fazer e não " +
                 "fazer, e as regras que valem sempre. Leia no começo de cada rodada, porque as orientações mudam.")]
    public Task<OrientacoesView> MinhasOrientacoes() => McpRun.Do(async () =>
    {
        if (!_access.IsAssistant)
            throw new AppException("Esta conexão age como uma pessoa, e não como o assistente do núcleo: siga o que a " +
                                   "pessoa pedir. Para ligar uma IA ao assistente, um administrador usa Configurações › Assistente.");
        var assistant = await _db.AiAssistants.AsNoTracking().FirstAsync();
        var nucleo = await _db.Organizations.Select(o => o.Name).FirstOrDefaultAsync() ?? "";
        return new OrientacoesView(assistant.Name, nucleo, Mapping.Today,
            assistant.Guidelines ?? "O núcleo não escreveu orientações: siga a sua programação.", McpSetup.AssistantRules);
    });

    [McpServerTool(Name = "buscar", Title = "Buscar", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Busca geral (como a busca do topo da tela), sem diferenciar acentos: projetos, tarefas, registros " +
                 "de andamento, programas e voluntários (só o nome). Use para achar o id de algo citado pelo nome.")]
    public Task<BuscaView> Buscar([Description("O que procurar (ao menos 2 letras).")] string texto) =>
        McpRun.Do(async () => BuscaView.From(await _search.SearchAsync(texto)));

    [McpServerTool(Name = "listar_projetos", Title = "Listar projetos", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Projetos do núcleo, com situação, progresso e último registro. Por padrão vêm só os não arquivados.")]
    public Task<List<ProjetoResumo>> ListarProjetos(
        [Description("Parte do nome do projeto.")] string? texto = null,
        [Description("Situação: Planejamento, EmAndamento, Pausado, Concluido ou Cancelado.")] ProjectStatus? situacao = null,
        [Description("Id do programa (veja em buscar).")] Guid? programaId = null,
        [Description("Só os projetos sem programa.")] bool semPrograma = false,
        [Description("Só os projetos em que eu sou responsável ou estou na equipe.")] bool soMeus = false,
        [Description("Só os atrasados (passou da previsão de término).")] bool soAtrasados = false,
        [Description("Só os parados: em andamento e sem registro de andamento há mais de 30 dias.")] bool soParados = false,
        [Description("Incluir os arquivados.")] bool incluirArquivados = false) => McpRun.Do(async () =>
    {
        var query = new ProjectQuery
        {
            Search = texto,
            Status = situacao,
            ProgramId = programaId,
            NoProgram = semPrograma,
            OnlyLate = soAtrasados,
            OnlyStale = soParados,
            IncludeArchived = incluirArquivados
        };
        if (soMeus)
        {
            var me = _user.RequireId();
            query.MemberVolunteerId = await _db.Users.Where(u => u.Id == me).Select(u => u.VolunteerId).FirstOrDefaultAsync()
                                      ?? throw new AppException("Este acesso não está ligado a um voluntário, então não tem \"meus projetos\".");
        }
        return (await _projects.ListAsync(query)).Select(ProjetoResumo.From).ToList();
    });

    [McpServerTool(Name = "ver_projeto", Title = "Ver projeto", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Tudo de um projeto: dados, equipe (nomes), indicadores e tarefas.")]
    public Task<ProjetoDetalhe> VerProjeto([Description("Id do projeto.")] Guid projetoId) =>
        McpRun.Do(async () => ProjetoDetalhe.From(await _projects.GetDetailAsync(projetoId)));

    [McpServerTool(Name = "listar_tarefas_do_projeto", Title = "Tarefas do projeto", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Tarefas de um projeto, com situação, responsável, prazo e checklist.")]
    public Task<List<TarefaView>> ListarTarefasDoProjeto([Description("Id do projeto.")] Guid projetoId) =>
        McpRun.Do(async () => (await _activities.ListByProjectAsync(projetoId)).Select(TarefaView.From).ToList());

    [McpServerTool(Name = "listar_tarefas", Title = "Tarefas do núcleo", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Tarefas que estão valendo, como a tela Tarefas: as só de um setor (sem projeto) e as dos projetos em " +
                 "planejamento ou em andamento. Por padrão, só as em aberto; as concluídas vêm só dos últimos 30 dias. Com " +
                 "soArquivadas, vêm as arquivadas no lugar.")]
    public Task<List<TarefaView>> ListarTarefas(
        [Description("Só as deste setor, pelo nome (como em Configurações › Setores do núcleo; sem diferença de acento).")]
        string? setor = null,
        [Description("Só as sem projeto (true) ou só as de projeto (false).")] bool? semProjeto = null,
        [Description("Incluir as concluídas nos últimos 30 dias.")] bool incluirConcluidas = false,
        [Description("Só as arquivadas (de qualquer situação).")] bool soArquivadas = false) =>
        McpRun.Do(async () =>
        {
            var sectorId = await SectorIdAsync(_db, setor);
            return (soArquivadas ? await _activities.ListArchivedAsync() : await _activities.ListBoardAsync())
                .Where(a => sectorId is null || a.Sector?.Id == sectorId)
                .Where(a => semProjeto is null || (a.ProjectId is null) == semProjeto)
                .Where(a => incluirConcluidas || soArquivadas || a.Status != ActivityStatus.Concluida)
                .OrderBy(a => a.DueDate ?? DateOnly.MaxValue).ThenByDescending(a => a.Priority).ThenBy(a => a.Title)
                .Select(TarefaView.From).ToList();
        });

    /// <summary>Setor pelo nome (vazio: nenhum). Nome que nao existe: erro com os setores do nucleo.</summary>
    internal static async Task<Guid?> SectorIdAsync(EsfDbContext db, string? setor)
    {
        if (string.IsNullOrWhiteSpace(setor)) return null;
        if (await SectorService.FindByNameAsync(db, setor) is { } found) return found.Id;
        var names = await SectorService.NamesAsync(db);
        throw new AppException(names.Count == 0
            ? "O núcleo não tem setores."
            : $"Setor “{setor.Trim()}” não existe. Os setores do núcleo: {string.Join(", ", names)}.");
    }

    [McpServerTool(Name = "listar_voluntarios", Title = "Voluntários do núcleo", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Voluntários ativos do núcleo, para escolher o responsável por uma tarefa: id, nome, setor e quantas tarefas " +
                 "cada um tem em aberto e atrasadas. Não traz contato nem outros dados pessoais.")]
    public Task<List<VoluntarioView>> ListarVoluntarios(
        [Description("Só os deste setor, pelo nome (como em Configurações › Setores do núcleo; sem diferença de acento).")]
        string? setor = null) => McpRun.Do(async () =>
    {
        var people = await _volunteers.ListAsync(search: null, onlyActive: true, await SectorIdAsync(_db, setor));
        var load = (await _volunteers.LoadAsync()).ToDictionary(l => l.VolunteerId);
        return people.Select(v => new VoluntarioView(v.Id, v.Name, v.Sector?.Name,
            load.GetValueOrDefault(v.Id)?.OpenActivities ?? 0, load.GetValueOrDefault(v.Id)?.LateActivities ?? 0)).ToList();
    });

    [McpServerTool(Name = "listar_setores_e_etiquetas", Title = "Setores e etiquetas", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Nomes dos setores e das etiquetas do núcleo, para usar ao criar ou atualizar tarefas.")]
    public Task<SetoresEEtiquetasView> ListarSetoresEEtiquetas() => McpRun.Do(async () =>
        new SetoresEEtiquetasView(await SectorService.NamesAsync(_db), (await _tags.ListAsync()).Select(t => t.Name).ToList()));

    [McpServerTool(Name = "meus_avisos", Title = "Meus avisos", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Avisos do sininho de quem está conectado, do mais novo para o mais antigo: tarefas recebidas, prazos " +
                 "chegando ou vencidos, comentários e menções. Consultar não marca como lido.")]
    public Task<AvisosView> MeusAvisos(
        [Description("Trazer também os já lidos mais recentes.")] bool incluirLidos = false) => McpRun.Do(async () =>
    {
        var notifications = await _notifications.ListAsync();
        if (!notifications.Linked)
            throw new AppException("Este acesso não está ligado a um voluntário, então não recebe avisos.");
        return new AvisosView(notifications.UnreadCount,
            notifications.Items.Where(n => incluirLidos || !n.Read).Select(AvisoView.From).ToList());
    });

    [McpServerTool(Name = "minhas_proximas_tarefas", Title = "Minhas próximas tarefas", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Tarefas em aberto de quem está conectado, o prazo mais próximo primeiro.")]
    public Task<List<TarefaView>> MinhasProximasTarefas([Description("Quantas (até 50).")] int quantas = 10) =>
        McpRun.Do(async () => (await _activities.ListUpcomingForUserAsync(_user.RequireId(), Math.Clamp(quantas, 1, 50)))
            .Select(TarefaView.From).ToList());

    [McpServerTool(Name = "ver_tarefa", Title = "Ver tarefa", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Uma tarefa com checklist (com os ids dos itens), comentários e nomes dos anexos.")]
    public Task<TarefaDetalhe> VerTarefa([Description("Id da tarefa.")] Guid tarefaId) => McpRun.Do(async () =>
    {
        var activity = await _activities.GetAsync(tarefaId);
        return TarefaDetalhe.From(activity, await _activities.GetDetailsAsync(tarefaId));
    });

    [McpServerTool(Name = "ver_andamento", Title = "Registros de andamento", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Registros de andamento de um projeto (aba Andamento), do mais recente para o mais antigo, em páginas.")]
    public Task<PaginaRegistros> VerAndamento(
        [Description("Id do projeto.")] Guid projetoId,
        [Description("Quantos pular (para as próximas páginas).")] int pular = 0,
        [Description("Quantos trazer (até 50).")] int quantos = 10) => McpRun.Do(async () =>
    {
        var page = await _updates.ListByProjectAsync(projetoId, Math.Max(0, pular), Math.Clamp(quantos, 1, 50));
        return new PaginaRegistros(page.Total, page.Items.Select(RegistroView.From).ToList());
    });

    [McpServerTool(Name = "ver_indicadores", Title = "Indicadores do projeto", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Indicadores de um projeto. Valor vazio é \"não informado\", diferente de zero.")]
    public Task<List<IndicadorView>> VerIndicadores([Description("Id do projeto.")] Guid projetoId) =>
        McpRun.Do(async () => (await _indicators.ListByProjectAsync(projetoId)).Select(IndicadorView.From).ToList());

    [McpServerTool(Name = "ver_horas_do_projeto", Title = "Horas do projeto", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Horas lançadas no projeto: total, por pessoa e cada lançamento.")]
    public Task<HorasView> VerHorasDoProjeto([Description("Id do projeto.")] Guid projetoId) =>
        McpRun.Do(async () => HorasView.From(await _hours.ListAsync(projetoId)));

    [McpServerTool(Name = "resumo", Title = "Resumo (Início)", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("O que a tela Início mostra: minhas tarefas, itens de checklist e projetos, tarefas atrasadas e bloqueadas do núcleo, " +
                 "projetos parados e voluntários sem tarefa.")]
    public Task<ResumoView> Resumo() =>
        McpRun.Do(async () => ResumoView.From(await _dashboard.GetAsync(_user.RequireId())));
}
