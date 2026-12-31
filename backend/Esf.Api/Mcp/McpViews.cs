using System.ComponentModel;
using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;

namespace Esf.Api.Mcp;

// O que as ferramentas do MCP devolvem: um resumo dos DTOs da tela, com nomes em portugues e sem dado pessoal (de
// voluntario so o nome e, na lista de quem pode receber tarefa, o setor e a carga; nada de e-mail, telefone, foto,
// documentos). Cores, icones e URLs da tela ficam de fora.

public record PessoaView(Guid VoluntarioId, string Nome, string? Funcao);

public record ProjetoResumo(
    Guid Id,
    string Nome,
    // Vazio: projeto sem programa.
    string? Programa,
    ProjectStatus Situacao,
    string? Responsavel,
    string? Bairro,
    string? Cidade,
    DateOnly Inicio,
    DateOnly? PrevisaoTermino,
    bool Atrasado,
    bool Arquivado,
    int Progresso,
    int Tarefas,
    int TarefasConcluidas,
    DateTime? UltimoRegistro)
{
    public static ProjetoResumo From(ProjectListItemDto p) => new(p.Id, p.Name, p.ProgramName, p.Status, p.OwnerName,
        p.District, p.City, p.StartDate, p.EndDateForecast, p.IsLate, p.IsArchived, p.Progress, p.ActivitiesTotal,
        p.ActivitiesDone, p.LastUpdateAt);
}

public record ProjetoDetalhe(
    Guid Id,
    string Nome,
    Guid? ProgramaId,
    string? Programa,
    ProjectStatus Situacao,
    string? Responsavel,
    string? Descricao,
    string? Objetivo,
    string? Beneficiarios,
    string? PublicoAlvo,
    string? Observacoes,
    string? Endereco,
    string? Bairro,
    string? Cidade,
    string? Estado,
    DateOnly Inicio,
    DateOnly? PrevisaoTermino,
    DateOnly? EncerradoEm,
    bool Atrasado,
    bool Arquivado,
    int Progresso,
    int Registros,
    List<PessoaView> Equipe,
    List<IndicadorView> Indicadores,
    List<TarefaView> Tarefas)
{
    public static ProjetoDetalhe From(ProjectDetailDto p) => new(p.Id, p.Name, p.ProgramId, p.ProgramName, p.Status,
        p.OwnerName, p.Description, p.Objective, p.Beneficiaries, p.TargetAudience, p.Notes, p.Address, p.District,
        p.City, p.State, p.StartDate, p.EndDateForecast, p.ClosedOn, p.IsLate, p.IsArchived, p.Progress, p.UpdatesCount,
        p.Volunteers.Select(v => new PessoaView(v.VolunteerId, v.Name, v.RoleInProject)).ToList(),
        p.Indicators.Select(IndicadorView.From).ToList(),
        p.Activities.Select(TarefaView.From).ToList());
}

public record TarefaView(
    Guid Id,
    // Setor que cuida da tarefa (vazio: sem setor).
    string? Setor,
    // Vazios na tarefa so do setor (sem projeto).
    Guid? ProjetoId,
    string? Projeto,
    string Titulo,
    string? Descricao,
    ActivityStatus Situacao,
    bool Urgente,
    Guid? ResponsavelId,
    string? Responsavel,
    DateOnly? Prazo,
    bool Atrasada,
    // O que esta travando (so na Bloqueada).
    string? Bloqueio,
    // Etiquetas do nucleo (nomes).
    List<string> Etiquetas,
    int ChecklistTotal,
    int ChecklistFeitos,
    int Comentarios,
    DateTime? ConcluidaEm,
    // Arquivada: fora das listas e das contagens, ate restaurar.
    bool Arquivada)
{
    public static TarefaView From(ActivityDto a) => new(a.Id, a.Sector?.Name, a.ProjectId, a.ProjectName, a.Title, a.Description, a.Status,
        a.Priority == ActivityPriority.Alta, a.AssignedVolunteerId, a.AssignedVolunteerName, a.DueDate, a.IsLate,
        a.BlockedReason, a.Tags.Select(t => t.Name).ToList(), a.ChecklistTotal, a.ChecklistDone,
        a.CommentsCount, a.CompletedAt, a.ArchivedAt is not null);
}

public record ChecklistView(Guid Id, string Texto, bool Feito, Guid? ResponsavelId, string? Responsavel, DateOnly? Prazo)
{
    public static ChecklistView From(ChecklistItemDto c) => new(c.Id, c.Text, c.Done, c.AssignedVolunteerId, c.AssignedVolunteerName, c.DueDate);
}

public record ComentarioView(string Autor, string Texto, DateTime Em);

public record TarefaDetalhe(TarefaView Tarefa, List<ChecklistView> Checklist, List<ComentarioView> Comentarios, List<string> Anexos)
{
    public static TarefaDetalhe From(ActivityDto a, ActivityDetailsDto d) => new(TarefaView.From(a),
        d.Checklist.Select(ChecklistView.From).ToList(),
        d.Comments.Select(c => new ComentarioView(c.AuthorName, c.Text, c.CreatedAt)).ToList(),
        d.Attachments.Select(f => f.FileName).ToList());
}

/// <summary>Passo de checklist que a IA envia ao criar a tarefa ou acrescentar itens.</summary>
public record ItemNovo(
    [property: Description("O que fazer (até 300 letras).")] string Texto,
    [property: Description("Id do voluntário que cuida do passo (vazio: ninguém em especial).")] Guid? ResponsavelId = null,
    [property: Description("Prazo do passo (AAAA-MM-DD).")] DateOnly? Prazo = null);

// Passo de checklist da pessoa conectada, em qualquer tarefa ("Seus itens" do Inicio).
public record MeuItemView(Guid Id, string Texto, DateOnly? Prazo, Guid TarefaId, string Tarefa, string? Projeto);

// Quem pode receber tarefa: so nome, setor e carga (nada de contato, observacao ou disponibilidade).
public record VoluntarioView(Guid VoluntarioId, string Nome, string? Setor, int TarefasEmAberto, int TarefasAtrasadas);

public record SetoresEEtiquetasView(List<string> Setores, List<string> Etiquetas);

public record AvisoView(Guid Id, string Texto, string? Contexto, Guid? ProjetoId, Guid? TarefaId, DateTime Em, bool Lido)
{
    public static AvisoView From(NotificationDto n) => new(n.Id, n.Message, n.Context, n.ProjectId, n.ActivityId, n.CreatedAt, n.Read);
}

public record AvisosView(int NaoLidos, List<AvisoView> Avisos);

public record RegistroView(Guid Id, DateOnly Dia, string? Tipo, string? Autor, string Texto, int Anexos, DateTime PublicadoEm)
{
    public static RegistroView From(ProjectUpdateDto u) => new(u.Id, u.HappenedOn,
        u.Kind is { } kind ? UpdateKinds.Label(kind) : null, u.AuthorName, RichText.ToPlainText(u.Text),
        u.Attachments.Count, u.CreatedAt);
}

public record PaginaRegistros(int Total, List<RegistroView> Registros);

public record IndicadorView(
    Guid Id,
    string Nome,
    string? Unidade,
    // Vazio: nao informado (diferente de zero).
    decimal? Valor,
    bool Nacional,
    DateTime? AtualizadoEm)
{
    public static IndicadorView From(IndicatorDto i) =>
        new(i.Id, i.Name, i.Unit, i.Value, i.NationalIndicatorId.HasValue, i.ValueUpdatedAt);
}

public record LancamentoView(Guid Id, string Pessoa, DateOnly Dia, decimal Horas, string? OQueFez);

public record HorasView(decimal Total, List<PessoaHorasView> Pessoas, List<LancamentoView> Lancamentos)
{
    public static HorasView From(ProjectHoursDto h) => new(h.Total,
        h.People.Select(p => new PessoaHorasView(p.Name, p.Hours)).ToList(),
        h.Entries.Select(e => new LancamentoView(e.Id, e.VolunteerName, e.Date, e.Hours, e.Description)).ToList());
}

public record PessoaHorasView(string Nome, decimal Horas);

public record MeuProjetoView(Guid Id, string Nome, ProjectStatus Situacao, int Progresso, int Tarefas, DateTime? UltimoRegistro);

public record ResumoView(
    // Null: o acesso nao esta ligado a um voluntario.
    MyActivitiesDto? MinhasTarefas,
    List<TarefaView> MinhasProximasTarefas,
    List<MeuItemView> MeusItensDeChecklist,
    List<MeuProjetoView> MeusProjetos,
    int TarefasAtrasadasNoNucleo,
    int TarefasBloqueadasNoNucleo,
    // Em andamento e sem registro ha mais de 30 dias.
    int ProjetosParados,
    // Voluntarios ativos sem tarefa em aberto.
    List<string> VoluntariosSemTarefa)
{
    public static ResumoView From(DashboardDto d) => new(d.Mine, d.MyTasks.Select(TarefaView.From).ToList(),
        d.MyChecklistItems.Select(i => new MeuItemView(i.Id, i.Text, i.DueDate, i.ActivityId, i.ActivityTitle, i.ProjectName)).ToList(),
        d.MyProjects.Select(p => new MeuProjetoView(p.Id, p.Name, p.Status, p.Progress, p.Tasks, p.LastUpdateAt)).ToList(),
        d.Org.LateTasks, d.Org.BlockedTasks, d.Org.StaleProjects, d.Idle.Select(v => v.Name).ToList());
}

public record BuscaView(
    List<BuscaProjeto> Projetos,
    List<BuscaTarefa> Tarefas,
    List<BuscaRegistro> Registros,
    List<BuscaItem> Programas,
    List<BuscaItem> Voluntarios)
{
    public static BuscaView From(SearchResultsDto s) => new(
        s.Projects.Select(p => new BuscaProjeto(p.Id, p.Name, p.ProgramName, p.Status, p.IsArchived)).ToList(),
        s.Activities.Select(a => new BuscaTarefa(a.Id, a.Title, a.Sector?.Name, a.ProjectId, a.ProjectName, a.Status)).ToList(),
        s.Updates.Select(u => new BuscaRegistro(u.Id, u.ProjectId, u.ProjectName, u.CreatedAt, u.Snippet)).ToList(),
        s.Programs.Select(p => new BuscaItem(p.Id, p.Name)).ToList(),
        s.Volunteers.Select(v => new BuscaItem(v.Id, v.Name)).ToList());
}

public record BuscaProjeto(Guid Id, string Nome, string? Programa, ProjectStatus Situacao, bool Arquivado);

// ProjetoId e Projeto vazios: tarefa so do setor.
public record BuscaTarefa(Guid Id, string Titulo, string? Setor, Guid? ProjetoId, string? Projeto,
    ActivityStatus Situacao);

public record BuscaRegistro(Guid Id, Guid ProjetoId, string Projeto, DateTime PublicadoEm, string Trecho);

public record BuscaItem(Guid Id, string Nome);

/// <summary>O que o assistente do nucleo le ao comecar: o dia, o que o nucleo pediu e o que vale sempre.</summary>
public record OrientacoesView(string Nome, string Nucleo, DateOnly Hoje, string OrientacoesDoNucleo, IReadOnlyList<string> Regras);

public record QuemSouEuView(
    string Nome,
    UserRole Perfil,
    string Nucleo,
    // Null: o acesso nao esta ligado a um voluntario (nao tem "minhas tarefas").
    Guid? VoluntarioId,
    // A chave deixa gravar (criar tarefa, registrar andamento...) ou so consultar.
    bool PodeGravar,
    string Chave);
