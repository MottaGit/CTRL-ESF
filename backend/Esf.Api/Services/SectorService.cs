using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Setores do nucleo: todos veem a lista; criar, renomear, trocar a cor e excluir e da coordenacao (Configuracoes >
/// Setores). Excluir deixa os voluntarios e as tarefas dele sem setor.
/// </summary>
public class SectorService
{
    private readonly EsfDbContext _db;

    public SectorService(EsfDbContext db) => _db = db;

    /// <summary>Todos os setores do nucleo, por nome, com quantos voluntarios e tarefas (nao arquivadas) estao em cada um.</summary>
    public async Task<List<SectorListItemDto>> ListAsync()
    {
        var sectors = await _db.Sectors.AsNoTracking().ToListAsync();
        var volunteers = await _db.Volunteers.AsNoTracking()
            .Where(v => v.SectorId != null && v.AnonymizedAt == null)
            .GroupBy(v => v.SectorId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var activities = await _db.Activities.AsNoTracking()
            .Where(a => a.SectorId != null)
            .GroupBy(a => a.SectorId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        return sectors
            .OrderBy(s => SearchText.Fold(s.Name), StringComparer.Ordinal)
            .Select(s => new SectorListItemDto(s.Id, s.Name, s.Color, volunteers.GetValueOrDefault(s.Id),
                activities.GetValueOrDefault(s.Id)))
            .ToList();
    }

    public async Task<SectorListItemDto> CreateAsync(SaveSectorRequest request)
    {
        var name = CleanName(request.Name);
        await EnsureUniqueAsync(name, null);

        var sector = new Sector { Name = name, Color = ColorOf(request.Color), CreatedAt = DateTime.UtcNow };
        _db.Sectors.Add(sector);
        await _db.SaveChangesAsync();
        return new SectorListItemDto(sector.Id, sector.Name, sector.Color, 0, 0);
    }

    public async Task<SectorListItemDto> UpdateAsync(Guid id, SaveSectorRequest request)
    {
        var sector = await _db.Sectors.FirstOrDefaultAsync(s => s.Id == id) ?? throw AppException.NotFound("Setor");
        var name = CleanName(request.Name);
        await EnsureUniqueAsync(name, id);

        sector.Name = name;
        sector.Color = ColorOf(request.Color);
        await _db.SaveChangesAsync();
        return (await ListAsync()).First(s => s.Id == id);
    }

    /// <summary>Exclui o setor: os voluntarios e as tarefas dele (arquivadas inclusive) ficam sem setor.</summary>
    public async Task DeleteAsync(Guid id)
    {
        var sector = await _db.Sectors.FirstOrDefaultAsync(s => s.Id == id) ?? throw AppException.NotFound("Setor");

        foreach (var volunteer in await _db.Volunteers.Where(v => v.SectorId == id).ToListAsync())
            volunteer.SectorId = null;
        var before = _db.IncludeArchivedActivities;
        _db.IncludeArchivedActivities = true;
        try
        {
            foreach (var activity in await _db.Activities.Where(a => a.SectorId == id).ToListAsync())
                activity.SectorId = null;
        }
        finally
        {
            _db.IncludeArchivedActivities = before;
        }
        _db.Sectors.Remove(sector);
        await _db.SaveChangesAsync();
    }

    /// <summary>Confere que o setor e do nucleo (null passa: sem setor).</summary>
    public static async Task EnsureExistsAsync(EsfDbContext db, Guid? sectorId)
    {
        if (sectorId is { } id && !await db.Sectors.AnyAsync(s => s.Id == id))
            throw new AppException("O setor escolhido não existe mais: recarregue a tela.");
    }

    /// <summary>Setor pelo nome, sem diferenca de maiusculas nem de acento (planilha e IA).</summary>
    public static async Task<Sector?> FindByNameAsync(EsfDbContext db, string name)
    {
        var folded = SearchText.Fold(name.Trim());
        return (await db.Sectors.AsNoTracking().ToListAsync()).FirstOrDefault(s => SearchText.Fold(s.Name) == folded);
    }

    /// <summary>Nomes de todos os setores do nucleo, em ordem (listas da planilha e mensagens).</summary>
    public static async Task<List<string>> NamesAsync(EsfDbContext db) =>
        (await db.Sectors.AsNoTracking().Select(s => s.Name).ToListAsync())
        .OrderBy(n => SearchText.Fold(n), StringComparer.Ordinal).ToList();

    /// <summary>Sem espacos sobrando nem repetidos.</summary>
    private static string CleanName(string name)
    {
        var clean = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length == 0) throw new AppException("Informe o nome do setor.");
        return clean.Length <= 40 ? clean : clean[..40];
    }

    private static string ColorOf(string? color) => ProgramAppearance.KnownColor(color) ?? "gray";

    /// <summary>Nome unico no nucleo, sem diferenca de maiusculas nem de acento.</summary>
    private async Task EnsureUniqueAsync(string name, Guid? exceptId)
    {
        var folded = SearchText.Fold(name);
        var names = await _db.Sectors.Where(s => s.Id != exceptId).Select(s => s.Name).ToListAsync();
        var same = names.FirstOrDefault(n => SearchText.Fold(n) == folded);
        if (same is not null) throw AppException.Conflict($"Já existe o setor “{same}”.");
    }
}
