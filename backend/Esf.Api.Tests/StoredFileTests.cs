using System.Collections.Concurrent;
using System.Text;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Reports;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>Um Blob em memoria, que pode sair do ar (inteiro ou so para um arquivo).</summary>
internal sealed class FakeFileBlobs : IFileBlobs
{
    public ConcurrentDictionary<string, byte[]> Files { get; } = new();
    public Func<string, bool> Broken { get; set; } = _ => false;

    public Task PutAsync(string storedName, byte[] content, string contentType, CancellationToken cancellationToken = default)
    {
        if (Broken(storedName)) throw new IOException("Blob fora do ar.");
        Files[storedName] = content;
        return Task.CompletedTask;
    }

    public Task<byte[]?> GetAsync(string storedName, CancellationToken cancellationToken = default) =>
        Broken(storedName) ? throw new IOException("Blob fora do ar.") : Task.FromResult(Files.GetValueOrDefault(storedName));

    public Task DeleteAsync(string storedName, CancellationToken cancellationToken = default)
    {
        if (Broken(storedName)) throw new IOException("Blob fora do ar.");
        Files.TryRemove(storedName, out _);
        return Task.CompletedTask;
    }
}

/// <summary>Teste contra um Blob de verdade (o Azurite, no CI): pulado sem a variavel ESF_TEST_BLOB.</summary>
public sealed class BlobFactAttribute : FactAttribute
{
    public const string EnvironmentVariable = "ESF_TEST_BLOB";

    public BlobFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EnvironmentVariable)))
            Skip = $"So roda com um Blob (variavel {EnvironmentVariable}, conexao do Azurite).";
    }
}

/// <summary>O caminho de um arquivo: entra no banco, vai para o Blob, abre dos dois lugares e some dos dois.</summary>
public class StoredFileTests
{
    private static readonly byte[] Bytes = Encoding.ASCII.GetBytes("conteudo do arquivo");

    private static (ServiceProvider Services, StoredFileWorker Worker) Create(DbContextOptions<EsfDbContext> options, IFileBlobs? blobs)
    {
        var services = JobServices.Create(options, blobs);
        return (services, new StoredFileWorker(services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<StoredFileWorker>.Instance, blobs));
    }

    private static async Task AddAsync(TwoNucleos f, string name, bool isPrivate = false, byte[]? content = null)
    {
        await using var system = f.SystemContext();
        system.StoredFiles.Add(new StoredFile
        {
            StoredName = name, ContentType = "image/jpeg", SizeBytes = Bytes.Length, Content = content ?? Bytes, IsPrivate = isPrivate
        });
        await system.SaveChangesAsync();
    }

    private static async Task<StoredFile?> RowAsync(TwoNucleos f, string name)
    {
        await using var system = f.SystemContext();
        system.IncludeDeletedFiles = true;
        return await system.StoredFiles.AsNoTracking().FirstOrDefaultAsync(s => s.StoredName == name);
    }

    private static async Task<T> WithStorageAsync<T>(ServiceProvider services, Func<FileStorageService, Task<T>> action)
    {
        using var scope = services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<FileStorageService>());
    }

    private static async Task DeleteAsync(ServiceProvider services, string name)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<FileStorageService>().DeleteOnSaveAsync(name);
        await scope.ServiceProvider.GetRequiredService<EsfDbContext>().SaveChangesAsync();
    }

    [Fact]
    public async Task FileMovesToTheBlobAndStillOpens()
    {
        var f = await TwoNucleos.CreateAsync();
        var blobs = new FakeFileBlobs();
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        await AddAsync(f, "foto.jpg");
        await AddAsync(f, "termo.pdf", isPrivate: true);

        // Antes da copia, abre do banco.
        Assert.Equal(Bytes, (await WithStorageAsync(services, s => s.FindAsync("foto.jpg")))!.Value.Content);

        Assert.Equal((2, 0), await worker.MoveToBlobsAsync());
        Assert.Equal((0, 0), await worker.MoveToBlobsAsync());

        Assert.Null((await RowAsync(f, "foto.jpg"))!.Content);
        Assert.Equal(Bytes.Length, (await RowAsync(f, "foto.jpg"))!.SizeBytes);
        Assert.Equal(new[] { "foto.jpg", "termo.pdf" }, blobs.Files.Keys.Order());

        // Depois, do Blob; o documento assinado continua sem sair por /uploads.
        Assert.Equal(Bytes, (await WithStorageAsync(services, s => s.FindAsync("foto.jpg")))!.Value.Content);
        Assert.Null(await WithStorageAsync(services, s => s.FindAsync("termo.pdf")));
        Assert.Equal(Bytes, await WithStorageAsync(services, s => s.TryReadAsync("termo.pdf")));
        Assert.Null(await WithStorageAsync(services, s => s.FindAsync("nao-existe.jpg")));
    }

    [Fact]
    public async Task BlobOutageLosesNothingAndDoesNotHoldTheOthers()
    {
        var f = await TwoNucleos.CreateAsync();
        var blobs = new FakeFileBlobs { Broken = name => name == "a.jpg" };
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        await AddAsync(f, "a.jpg");
        await AddAsync(f, "b.jpg");

        Assert.Equal((1, 1), await worker.MoveToBlobsAsync());
        Assert.Equal(Bytes, (await RowAsync(f, "a.jpg"))!.Content);
        Assert.Equal(Bytes, (await WithStorageAsync(services, s => s.FindAsync("a.jpg")))!.Value.Content);
        Assert.Null((await RowAsync(f, "b.jpg"))!.Content);

        blobs.Broken = _ => false;
        Assert.Equal((1, 0), await worker.MoveToBlobsAsync());
        Assert.Null((await RowAsync(f, "a.jpg"))!.Content);
    }

    [Fact]
    public async Task DeletedFileClosesAtOnceAndLeavesTheBlobLater()
    {
        var f = await TwoNucleos.CreateAsync();
        var blobs = new FakeFileBlobs();
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        await AddAsync(f, "foto.jpg");
        await worker.MoveToBlobsAsync();

        await DeleteAsync(services, "foto.jpg");
        Assert.Null(await WithStorageAsync(services, s => s.FindAsync("foto.jpg")));
        Assert.Null(await WithStorageAsync(services, s => s.TryReadAsync("foto.jpg")));

        // Recem-excluido: espera o prazo.
        Assert.Equal(0, await worker.PurgeDeletedAsync(DateTime.UtcNow));
        Assert.True(blobs.Files.ContainsKey("foto.jpg"));

        // Blob fora do ar na hora de apagar: a linha fica, para tentar de novo.
        var later = DateTime.UtcNow + StoredFileWorker.PurgeDelay + TimeSpan.FromMinutes(1);
        blobs.Broken = _ => true;
        Assert.Equal(1, await worker.PurgeDeletedAsync(later));
        Assert.NotNull(await RowAsync(f, "foto.jpg"));

        blobs.Broken = _ => false;
        Assert.Equal(0, await worker.PurgeDeletedAsync(later));
        Assert.Empty(blobs.Files);
        Assert.Null(await RowAsync(f, "foto.jpg"));
    }

    [Fact]
    public async Task WithoutBlobEverythingStaysInTheDatabase()
    {
        var f = await TwoNucleos.CreateAsync();
        var (services, worker) = Create(f.Options, blobs: null);
        await using var _ = services;
        await AddAsync(f, "foto.jpg");
        await AddAsync(f, "fica.jpg");

        Assert.Equal((0, 0), await worker.MoveToBlobsAsync());
        Assert.Equal(Bytes, (await RowAsync(f, "foto.jpg"))!.Content);

        await DeleteAsync(services, "foto.jpg");
        Assert.Equal(0, await worker.PurgeDeletedAsync(DateTime.UtcNow + TimeSpan.FromHours(1)));
        Assert.Null(await RowAsync(f, "foto.jpg"));
        Assert.NotNull(await RowAsync(f, "fica.jpg"));
    }

    [Fact]
    public async Task FileOnlyInTheBlobIsNotForgottenWhenTheBlobIsTurnedOff()
    {
        var f = await TwoNucleos.CreateAsync();
        var (services, worker) = Create(f.Options, new FakeFileBlobs());
        await using var _ = services;
        await AddAsync(f, "foto.jpg");
        await worker.MoveToBlobsAsync();
        await DeleteAsync(services, "foto.jpg");

        var (without, turnedOff) = Create(f.Options, blobs: null);
        await using var __ = without;
        Assert.Equal(1, await turnedOff.PurgeDeletedAsync(DateTime.UtcNow + TimeSpan.FromHours(1)));
        Assert.NotNull(await RowAsync(f, "foto.jpg"));
    }

    [Fact]
    public async Task PhotoAlreadyInTheBlobStillGetsItsVersions()
    {
        var f = await TwoNucleos.CreateAsync();
        var blobs = new FakeFileBlobs();
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        await AddAsync(f, "obra.jpg", content: PhotoPreviewTests.Photo());
        await using (var system = f.SystemContext())
        {
            system.ProjectFiles.Add(new ProjectFile
            {
                ProjectId = f.A.ProjectId, FileName = "obra.jpg", StoredName = "obra.jpg", ContentType = "image/jpeg",
                PreviewState = PreviewState.Pending
            });
            await system.SaveChangesAsync();
        }
        await worker.MoveToBlobsAsync();

        Assert.True(await services.GetRequiredService<JobWorker>().ProcessNextPreviewAsync());
        Assert.Equal((2, 0), await worker.MoveToBlobsAsync());
        Assert.Equal(new[] { "obra.jpg", "obra.r.jpg", "obra.t.jpg" }, blobs.Files.Keys.Order());
        Assert.NotNull(await WithStorageAsync(services, s => s.FindAsync(ImagePreviews.ThumbnailName("obra.jpg"))));
    }

    [PostgresFact]
    public async Task DeletingAPhotoAlsoDeletesItsVersionsFromTheBlob()
    {
        var f = await TwoNucleos.CreateAsync();
        var blobs = new FakeFileBlobs();
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        foreach (var name in new[] { "obra.jpg", "obra.t.jpg", "obra.r.jpg", "outra.jpg" }) await AddAsync(f, name);
        await worker.MoveToBlobsAsync();

        using (var scope = services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<FileStorageService>().DeleteAsync("obra.jpg");
        Assert.Null(await WithStorageAsync(services, s => s.FindAsync("obra.t.jpg")));

        Assert.Equal(0, await worker.PurgeDeletedAsync(DateTime.UtcNow + TimeSpan.FromHours(1)));
        Assert.Equal(new[] { "outra.jpg" }, blobs.Files.Keys);
    }

    /// <summary>O mesmo caminho com a biblioteca do Azure falando com o Azurite.</summary>
    [BlobFact]
    public async Task RoundTripOnARealBlob()
    {
        var blobs = new AzureFileBlobs(Options.Create(new StorageOptions
        {
            BlobConnectionString = Environment.GetEnvironmentVariable(BlobFactAttribute.EnvironmentVariable),
            BlobContainer = $"teste-{Guid.NewGuid():N}"
        }));
        var f = await TwoNucleos.CreateAsync();
        var (services, worker) = Create(f.Options, blobs);
        await using var _ = services;
        await AddAsync(f, "foto.jpg");

        Assert.Equal((1, 0), await worker.MoveToBlobsAsync());
        Assert.Null((await RowAsync(f, "foto.jpg"))!.Content);
        Assert.Equal(Bytes, (await WithStorageAsync(services, s => s.FindAsync("foto.jpg")))!.Value.Content);
        Assert.Null(await blobs.GetAsync("nao-existe.jpg"));

        // Gravar de novo com o mesmo nome fica por cima (versoes das fotos refeitas).
        await blobs.PutAsync("foto.jpg", new byte[] { 1, 2 }, "image/jpeg");
        Assert.Equal(new byte[] { 1, 2 }, await blobs.GetAsync("foto.jpg"));

        await DeleteAsync(services, "foto.jpg");
        Assert.Equal(0, await worker.PurgeDeletedAsync(DateTime.UtcNow + TimeSpan.FromHours(1)));
        Assert.Null(await blobs.GetAsync("foto.jpg"));
        Assert.Null(await RowAsync(f, "foto.jpg"));
        await blobs.DeleteAsync("foto.jpg");
    }
}
