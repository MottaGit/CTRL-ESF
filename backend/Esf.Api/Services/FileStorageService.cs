using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Esf.Api.Reports;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Esf.Api.Services;

/// <summary>
/// Arquivos enviados (fotos, documentos, logo) e gerados (termo, relatorio). Todo arquivo tem uma linha em StoredFiles;
/// o conteudo entra no banco com ela e a <see cref="StoredFileWorker"/> o leva para o Azure Blob Storage, quando ha um
/// configurado. A leitura procura primeiro no banco. Nada vai para o disco do servidor, recriado a cada deploy. Os
/// enderecos publicos sao sempre /uploads/{nome}, servidos pela API.
/// </summary>
public class FileStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".heic",
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".txt", ".csv", ".dwg", ".zip"
    };

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private readonly EsfDbContext _db;
    private readonly StorageOptions _options;
    private readonly IFileBlobs? _blobs;

    /// <param name="blobs">Ausente quando nao ha Blob configurado: o conteudo fica no banco.</param>
    public FileStorageService(EsfDbContext db, IOptions<StorageOptions> options, IFileBlobs? blobs = null)
    {
        _db = db;
        _options = options.Value;
        _blobs = blobs;
    }

    /// <summary>
    /// Valida o arquivo e o registra no contexto. Ele e gravado no SaveChanges de quem chamou, junto com o
    /// registro que aponta para ele: os dois entram (ou nao) juntos.
    /// </summary>
    /// <param name="isPrivate">Documentos assinados: nao saem por /uploads, so pelo download com login.</param>
    public async Task<(string StoredName, string ContentType, long Size, string OriginalName)> SaveAsync(IFormFile file,
        bool isPrivate = false)
    {
        if (file is null || file.Length == 0)
            throw new AppException("Selecione um arquivo para enviar.");

        var maxBytes = (long)_options.MaxFileSizeMb * 1024 * 1024;
        if (file.Length > maxBytes)
            throw new AppException($"O arquivo excede o limite de {_options.MaxFileSizeMb} MB.");

        var originalName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(originalName);

        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
            throw new AppException("Formato de arquivo não permitido.");

        var storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? ContentTypeFor(storedName) : file.ContentType;

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer);

        _db.StoredFiles.Add(new StoredFile
        {
            StoredName = storedName,
            ContentType = contentType,
            SizeBytes = buffer.Length,
            Content = buffer.ToArray(),
            IsPrivate = isPrivate,
            CreatedAt = DateTime.UtcNow
        });

        return (storedName, contentType, buffer.Length, originalName);
    }

    /// <summary>Registra um arquivo gerado pela propria API (ex.: o termo assinado online), como no <see cref="SaveAsync"/>.</summary>
    public (string StoredName, string ContentType, long Size) SaveGenerated(byte[] content, string extension, bool isPrivate)
    {
        var storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var contentType = ContentTypeFor(storedName);
        _db.StoredFiles.Add(new StoredFile
        {
            StoredName = storedName,
            ContentType = contentType,
            SizeBytes = content.Length,
            Content = content,
            IsPrivate = isPrivate,
            CreatedAt = DateTime.UtcNow
        });
        return (storedName, contentType, content.Length);
    }

    /// <summary>
    /// Grava com nome escolhido um arquivo publico gerado pela API (as versoes de uma foto), por cima do que houver, no
    /// SaveChanges de quem chamou.
    /// </summary>
    public async Task PutAsync(string storedName, byte[] content)
    {
        var file = await _db.StoredFiles.FirstOrDefaultAsync(f => f.StoredName == storedName);
        if (file is null)
        {
            file = new StoredFile { StoredName = storedName, ContentType = ContentTypeFor(storedName), CreatedAt = DateTime.UtcNow };
            _db.StoredFiles.Add(file);
        }
        file.Content = content;
        file.SizeBytes = content.Length;
    }

    /// <summary>Exclui no SaveChanges de quem chamou (e nao na hora, como o <see cref="DeleteAsync"/>).</summary>
    public async Task DeleteOnSaveAsync(string storedName)
    {
        if (!await _db.StoredFiles.AnyAsync(f => f.StoredName == storedName)) return;
        var stub = new StoredFile { StoredName = storedName };
        _db.StoredFiles.Attach(stub);
        stub.DeletedAt = DateTime.UtcNow;
    }

    /// <summary>Exclui na hora (sem esperar um SaveChanges): usado depois que o registro dono ja saiu.</summary>
    public Task DeleteAsync(string? storedName) =>
        string.IsNullOrWhiteSpace(storedName) ? Task.CompletedTask : DeleteManyAsync(new[] { storedName });

    /// <summary>
    /// Exclui os arquivos e as versoes deles (miniatura e versao do PDF das fotos): param de abrir na hora, e a
    /// <see cref="StoredFileWorker"/> apaga o conteudo minutos depois.
    /// </summary>
    public async Task DeleteManyAsync(IEnumerable<string> storedNames)
    {
        var names = storedNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => Path.GetFileName(name))
            .SelectMany(name => ImagePreviews.Variants(name).Prepend(name))
            .Distinct()
            .ToList();
        if (names.Count == 0) return;

        var now = DateTime.UtcNow;
        await _db.StoredFiles.Where(f => names.Contains(f.StoredName))
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAt, now));
    }

    public async Task<byte[]?> TryReadAsync(string storedName)
    {
        var name = Path.GetFileName(storedName);
        return await ReadAsync(_db.StoredFiles.Where(f => f.StoredName == name));
    }

    /// <summary>O conteudo do arquivo da consulta, esteja no banco ou no Blob; null se nao houver.</summary>
    private async Task<byte[]?> ReadAsync(IQueryable<StoredFile> query)
    {
        var file = await query.AsNoTracking().Select(f => new { f.StoredName, f.Content }).FirstOrDefaultAsync();
        if (file is null) return null;
        if (file.Content is not null) return file.Content;
        return _blobs is null ? null : await _blobs.GetAsync(file.StoredName);
    }

    /// <summary>
    /// Conteudo para servir em /uploads/{nome}. O tipo vem da extensao do nome gerado (nunca do que o
    /// navegador declarou no envio), entao um arquivo nao consegue se passar por pagina HTML.
    /// </summary>
    public async Task<(byte[] Content, string ContentType)?> FindAsync(string storedName)
    {
        var name = Path.GetFileName(storedName);
        var content = await ReadAsync(_db.StoredFiles.Where(f => f.StoredName == name && !f.IsPrivate));
        return content is null ? null : (content, ContentTypeFor(storedName));
    }

    public static string ContentTypeFor(string fileName) =>
        ContentTypes.TryGetContentType(fileName, out var type) ? type : "application/octet-stream";

    /// <summary>
    /// Copia para o banco os arquivos de versoes anteriores que ainda estao na pasta de uploads (por exemplo,
    /// no docker compose, que tem volume). Considera so os arquivos referenciados por algum registro.
    /// </summary>
    public async Task<int> ImportLegacyFilesAsync(string contentRoot)
    {
        var root = Path.IsPathRooted(_options.UploadsPath)
            ? _options.UploadsPath
            : Path.Combine(contentRoot, _options.UploadsPath);
        if (!Directory.Exists(root)) return 0;

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        referenced.UnionWith(await _db.ProjectFiles.Select(f => f.StoredName).ToListAsync());
        referenced.UnionWith(await _db.Volunteers.Where(v => v.PhotoStoredName != null).Select(v => v.PhotoStoredName!).ToListAsync());
        referenced.UnionWith((await _db.Organizations.Where(o => o.LogoUrl != null).Select(o => o.LogoUrl!).ToListAsync())
            .Select(url => url.Split('/').Last()));

        var alreadyStored = (await _db.StoredFiles.Select(f => f.StoredName).ToListAsync()).ToHashSet(StringComparer.Ordinal);

        var imported = 0;
        foreach (var name in referenced.Where(name => !alreadyStored.Contains(name)))
        {
            var path = Path.Combine(root, Path.GetFileName(name));
            if (!File.Exists(path)) continue;

            var content = await File.ReadAllBytesAsync(path);
            _db.StoredFiles.Add(new StoredFile
            {
                StoredName = name,
                ContentType = ContentTypeFor(name),
                SizeBytes = content.Length,
                Content = content,
                CreatedAt = File.GetLastWriteTimeUtc(path)
            });

            // Um por vez, para nao segurar todos os arquivos em memoria.
            await _db.SaveChangesAsync();
            _db.ChangeTracker.Clear();
            imported++;
        }

        return imported;
    }
}
