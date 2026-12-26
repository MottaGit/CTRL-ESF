namespace Esf.Api.Domain.Entities;

/// <summary>
/// Um arquivo enviado (foto, documento, logo) ou gerado pela API; os demais registros apontam para ele pelo
/// <see cref="StoredName"/>. O conteudo entra no banco junto com o registro e depois vai para o Azure Blob Storage, quando
/// ha um configurado (StoredFileWorker). Quem le e apaga e o FileStorageService, que sabe onde ele esta.
/// </summary>
public class StoredFile
{
    /// <summary>Nome gerado pela aplicacao (guid + extensao); e o que aparece em /uploads/{nome}.</summary>
    public string StoredName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    /// <summary>O conteudo, enquanto esta no banco. Null: ja foi para o Blob, com o mesmo <see cref="StoredName"/>.</summary>
    public byte[]? Content { get; set; }

    /// <summary>
    /// Documentos assinados (termos, autorizacoes): nao saem por /uploads, so pelo download com login da
    /// coordenacao, porque trazem CPF, endereco e assinatura.
    /// </summary>
    public bool IsPrivate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Excluido: some de todas as consultas na hora (filtro no EsfDbContext) e minutos depois a StoredFileWorker apaga o
    /// conteudo, onde estiver, e esta linha. A linha fica ate la para um erro no Blob nao deixar um arquivo esquecido.
    /// </summary>
    public DateTime? DeletedAt { get; set; }
}
