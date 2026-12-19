using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Quem segue tarefas e projetos. Seguir nao muda nada na tarefa: so decide quem recebe os avisos dela alem de quem
/// esta nela (responsavel e acompanhante).
/// </summary>
public static class Following
{
    /// <summary>A pessoa passa a seguir a tarefa (se ainda nao seguia); grava no proximo SaveChanges.</summary>
    public static async Task FollowActivityAsync(EsfDbContext db, Guid activityId, Guid volunteerId)
    {
        if (db.ActivityFollowers.Local.Any(f => f.ActivityId == activityId && f.VolunteerId == volunteerId)) return;
        if (await db.ActivityFollowers.AnyAsync(f => f.ActivityId == activityId && f.VolunteerId == volunteerId)) return;
        db.ActivityFollowers.Add(new ActivityFollower { ActivityId = activityId, VolunteerId = volunteerId });
    }

    /// <summary>A pessoa passa a seguir o projeto (se ainda nao seguia); grava no proximo SaveChanges.</summary>
    public static async Task FollowProjectAsync(EsfDbContext db, Guid projectId, Guid volunteerId)
    {
        if (db.ProjectFollowers.Local.Any(f => f.ProjectId == projectId && f.VolunteerId == volunteerId)) return;
        if (await db.ProjectFollowers.AnyAsync(f => f.ProjectId == projectId && f.VolunteerId == volunteerId)) return;
        db.ProjectFollowers.Add(new ProjectFollower { ProjectId = projectId, VolunteerId = volunteerId });
    }

    /// <summary>
    /// Quem segue a tarefa (inclusive quem acabou de passar a seguir, ainda nao gravado) e, com withProject, quem segue
    /// o projeto dela.
    /// </summary>
    public static async Task<HashSet<Guid>> OfActivityAsync(EsfDbContext db, Activity activity, bool withProject)
    {
        var ids = await db.ActivityFollowers
            .Where(f => f.ActivityId == activity.Id)
            .Select(f => f.VolunteerId)
            .ToListAsync();
        ids.AddRange(db.ActivityFollowers.Local.Where(f => f.ActivityId == activity.Id).Select(f => f.VolunteerId));

        if (withProject && activity.ProjectId is { } projectId)
            ids.AddRange(await OfProjectAsync(db, projectId));

        return ids.ToHashSet();
    }

    /// <summary>Quem segue o projeto (inclusive quem acabou de passar a seguir).</summary>
    public static async Task<List<Guid>> OfProjectAsync(EsfDbContext db, Guid projectId)
    {
        var ids = await db.ProjectFollowers
            .Where(f => f.ProjectId == projectId)
            .Select(f => f.VolunteerId)
            .ToListAsync();
        ids.AddRange(db.ProjectFollowers.Local.Where(f => f.ProjectId == projectId).Select(f => f.VolunteerId));
        return ids.Distinct().ToList();
    }
}
