using Esf.Api.Domain.Entities;

namespace Esf.Api.Common;

/// <summary>
/// Setores com que todo nucleo comeca (os da migracao SetoresDoNucleo, do nucleo criado pela gestao nacional e da
/// demonstracao). Depois cada nucleo mexe na sua lista em Configuracoes > Setores.
/// </summary>
public static class SectorDefaults
{
    public static readonly IReadOnlyList<(string Name, string Color)> All = new[]
    {
        ("Projetos", "teal"), ("Jurídico", "purple"), ("Pessoas", "pink"), ("Comunicação", "orange"),
        ("Qualidade", "green"), ("Financeiro", "amber"), ("Gestão", "blue")
    };

    /// <summary>Os setores iniciais de um nucleo, prontos para gravar.</summary>
    public static List<Sector> For(Guid organizationId) =>
        All.Select(s => new Sector { OrganizationId = organizationId, Name = s.Name, Color = s.Color }).ToList();
}
