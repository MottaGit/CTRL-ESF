using Esf.Api.Domain.Entities;

namespace Esf.Api.Services;

/// <summary>
/// Quem esta numa tarefa: o responsavel. Conta em "Minhas tarefas", na carga da pessoa, nos avisos e na saida do
/// nucleo. (A visita, que tinha tambem o acompanhante, virou uma etiqueta comum.)
/// </summary>
public static class ActivityPeople
{
    /// <summary>Tarefas de que a pessoa e responsavel.</summary>
    public static IQueryable<Activity> Involving(this IQueryable<Activity> activities, Guid volunteerId) =>
        activities.Where(a => a.AssignedVolunteerId == volunteerId);

    public static bool Involves(this Activity activity, Guid volunteerId) => activity.AssignedVolunteerId == volunteerId;

    /// <summary>O responsavel, se houver.</summary>
    public static List<Guid> Of(Activity activity) =>
        activity.AssignedVolunteerId is { } assigned ? new List<Guid> { assigned } : new List<Guid>();
}
