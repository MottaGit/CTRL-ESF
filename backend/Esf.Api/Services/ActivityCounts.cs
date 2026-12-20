using Esf.Api.Data;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>Resumo do que fica dentro de uma atividade, para os cards do quadro e a lista do projeto (e as etiquetas).</summary>
public record ActivityCounts(int ChecklistTotal, int ChecklistDone, int Attachments, int Comments, List<TagDto> Tags)
{
    /// <summary>Contagens de varias atividades de uma vez (consultas agrupadas).</summary>
    public static async Task<Dictionary<Guid, ActivityCounts>> ForAsync(EsfDbContext db, IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0) return new Dictionary<Guid, ActivityCounts>();

        var checklist = await db.ActivityChecklistItems
            .Where(i => ids.Contains(i.ActivityId))
            .GroupBy(i => i.ActivityId)
            .Select(g => new { g.Key, Total = g.Count(), Done = g.Count(i => i.Done) })
            .ToDictionaryAsync(x => x.Key, x => (x.Total, x.Done));

        var attachments = await db.ProjectFiles
            .Where(f => f.ActivityId != null && ids.Contains(f.ActivityId.Value))
            .GroupBy(f => f.ActivityId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        var comments = await db.ActivityComments
            .Where(c => ids.Contains(c.ActivityId))
            .GroupBy(c => c.ActivityId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        var tags = await TagService.OfActivitiesAsync(db, ids);

        return ids.Distinct().ToDictionary(id => id, id =>
        {
            var (total, done) = checklist.GetValueOrDefault(id);
            return new ActivityCounts(total, done, attachments.GetValueOrDefault(id), comments.GetValueOrDefault(id),
                tags.GetValueOrDefault(id) ?? new List<TagDto>());
        });
    }
}
