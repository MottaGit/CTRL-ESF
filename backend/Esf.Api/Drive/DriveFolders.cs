using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Drive;

/// <summary>Link da pasta do Google Drive de cada programa e projeto que a rotina do Drive ja criou.</summary>
public class DriveFolders : IExternalFolders
{
    private readonly EsfDbContext _db;

    public DriveFolders(EsfDbContext db) => _db = db;

    public async Task<string?> OfProjectAsync(Guid projectId)
    {
        var folder = await _db.DriveItems
            .Where(i => i.Kind == DriveItemKind.Projeto && i.EntityId == projectId && i.DriveId != null)
            .Select(i => i.DriveId)
            .FirstOrDefaultAsync();
        return folder is null ? null : DriveNames.FolderUrl(folder);
    }

    public Task<Dictionary<Guid, string>> OfProgramsAsync(List<Guid> programIds) =>
        _db.DriveItems.AsNoTracking()
            .Where(i => i.Kind == DriveItemKind.Programa && programIds.Contains(i.EntityId) && i.DriveId != null)
            .Select(i => new { i.EntityId, i.DriveId })
            .ToDictionaryAsync(i => i.EntityId, i => DriveNames.FolderUrl(i.DriveId!));
}
