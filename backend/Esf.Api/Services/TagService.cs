using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Etiquetas do nucleo: lista, criacao (qualquer pessoa, direto no campo da tarefa ou do projeto), renomear, trocar a
/// cor e excluir (coordenacao, em Configuracoes). Marcar numa tarefa ou num projeto vem pelo salvar deles (TagIds).
/// </summary>
public class TagService
{
    private readonly EsfDbContext _db;

    public TagService(EsfDbContext db) => _db = db;

    /// <summary>Todas as etiquetas do nucleo, por nome, com quantas tarefas (nao arquivadas) e projetos usam cada uma.</summary>
    public async Task<List<TagListItemDto>> ListAsync()
    {
        var tags = await _db.Tags.AsNoTracking()
            .Select(t => new TagListItemDto(t.Id, t.Name, t.Color, t.Activities.Count, t.Projects.Count))
            .ToListAsync();
        return tags.OrderBy(t => SearchText.Fold(t.Name), StringComparer.Ordinal).ToList();
    }

    public async Task<TagListItemDto> CreateAsync(SaveTagRequest request)
    {
        var name = CleanName(request.Name);
        await EnsureUniqueAsync(name, null);

        var tag = new Tag { Name = name, Color = ColorOf(request.Color), CreatedAt = DateTime.UtcNow };
        _db.Tags.Add(tag);
        await _db.SaveChangesAsync();
        return new TagListItemDto(tag.Id, tag.Name, tag.Color, 0, 0);
    }

    public async Task<TagListItemDto> UpdateAsync(Guid id, SaveTagRequest request)
    {
        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id) ?? throw AppException.NotFound("Etiqueta", feminine: true);
        var name = CleanName(request.Name);
        await EnsureUniqueAsync(name, id);

        tag.Name = name;
        tag.Color = ColorOf(request.Color);
        await _db.SaveChangesAsync();
        return (await ListAsync()).First(t => t.Id == id);
    }

    /// <summary>Exclui a etiqueta e tira ela de todas as tarefas (arquivadas inclusive) e projetos.</summary>
    public async Task DeleteAsync(Guid id)
    {
        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id) ?? throw AppException.NotFound("Etiqueta", feminine: true);

        var before = _db.IncludeArchivedActivities;
        _db.IncludeArchivedActivities = true;
        try
        {
            _db.ActivityTags.RemoveRange(await _db.ActivityTags.Where(x => x.TagId == id).ToListAsync());
        }
        finally
        {
            _db.IncludeArchivedActivities = before;
        }
        _db.ProjectTags.RemoveRange(await _db.ProjectTags.Where(x => x.TagId == id).ToListAsync());
        _db.Tags.Remove(tag);
        await _db.SaveChangesAsync();
    }

    /// <summary>
    /// Deixa na tarefa exatamente estas etiquetas (null: nao mexe). A tarefa precisa estar sendo acompanhada pelo
    /// contexto; quem chama salva.
    /// </summary>
    public static async Task ApplyAsync(EsfDbContext db, Activity activity, IReadOnlyCollection<Guid>? tagIds)
    {
        if (tagIds is null) return;
        var wanted = await TagsAsync(db, tagIds);
        var current = db.Entry(activity).State == EntityState.Added
            ? new List<ActivityTag>()
            : await db.ActivityTags.Include(x => x.Tag).Where(x => x.ActivityId == activity.Id).ToListAsync();

        db.ActivityTags.RemoveRange(current.Where(x => !wanted.ContainsKey(x.TagId)));
        foreach (var tag in wanted.Values.Where(t => current.All(x => x.TagId != t.Id)))
            db.ActivityTags.Add(new ActivityTag { Activity = activity, ActivityId = activity.Id, Tag = tag, TagId = tag.Id });
    }

    /// <summary>
    /// Marca e desmarca na tarefa so as etiquetas pedidas: as que outra pessoa mudou enquanto a tela estava aberta ficam.
    /// </summary>
    public static async Task ChangeAsync(EsfDbContext db, Activity activity, IReadOnlyCollection<Guid>? add,
        IReadOnlyCollection<Guid>? remove)
    {
        if (add is null && remove is null) return;
        var current = await db.ActivityTags.Where(x => x.ActivityId == activity.Id).Select(x => x.TagId).ToListAsync();
        await ApplyAsync(db, activity, current.Union(add ?? []).Except(remove ?? []).ToList());
    }

    /// <summary>O mesmo que na tarefa: so as etiquetas marcadas e desmarcadas agora.</summary>
    public static async Task ChangeAsync(EsfDbContext db, Project project, IReadOnlyCollection<Guid>? add,
        IReadOnlyCollection<Guid>? remove)
    {
        if (add is null && remove is null) return;
        var current = await db.ProjectTags.Where(x => x.ProjectId == project.Id).Select(x => x.TagId).ToListAsync();
        await ApplyAsync(db, project, current.Union(add ?? []).Except(remove ?? []).ToList());
    }

    /// <summary>O mesmo que na tarefa (todas de uma vez) para o projeto.</summary>
    public static async Task ApplyAsync(EsfDbContext db, Project project, IReadOnlyCollection<Guid>? tagIds)
    {
        if (tagIds is null) return;
        var wanted = await TagsAsync(db, tagIds);
        var current = db.Entry(project).State == EntityState.Added
            ? new List<ProjectTag>()
            : await db.ProjectTags.Include(x => x.Tag).Where(x => x.ProjectId == project.Id).ToListAsync();

        db.ProjectTags.RemoveRange(current.Where(x => !wanted.ContainsKey(x.TagId)));
        foreach (var tag in wanted.Values.Where(t => current.All(x => x.TagId != t.Id)))
            db.ProjectTags.Add(new ProjectTag { Project = project, ProjectId = project.Id, Tag = tag, TagId = tag.Id });
    }

    /// <summary>Etiquetas de varias tarefas de uma vez, por tarefa e por nome.</summary>
    public static async Task<Dictionary<Guid, List<TagDto>>> OfActivitiesAsync(EsfDbContext db, IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0) return new Dictionary<Guid, List<TagDto>>();
        var rows = await db.ActivityTags.AsNoTracking()
            .Where(x => ids.Contains(x.ActivityId))
            .Select(x => new { x.ActivityId, x.Tag!.Id, x.Tag.Name, x.Tag.Color })
            .ToListAsync();
        return rows.GroupBy(x => x.ActivityId)
            .ToDictionary(g => g.Key, g => Sorted(g.Select(x => new TagDto(x.Id, x.Name, x.Color))));
    }

    /// <summary>Etiquetas de varios projetos de uma vez.</summary>
    public static async Task<Dictionary<Guid, List<TagDto>>> OfProjectsAsync(EsfDbContext db, IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0) return new Dictionary<Guid, List<TagDto>>();
        var rows = await db.ProjectTags.AsNoTracking()
            .Where(x => ids.Contains(x.ProjectId))
            .Select(x => new { x.ProjectId, x.Tag!.Id, x.Tag.Name, x.Tag.Color })
            .ToListAsync();
        return rows.GroupBy(x => x.ProjectId)
            .ToDictionary(g => g.Key, g => Sorted(g.Select(x => new TagDto(x.Id, x.Name, x.Color))));
    }

    public static List<TagDto> Sorted(IEnumerable<TagDto> tags) =>
        tags.OrderBy(t => SearchText.Fold(t.Name), StringComparer.Ordinal).ToList();

    private static async Task<Dictionary<Guid, Tag>> TagsAsync(EsfDbContext db, IReadOnlyCollection<Guid> tagIds)
    {
        var ids = tagIds.Distinct().ToList();
        var tags = await db.Tags.Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        if (tags.Count != ids.Count) throw new AppException("Uma das etiquetas não existe mais: recarregue a tela.");
        return tags;
    }

    /// <summary>Sem espacos sobrando nem repetidos.</summary>
    private static string CleanName(string name)
    {
        var clean = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length == 0) throw new AppException("Informe o nome da etiqueta.");
        return clean.Length <= 40 ? clean : clean[..40];
    }

    private static string ColorOf(string? color) => ProgramAppearance.KnownColor(color) ?? "gray";

    /// <summary>Nome unico no nucleo, sem diferenca de maiusculas nem de acento ("Obra" = "obra" = "Óbra").</summary>
    private async Task EnsureUniqueAsync(string name, Guid? exceptId)
    {
        var folded = SearchText.Fold(name);
        var names = await _db.Tags.Where(t => t.Id != exceptId).Select(t => t.Name).ToListAsync();
        var same = names.FirstOrDefault(n => SearchText.Fold(n) == folded);
        if (same is not null) throw AppException.Conflict($"Já existe a etiqueta “{same}”.");
    }
}
