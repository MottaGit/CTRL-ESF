using Esf.Api.Domain;
using Esf.Api.Domain.Entities;

namespace Esf.Api.Services;

/// <summary>Recortes de tarefa usados em mais de uma tela (quadro, Inicio, carga da pessoa, lembretes).</summary>
public static class ActivityScope
{
    /// <summary>
    /// Tarefas que estao valendo: as sem projeto (so do setor) e as de projetos em planejamento ou em andamento, nao
    /// arquivados. Projeto pausado, concluido ou cancelado tira as tarefas dele da conta.
    /// </summary>
    public static IQueryable<Activity> Current(this IQueryable<Activity> activities) =>
        activities.Where(a => a.ProjectId == null
                              || (!a.Project!.IsArchived
                                  && (a.Project.Status == ProjectStatus.Planejamento
                                      || a.Project.Status == ProjectStatus.EmAndamento)));

    /// <summary>Tarefas sem projeto ou de projeto nao arquivado.</summary>
    public static IQueryable<Activity> NotArchived(this IQueryable<Activity> activities) =>
        activities.Where(a => a.ProjectId == null || !a.Project!.IsArchived);
}
