using Esf.Api.Domain;

namespace Esf.Api.Common;

/// <summary>Nome de cada setor na tela, nos PDFs e nas planilhas (o do voluntario e o da tarefa).</summary>
public static class SectorNames
{
    public static readonly IReadOnlyList<(VolunteerSector Value, string Label)> All = new[]
    {
        (VolunteerSector.Projetos, "Projetos"), (VolunteerSector.Juridico, "Jurídico"), (VolunteerSector.Pessoas, "Pessoas"),
        (VolunteerSector.Comunicacao, "Comunicação"), (VolunteerSector.Qualidade, "Qualidade"),
        (VolunteerSector.Financeiro, "Financeiro"), (VolunteerSector.Gestao, "Gestão")
    };

    public static string Label(VolunteerSector sector) =>
        All.FirstOrDefault(s => s.Value == sector).Label ?? sector.ToString();
}
