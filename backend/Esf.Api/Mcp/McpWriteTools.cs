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
/// Ferramentas que gravam (so com chave de "consultar e gravar"). Chamam os mesmos servicos e com as mesmas regras das
/// rotas da tela; as rotas correspondentes nao exigem perfil (qualquer um do nucleo pode). Nenhuma exclui nada, e o
/// historico de alteracoes registra a pessoa "via IA". O assistente do nucleo, que trabalha sozinho, tem mais duas
/// travas: nao repete tarefa em aberto nem cobranca sem resposta no mesmo dia.
/// </summary>
[McpServerToolType]
public class McpWriteTools
{
    private readonly EsfDbContext _db;
    private readonly ICurrentUser _user;
    private readonly McpAccess _access;
    private readonly ActivityService _activities;
    private readonly ActivityCommentService _comments;
    private readonly ProjectUpdateService _updates;
    private readonly IndicatorService _indicators;
    private readonly ProjectHoursService _hours;
    private readonly TagService _tags;
    private readonly NotificationService _notifications;

    /// <summary>Itens de checklist por pedido: folga para uma tarefa grande, sem deixar a IA criar centenas por engano.</summary>
    private const int MaxChecklistItems = 50;

    public McpWriteTools(EsfDbContext db, ICurrentUser user, McpAccess access, ActivityService activities,
        ActivityCommentService comments, ProjectUpdateService updates, IndicatorService indicators, ProjectHoursService hours,
        TagService tags, NotificationService notifications)
    {
        _db = db;
        _user = user;
        _access = access;
        _activities = activities;
        _comments = comments;
        _updates = updates;
        _indicators = indicators;
        _hours = hours;
        _tags = tags;
        _notifications = notifications;
    }

    [McpServerTool(Name = "criar_tarefa", Title = "Criar tarefa", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Cria uma tarefa como \"Não iniciada\", já com o checklist e as etiquetas: num projeto ou só de um setor " +
                 "(sem projeto, como uma tarefa da Comunicação ou da gestão do núcleo). O responsável recebe um aviso.")]
    public Task<TarefaView> CriarTarefa(
        [Description("Título (3 a 200 letras).")] string titulo,
        [Description("Id do projeto. Vazio: a tarefa é só do setor.")] Guid? projetoId = null,
        [Description("Setor que cuida, pelo nome (como em Configurações › Setores do núcleo). Vazio: na tarefa sem " +
                     "projeto, o setor de quem está conectado.")] string? setor = null,
        [Description("Descrição.")] string? descricao = null,
        [Description("Id do voluntário responsável (veja em listar_voluntarios ou na equipe em ver_projeto).")] Guid? responsavelId = null,
        [Description("Prazo (AAAA-MM-DD).")] DateOnly? prazo = null,
        [Description("Urgente.")] bool urgente = false,
        [Description("Passos do checklist, na ordem (até 50).")] List<ItemNovo>? checklist = null,
        [Description("Etiquetas, pelo nome (veja em listar_setores_e_etiquetas).")] List<string>? etiquetas = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        var request = McpRun.Valid(new SaveActivityRequest
        {
            Title = titulo.Trim(),
            Description = descricao,
            AssignedVolunteerId = responsavelId,
            Status = ActivityStatus.AFazer,
            Priority = urgente ? ActivityPriority.Alta : ActivityPriority.Media,
            DueDate = prazo,
            ProjectId = projetoId,
            SectorId = await McpReadTools.SectorIdAsync(_db, setor),
            TagIds = await TagIdsAsync(etiquetas)
        });
        if (_access.IsAssistant) await EnsureNewTaskAsync(request);
        return TarefaView.From(await _activities.CreateAsync(request, checklist is { Count: > 0 } ? ItemRequests(checklist) : null));
    });

    [McpServerTool(Name = "atualizar_tarefa", Title = "Atualizar tarefa", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Muda título, descrição, responsável, prazo, urgência, setor, projeto ou etiquetas de uma tarefa. Só o que vier " +
                 "informado muda. Para mudar a situação, use mudar_situacao_da_tarefa.")]
    public Task<TarefaView> AtualizarTarefa(
        [Description("Id da tarefa.")] Guid tarefaId,
        [Description("Título novo.")] string? titulo = null,
        [Description("Descrição nova.")] string? descricao = null,
        [Description("Id do voluntário responsável novo.")] Guid? responsavelId = null,
        [Description("Tirar o responsável.")] bool semResponsavel = false,
        [Description("Prazo novo (AAAA-MM-DD).")] DateOnly? prazo = null,
        [Description("Tirar o prazo.")] bool semPrazo = false,
        [Description("Urgente (true) ou normal (false).")] bool? urgente = null,
        [Description("Setor novo, pelo nome (como em Configurações › Setores do núcleo).")]
        string? setor = null,
        [Description("Levar a tarefa para este projeto (id).")] Guid? projetoId = null,
        [Description("Tirar a tarefa do projeto (fica só do setor).")] bool semProjeto = false,
        [Description("Etiquetas a marcar, pelo nome; as outras da tarefa ficam.")] List<string>? adicionarEtiquetas = null,
        [Description("Etiquetas a desmarcar, pelo nome.")] List<string>? removerEtiquetas = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        // So o que veio entra no pedido: o resto da tarefa nao e tocado (UpdateActivityRequest.Has).
        var request = new UpdateActivityRequest();
        if (titulo is not null) request.Title = titulo.Trim();
        if (descricao is not null) request.Description = descricao;
        if (semResponsavel || responsavelId is not null) request.AssignedVolunteerId = semResponsavel ? null : responsavelId;
        if (semPrazo || prazo is not null) request.DueDate = semPrazo ? null : prazo;
        if (urgente is { } urgent) request.Priority = urgent ? ActivityPriority.Alta : ActivityPriority.Media;
        if (setor is not null) request.SectorId = await McpReadTools.SectorIdAsync(_db, setor);
        if (semProjeto || projetoId is not null) request.ProjectId = semProjeto ? null : projetoId;
        request.AddTagIds = await TagIdsAsync(adicionarEtiquetas);
        request.RemoveTagIds = await TagIdsAsync(removerEtiquetas);
        return TarefaView.From(await _activities.UpdateAsync(tarefaId, McpRun.Valid(request)));
    });

    [McpServerTool(Name = "mudar_situacao_da_tarefa", Title = "Mudar situação da tarefa", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Muda a situação de uma tarefa: AFazer (\"Não iniciada\"), EmAndamento, Bloqueada (diga o que está " +
                 "travando) ou Concluida.")]
    public Task<TarefaView> MudarSituacaoDaTarefa(
        [Description("Id da tarefa.")] Guid tarefaId,
        [Description("Situação nova.")] ActivityStatus situacao,
        [Description("O que está travando (só para Bloqueada, até 300 letras).")] string? motivoDoBloqueio = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        McpRun.Valid(new UpdateActivityStatusRequest { Status = situacao, BlockedReason = motivoDoBloqueio });
        return TarefaView.From(await _activities.UpdateStatusAsync(tarefaId, situacao, motivoDoBloqueio));
    });

    [McpServerTool(Name = "arquivar_tarefa", Title = "Arquivar tarefa", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Arquiva uma tarefa: ela sai das listas e das contagens com tudo o que tem, e volta igual com " +
                 "restaurar_tarefa. Para tarefa feita, prefira mudar a situação para Concluida.")]
    public Task<TarefaView> ArquivarTarefa([Description("Id da tarefa.")] Guid tarefaId) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        return TarefaView.From(await _activities.ArchiveAsync(tarefaId));
    });

    [McpServerTool(Name = "restaurar_tarefa", Title = "Restaurar tarefa", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Tira uma tarefa do arquivo: ela volta como estava (os ids vêm em listar_tarefas com soArquivadas).")]
    public Task<TarefaView> RestaurarTarefa([Description("Id da tarefa.")] Guid tarefaId) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        return TarefaView.From(await _activities.RestoreAsync(tarefaId));
    });

    [McpServerTool(Name = "comentar_tarefa", Title = "Comentar tarefa", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Escreve um comentário numa tarefa, em nome de quem está conectado. O responsável e quem segue a tarefa " +
                 "recebem um aviso no sininho, então serve também para lembrar ou cobrar alguém.")]
    public Task<ComentarioView> ComentarTarefa(
        [Description("Id da tarefa.")] Guid tarefaId,
        [Description("Texto do comentário (até 2000 letras).")] string texto,
        [Description("Ids de outros voluntários a avisar. No texto, escreva também @ e o nome completo de cada um.")]
        List<Guid>? mencionar = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        // O servico ignora quem nao existe; aqui a IA precisa saber que o aviso nao iria a ninguem.
        var mentioned = (mencionar ?? new List<Guid>()).Distinct().ToList();
        if (mentioned.Count > 0 && await _db.Volunteers.CountAsync(v => mentioned.Contains(v.Id)) != mentioned.Count)
            throw new AppException("Um dos voluntários mencionados não existe.");
        if (_access.IsAssistant) await EnsureSomeoneAnsweredAsync(tarefaId);
        var comment = await _comments.AddAsync(tarefaId, McpRun.Valid(new SaveCommentRequest
        {
            Text = texto.Trim(),
            MentionedVolunteerIds = mentioned
        }));
        return new ComentarioView(comment.AuthorName, comment.Text, comment.CreatedAt);
    });

    [McpServerTool(Name = "adicionar_itens_ao_checklist", Title = "Adicionar itens ao checklist", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Acrescenta passos no fim do checklist de uma tarefa que já existe, na ordem em que vierem. Entram todos " +
                 "ou nenhum. Quem ficar responsável por um passo recebe um aviso.")]
    public Task<List<ChecklistView>> AdicionarItensAoChecklist(
        [Description("Id da tarefa.")] Guid tarefaId,
        [Description("Passos novos (até 50 por vez).")] List<ItemNovo> itens) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        if (itens is not { Count: > 0 }) throw new AppException("Informe ao menos um item.");
        return (await _activities.AddChecklistItemsAsync(tarefaId, ItemRequests(itens))).Select(ChecklistView.From).ToList();
    });

    [McpServerTool(Name = "atualizar_item_do_checklist", Title = "Atualizar item do checklist", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Muda o texto, o responsável ou o prazo de um item do checklist. Só o que vier informado muda. Para marcar " +
                 "como feito, use marcar_item_do_checklist.")]
    public Task<ChecklistView> AtualizarItemDoChecklist(
        [Description("Id do item (vem em ver_tarefa).")] Guid itemId,
        [Description("Texto novo (até 300 letras).")] string? texto = null,
        [Description("Id do voluntário que passa a cuidar do passo.")] Guid? responsavelId = null,
        [Description("Tirar o responsável do passo.")] bool semResponsavel = false,
        [Description("Prazo novo do passo (AAAA-MM-DD).")] DateOnly? prazo = null,
        [Description("Tirar o prazo do passo.")] bool semPrazo = false) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        var changesPlan = semResponsavel || responsavelId is not null || semPrazo || prazo is not null;
        if (texto is null && !changesPlan) throw new AppException("Diga o que mudar no item: texto, responsável ou prazo.");
        var textRequest = texto is null ? null : McpRun.Valid(new UpdateChecklistItemRequest { Text = texto.Trim() });

        ChecklistItemDto? item = null;
        if (changesPlan)
        {
            // O servico grava responsavel e prazo juntos: o que nao veio fica como esta no banco.
            var current = await _db.ActivityChecklistItems.Where(i => i.Id == itemId)
                              .Select(i => new { i.AssignedVolunteerId, i.DueDate }).FirstOrDefaultAsync()
                          ?? throw AppException.NotFound("Item do checklist");
            item = await _activities.PlanChecklistItemAsync(itemId, new PlanChecklistItemRequest
            {
                AssignedVolunteerId = semResponsavel ? null : responsavelId ?? current.AssignedVolunteerId,
                DueDate = semPrazo ? null : prazo ?? current.DueDate
            });
        }
        if (textRequest is not null) item = await _activities.UpdateChecklistItemAsync(itemId, textRequest);
        return ChecklistView.From(item!);
    });

    [McpServerTool(Name = "marcar_item_do_checklist", Title = "Marcar item do checklist", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Marca ou desmarca um item do checklist de uma tarefa (os ids dos itens vêm em ver_tarefa).")]
    public Task<ChecklistView> MarcarItemDoChecklist(
        [Description("Id do item.")] Guid itemId,
        [Description("Feito (true) ou não (false).")] bool feito) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        var item = await _activities.UpdateChecklistItemAsync(itemId, new UpdateChecklistItemRequest { Done = feito });
        return ChecklistView.From(item);
    });

    [McpServerTool(Name = "criar_etiqueta", Title = "Criar etiqueta", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Cria uma etiqueta no núcleo, para usar em tarefas. Veja antes em listar_setores_e_etiquetas se alguma já " +
                 "serve: etiqueta repetida com outro nome atrapalha os filtros de todos.")]
    public Task<string> CriarEtiqueta(
        [Description("Nome (até 40 letras).")] string nome,
        [Description("Cor: teal, blue, green, amber, orange, red, purple, pink ou gray (vazio: gray).")] string? cor = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        return (await _tags.CreateAsync(McpRun.Valid(new SaveTagRequest { Name = nome.Trim(), Color = cor }))).Name;
    });

    [McpServerTool(Name = "marcar_aviso_como_lido", Title = "Marcar aviso como lido", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Marca como lido um aviso do sininho de quem está conectado. Use só depois de a pessoa ter visto o aviso.")]
    public Task<string> MarcarAvisoComoLido([Description("Id do aviso (vem em meus_avisos).")] Guid avisoId) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        await _notifications.MarkReadAsync(avisoId);
        return "Aviso marcado como lido.";
    });

    [McpServerTool(Name = "registrar_andamento", Title = "Registrar andamento", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Publica um registro de andamento no projeto (aba Andamento), em nome de quem está conectado. Sem " +
                 "fotos (essas só pela tela). Horas, se informadas, viram um lançamento de horas de quem registra.")]
    public Task<RegistroView> RegistrarAndamento(
        [Description("Id do projeto.")] Guid projetoId,
        [Description("O que aconteceu (texto simples; cada linha vira um parágrafo).")] string texto,
        [Description("Tipo: VisitaTecnica, Obra, AcaoComunidade ou EntregaFinal (vazio: sem tipo).")] ProjectUpdateKind? tipo = null,
        [Description("Dia em que aconteceu (AAAA-MM-DD; vazio: hoje; não pode ser depois de hoje).")] DateOnly? dia = null,
        [Description("Horas que a pessoa dedicou nesse dia.")] decimal? horas = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        // Linhas em branco (separando paragrafos) nao viram paragrafos vazios.
        var lines = texto.Replace("\r\n", "\n").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0) throw new AppException("Escreva o registro de andamento.");
        var request = new CreateProjectUpdateRequest
        {
            Text = RichText.FromPlainText(string.Join('\n', lines)),
            Kind = tipo,
            HappenedOn = dia,
            Hours = horas
        };
        return RegistroView.From(await _updates.CreateAsync(projetoId, request, _user.RequireId()));
    });

    [McpServerTool(Name = "lancar_horas", Title = "Lançar horas", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Lança horas de quem está conectado num projeto (precisa estar na equipe).")]
    public Task<LancamentoView> LancarHoras(
        [Description("Id do projeto.")] Guid projetoId,
        [Description("Horas (ex.: 2.5).")] decimal horas,
        [Description("Dia (AAAA-MM-DD; vazio: hoje).")] DateOnly? dia = null,
        [Description("O que fez (até 300 letras).")] string? oQueFez = null) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        var request = McpRun.Valid(new SaveHourEntryRequest { Date = dia ?? Mapping.Today, Hours = horas, Description = oQueFez });
        var entry = await _hours.CreateAsync(projetoId, request);
        return new LancamentoView(entry.Id, entry.VolunteerName, entry.Date, entry.Hours, entry.Description);
    });

    [McpServerTool(Name = "atualizar_valor_do_indicador", Title = "Atualizar indicador", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Atualiza o valor de um indicador do projeto (os ids vêm em ver_indicadores). Valor vazio volta a " +
                 "\"não informado\", que é diferente de zero.")]
    public Task<IndicadorView> AtualizarValorDoIndicador(
        [Description("Id do indicador.")] Guid indicadorId,
        [Description("Valor novo (vazio: não informado).")] decimal? valor) => McpRun.Do(async () =>
    {
        _access.RequireWrite();
        var request = McpRun.Valid(new UpdateIndicatorRequest { Value = valor });
        return IndicadorView.From(await _indicators.UpdateAsync(indicadorId, request));
    });

    /// <summary>O agente roda sozinho e pode se repetir: tarefa em aberto com o mesmo titulo, no mesmo lugar, ja existe.</summary>
    private async Task EnsureNewTaskAsync(SaveActivityRequest request)
    {
        var title = SearchText.Fold(request.Title);
        var open = await _db.Activities
            .Where(a => a.Status != ActivityStatus.Concluida && a.ProjectId == request.ProjectId
                        && (request.ProjectId != null || a.SectorId == request.SectorId))
            .Select(a => new { a.Id, a.Title })
            .ToListAsync();
        if (open.FirstOrDefault(a => SearchText.Fold(a.Title.Trim()) == title) is { } same)
            throw AppException.Conflict($"A tarefa “{same.Title}” já existe e está em aberto (id {same.Id}). " +
                                        "Atualize essa em vez de criar outra.");
    }

    /// <summary>Uma cobranca por dia: depois do proprio comentario de hoje, so volta a escrever se alguem respondeu.</summary>
    private async Task EnsureSomeoneAnsweredAsync(Guid activityId)
    {
        var last = await _db.ActivityComments
            .Where(c => c.ActivityId == activityId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.AuthorUserId, c.CreatedAt })
            .FirstOrDefaultAsync();
        if (last is not null && last.AuthorUserId == _user.RequireId()
                             && last.CreatedAt >= TextHelpers.BrasiliaDayStartUtc(Mapping.Today))
            throw AppException.Conflict("Você já comentou nesta tarefa hoje e ninguém respondeu ainda. Espere a resposta ou volte amanhã.");
    }

    /// <summary>Os itens com as regras do formulario (todos conferidos antes de gravar qualquer um).</summary>
    private static List<SaveChecklistItemRequest> ItemRequests(List<ItemNovo> items)
    {
        if (items.Count > MaxChecklistItems) throw new AppException($"São no máximo {MaxChecklistItems} itens de checklist por vez.");
        return items.Select(item => McpRun.Valid(new SaveChecklistItemRequest
        {
            Text = item.Texto?.Trim() ?? "",
            AssignedVolunteerId = item.ResponsavelId,
            DueDate = item.Prazo
        })).ToList();
    }

    /// <summary>Etiquetas pelo nome, sem diferenca de acento (nada: nenhuma). Nome que nao existe: erro com as do nucleo.</summary>
    private async Task<List<Guid>?> TagIdsAsync(List<string>? names)
    {
        if (names is not { Count: > 0 }) return null;
        var all = await _tags.ListAsync();
        return names.Select(name =>
        {
            var folded = SearchText.Fold((name ?? "").Trim());
            return all.FirstOrDefault(t => SearchText.Fold(t.Name) == folded)?.Id ?? throw new AppException(all.Count == 0
                ? "O núcleo não tem etiquetas: crie com criar_etiqueta."
                : $"Etiqueta “{name}” não existe. As do núcleo: {string.Join(", ", all.Select(t => t.Name))}. " +
                  "Se nenhuma servir, crie com criar_etiqueta.");
        }).Distinct().ToList();
    }
}
