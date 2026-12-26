using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Esf.Api.Common;
using Microsoft.Extensions.Options;

namespace Esf.Api.Services;

/// <summary>
/// Onde fica o conteudo dos arquivos fora do banco (Azure Blob Storage). So existe quando ha uma conta configurada
/// (<see cref="StorageOptions.UsesBlobs"/>); sem ela, o conteudo continua na tabela StoredFiles. Quem usa e so o
/// <see cref="FileStorageService"/> e a <see cref="StoredFileWorker"/>: o resto do codigo nao sabe onde o arquivo esta.
/// </summary>
public interface IFileBlobs
{
    /// <summary>Grava (ou regrava) o conteudo com o nome do arquivo.</summary>
    Task PutAsync(string storedName, byte[] content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>O conteudo, ou null se nao houver arquivo com esse nome.</summary>
    Task<byte[]?> GetAsync(string storedName, CancellationToken cancellationToken = default);

    /// <summary>Apaga; sem erro se ja nao existir.</summary>
    Task DeleteAsync(string storedName, CancellationToken cancellationToken = default);
}

/// <summary>
/// Conta de armazenamento do Azure. No ar, a API entra com a identidade propria dela no Azure (nenhuma chave guardada);
/// a conexao por texto e para o Azurite, o Blob de mentira dos testes. O conteiner e fechado: ninguem le direto dele.
/// </summary>
public sealed class AzureFileBlobs : IFileBlobs
{
    private readonly BlobContainerClient _container;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _containerReady;

    public AzureFileBlobs(IOptions<StorageOptions> options)
    {
        var storage = options.Value;
        var client = new BlobClientOptions();
        client.Retry.NetworkTimeout = TimeSpan.FromSeconds(30);
        var service = string.IsNullOrWhiteSpace(storage.BlobServiceUrl)
            ? new BlobServiceClient(storage.BlobConnectionString, client)
            : new BlobServiceClient(new Uri(storage.BlobServiceUrl),
                new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned), client);
        _container = service.GetBlobContainerClient(storage.BlobContainer);
    }

    public async Task PutAsync(string storedName, byte[] content, string contentType, CancellationToken cancellationToken = default)
    {
        await EnsureContainerAsync(cancellationToken);
        await _container.GetBlobClient(storedName).UploadAsync(new BinaryData(content),
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } }, cancellationToken);
    }

    public async Task<byte[]?> GetAsync(string storedName, CancellationToken cancellationToken = default)
    {
        try
        {
            var download = await _container.GetBlobClient(storedName).DownloadContentAsync(cancellationToken);
            return download.Value.Content.ToArray();
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            return null;
        }
    }

    public Task DeleteAsync(string storedName, CancellationToken cancellationToken = default) =>
        _container.GetBlobClient(storedName).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots,
            cancellationToken: cancellationToken);

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_containerReady) return;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_containerReady) return;
            await _container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
            _containerReady = true;
        }
        finally
        {
            _gate.Release();
        }
    }
}
