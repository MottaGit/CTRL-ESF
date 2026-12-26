using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Leva o conteudo dos arquivos do banco para o Blob e apaga de vez os que foram excluidos. O envio grava no banco,
/// no mesmo SaveChanges do registro que aponta para o arquivo (os dois entram juntos, ou nenhum); depois, esta rotina
/// copia para o Blob e esvazia o conteudo no banco. Com o Blob fora do ar, nada se perde: o arquivo continua no banco,
/// abrindo normalmente, ate a proxima tentativa. Os arquivos antigos passam por aqui do mesmo jeito.
/// </summary>
public class StoredFileWorker : BackgroundService
{
    /// <summary>
    /// Espera entre excluir e apagar de vez: maior que o tempo de um envio ao Blob, para a copia que outro servidor
    /// estivesse fazendo (os dois ficam no ar durante um deploy) nao recriar o arquivo depois de apagado.
    /// </summary>
    public static readonly TimeSpan PurgeDelay = TimeSpan.FromMinutes(5);

    private const int BatchSize = 50;
    private static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ErrorWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    private readonly IServiceScopeFactory _scopes;
    private readonly IFileBlobs? _blobs;
    private readonly ILogger<StoredFileWorker> _logger;

    public StoredFileWorker(IServiceScopeFactory scopes, ILogger<StoredFileWorker> logger, IFileBlobs? blobs = null)
    {
        _scopes = scopes;
        _logger = logger;
        _blobs = blobs;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = IdleWait;
            try
            {
                var (moved, failed) = await MoveToBlobsAsync(stoppingToken);
                failed += await PurgeDeletedAsync(DateTime.UtcNow, stoppingToken);
                if (failed > 0) wait = ErrorWait;
                else if (moved == BatchSize) wait = Pause;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro na rotina dos arquivos guardados.");
                wait = ErrorWait;
            }

            try
            {
                await Task.Delay(wait, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Copia para o Blob uma leva dos arquivos que ainda tem o conteudo no banco. Um que falhe fica para depois e nao
    /// segura os outros. Sem Blob configurado, nao faz nada.
    /// </summary>
    public async Task<(int Moved, int Failed)> MoveToBlobsAsync(CancellationToken stoppingToken = default)
    {
        if (_blobs is null) return (0, 0);

        List<string> names;
        using (var scope = _scopes.CreateScope())
        {
            names = await scope.ServiceProvider.GetRequiredService<EsfDbContext>().StoredFiles
                .Where(f => f.Content != null)
                .OrderBy(f => f.CreatedAt)
                .Select(f => f.StoredName)
                .Take(BatchSize)
                .ToListAsync(stoppingToken);
        }

        int moved = 0, failed = 0;
        foreach (var name in names)
        {
            try
            {
                await MoveAsync(_blobs, name, stoppingToken);
                moved++;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                failed++;
                _logger.LogError(ex, "Nao foi possivel levar {StoredName} para o Blob; continua no banco.", name);
            }
            await Task.Delay(Pause, stoppingToken);
        }

        if (moved > 0) _logger.LogInformation("{Count} arquivo(s) levado(s) do banco para o Blob.", moved);
        return (moved, failed);
    }

    // Um contexto por arquivo, para nao segurar todos na memoria.
    private async Task MoveAsync(IFileBlobs blobs, string name, CancellationToken stoppingToken)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EsfDbContext>();
        var file = await db.StoredFiles.FirstOrDefaultAsync(f => f.StoredName == name, stoppingToken);
        if (file?.Content is not { } content) return;

        await blobs.PutAsync(name, content, file.ContentType, stoppingToken);
        file.Content = null;
        try
        {
            await db.SaveChangesAsync(stoppingToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // O arquivo foi apagado de vez durante a copia: a copia sai tambem.
            await blobs.DeleteAsync(name, stoppingToken);
        }
    }

    /// <summary>Apaga de vez, do Blob e do banco, os arquivos excluidos ha mais de <see cref="PurgeDelay"/>. Devolve quantos falharam.</summary>
    public async Task<int> PurgeDeletedAsync(DateTime now, CancellationToken stoppingToken = default)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EsfDbContext>();
        db.IncludeDeletedFiles = true;

        var limit = now - PurgeDelay;
        var deleted = await db.StoredFiles
            .Where(f => f.DeletedAt != null && f.DeletedAt < limit)
            .OrderBy(f => f.DeletedAt)
            .Select(f => new { f.StoredName, OnlyInBlob = f.Content == null })
            .Take(BatchSize)
            .ToListAsync(stoppingToken);

        var failed = 0;
        foreach (var file in deleted)
        {
            try
            {
                if (_blobs is not null)
                    await _blobs.DeleteAsync(file.StoredName, stoppingToken);
                else if (file.OnlyInBlob)
                    // O Blob foi desligado da configuracao: guarda a linha, senao ninguem mais saberia que falta apagar la.
                    throw new InvalidOperationException("O conteudo esta no Blob, que nao esta configurado.");

                var stub = new StoredFile { StoredName = file.StoredName };
                db.StoredFiles.Attach(stub);
                db.StoredFiles.Remove(stub);
                await db.SaveChangesAsync(stoppingToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Outro servidor apagou ao mesmo tempo.
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                failed++;
                _logger.LogError(ex, "Nao foi possivel apagar de vez o arquivo {StoredName}.", file.StoredName);
            }
            db.ChangeTracker.Clear();
        }
        return failed;
    }
}
