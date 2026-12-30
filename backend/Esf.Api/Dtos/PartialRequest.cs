using System.Runtime.CompilerServices;

namespace Esf.Api.Dtos;

/// <summary>
/// Mudanca em algo que ja existe (PATCH): so muda o campo que veio no pedido. Vazio (null) limpa o campo; ausente, ele
/// fica como esta no banco, mesmo que a tela de quem salva esteja com um valor antigo.
/// Cada campo se declara assim: public string? Name { get; set => Set(ref field, value); }
/// </summary>
public abstract class PartialRequest
{
    // O leitor de JSON so chama o "set" do que veio: e assim que "vazio" e "ausente" se separam.
    private readonly HashSet<string> _sent = new();

    /// <summary>O campo veio no pedido (vazio ou nao).</summary>
    public bool Has(string property) => _sent.Contains(property);

    protected void Set<T>(ref T target, T value, [CallerMemberName] string property = "")
    {
        target = value;
        _sent.Add(property);
    }
}
