using System.Text.Json;
using System.Text.Json.Serialization;
using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Dtos;

namespace Esf.Api.Services;

/// <summary>
/// Regras das respostas da inscricao: conferir o que veio contra o catalogo, guardar em JSON e calcular a nota de
/// encaixe por area. A nota orienta a conversa; quem decide e a equipe.
/// Pontos: forma de contribuir escolhida (a primeira +4, as outras +3), habilidade (ja fiz +0,5, faco bem +1, posso
/// ensinar +1,5), papel no grupo ligado a area (+1) e registro profissional da area (+1). Cada area vai de 0 a 100%
/// do maximo possivel nela.
/// </summary>
public static class ApplicationScoring
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(ApplicationAnswers answers) => JsonSerializer.Serialize(answers, Json);

    public static ApplicationAnswers Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new ApplicationAnswers();
        try
        {
            return JsonSerializer.Deserialize<ApplicationAnswers>(json, Json) ?? new ApplicationAnswers();
        }
        catch (JsonException)
        {
            return new ApplicationAnswers();
        }
    }

    /// <summary>Confere as respostas contra o catalogo e limpa espacos. Erro em portugues, para a tela mostrar.</summary>
    public static void Validate(ApplicationAnswers a)
    {
        static void Fail(string message) => throw new AppException(message);
        static bool In(IEnumerable<string> list, string? value) => value is not null && list.Contains(value);

        if (a.EducationLevel is not null && !In(ApplicationCatalog.EducationLevels, a.EducationLevel))
            Fail("Escolha a formação numa das opções.");
        if (a.EducationStatus is not null && !In(ApplicationCatalog.EducationStatuses, a.EducationStatus))
            Fail("Diga se a formação está concluída ou em andamento.");
        a.Sources = a.Sources.Distinct().ToList();
        if (a.Sources.Any(s => !In(ApplicationCatalog.Sources, s)))
            Fail("Escolha como chegou até a gente numa das opções.");

        a.Ways = a.Ways.Distinct().ToList();
        if (a.Ways.Any(w => ApplicationCatalog.Ways.All(k => k.Key != w)))
            Fail("Alguma forma de contribuir escolhida não existe mais. Recarregue a página.");
        if (a.Ways.Count is < 1 or > ApplicationCatalog.MaxWays)
            Fail($"Escolha de uma a {ApplicationCatalog.MaxWays} formas de contribuir no passo 2.");
        if (a.Commitments.Keys.Any(k => ApplicationCatalog.Commitments.All(c => c.Key != k))
            || ApplicationCatalog.Commitments.Any(c => !In(ApplicationCatalog.CommitmentAnswers, a.Commitments.GetValueOrDefault(c.Key))))
            Fail("Responda cada item de \"Na prática\" no passo 2.");

        if (a.Pairs.Count != ApplicationCatalog.Pairs.Length || a.Pairs.Any(p => p is < 0 or > 4))
            Fail("Marque uma bolinha em cada par do passo 3.");
        a.GroupRoles = a.GroupRoles.Distinct().ToList();
        if (a.GroupRoles.Count is < 1 or > 2 || a.GroupRoles.Any(r => ApplicationCatalog.GroupRoles.All(g => g.Key != r)))
            Fail("Escolha uma ou duas opções em \"num trabalho em grupo\".");
        if (!In(ApplicationCatalog.LeadDone, a.LeadDone)) Fail("Diga se você já liderou um grupo ou um projeto.");
        if (!In(ApplicationCatalog.LeadInterest, a.LeadInterest)) Fail("Diga se toparia liderar no ESF.");

        if (a.Skills.Any(s => ApplicationCatalog.Skills.All(k => k.Key != s.Key) || s.Value is < 1 or > 3))
            Fail("Alguma habilidade marcada não existe mais. Recarregue a página.");
        a.Credentials = a.Credentials.Distinct().ToList();
        if (a.Credentials.Any(c => ApplicationCatalog.Credentials.All(k => k.Key != c)))
            Fail("Algum registro marcado não existe mais. Recarregue a página.");

        a.Causes = a.Causes.Distinct().ToList();
        if (a.Causes.Count != 2 || a.Causes.Any(c => ApplicationCatalog.Causes.All(k => k.Key != c)))
            Fail("Escolha duas causas no passo 5.");
        if (!In(ApplicationCatalog.Hours, a.Hours)) Fail("Diga quanto tempo por semana você tem.");
        if (!In(ApplicationCatalog.Modes, a.Mode)) Fail("Diga se prefere presencial ou a distância.");

        a.Course = Clean(a.Course);
        a.Institution = Clean(a.Institution);
        a.LeadDetail = Clean(a.LeadDetail);
        a.SkillsExtra = Clean(a.SkillsExtra);
        a.ProudOf = Clean(a.ProudOf);
        a.Motivation = Clean(a.Motivation);
        if (a.ProudOf is null) Fail("Conte algo que você fez e de que se orgulha.");
        if (a.Motivation is null) Fail("Conte por que você quer fazer trabalho voluntário no ESF.");
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Nota (0 a 100) de cada area e as respostas que pesaram, positivas primeiro.</summary>
    public static List<AreaFitDto> Fit(ApplicationAnswers a)
    {
        var result = new List<AreaFitDto>();
        foreach (var area in Enum.GetValues<ApplicationArea>())
        {
            double score = 0, max = 0;
            var good = new List<string>();

            // Formas de contribuir: a primeira escolha vale 4, as outras 3. O maximo da area e ter as duas dela,
            // uma delas em primeiro.
            var areaWays = ApplicationCatalog.Ways.Where(w => w.Area == area).ToList();
            max += 4 + 3 * (Math.Min(areaWays.Count, ApplicationCatalog.MaxWays) - 1);
            foreach (var way in areaWays)
            {
                var position = a.Ways.IndexOf(way.Key);
                if (position < 0) continue;
                score += position == 0 ? 4 : 3;
                good.Add($"Quer fazer ({position + 1}ª escolha): {way.Name.ToLowerInvariant()}");
            }

            foreach (var skill in ApplicationCatalog.Skills.Where(s => s.Area == area))
            {
                max += 1.5;
                if (!a.Skills.TryGetValue(skill.Key, out var level)) continue;
                score += level * 0.5;
                good.Add($"{skill.Label}: {ApplicationCatalog.SkillLevels[level]}");
            }

            max += 1;
            var role = ApplicationCatalog.GroupRoles.FirstOrDefault(r => r.Area == area && a.GroupRoles.Contains(r.Key));
            if (role is not null)
            {
                score += 1;
                good.Add($"No grupo: {role.Label.ToLowerInvariant()}");
            }

            var credentials = ApplicationCatalog.Credentials.Where(c => c.Area == area).ToList();
            if (credentials.Count > 0)
            {
                max += 1;
                var has = credentials.FirstOrDefault(c => a.Credentials.Contains(c.Key));
                if (has is not null)
                {
                    score += 1;
                    good.Add(has.Label);
                }
            }

            var percent = (int)Math.Round(Math.Clamp(score, 0, max) / max * 100);
            result.Add(new AreaFitDto(area, ApplicationCatalog.AreaName(area), percent,
                ApplicationCatalog.AreaRoles[area], good));
        }
        return result;
    }

    public static ApplicationCatalogDto Catalog() => new(
        ApplicationCatalog.EducationLevels.ToList(),
        ApplicationCatalog.EducationStatuses.ToList(),
        ApplicationCatalog.Sources.ToList(),
        ApplicationCatalog.Ways.Select(w => new CatalogWayDto(w.Key, w.Name, w.Description)).ToList(),
        ApplicationCatalog.MaxWays,
        ApplicationCatalog.Commitments.Select(c => new CatalogItemDto(c.Key, c.Label)).ToList(),
        ApplicationCatalog.CommitmentAnswers.ToList(),
        ApplicationCatalog.Pairs.Select(p => new CatalogPairDto(p.Key, p.Left, p.Right)).ToList(),
        ApplicationCatalog.GroupRoles.Select(r => new CatalogItemDto(r.Key, r.Label)).ToList(),
        ApplicationCatalog.LeadDone.ToList(),
        ApplicationCatalog.LeadInterest.ToList(),
        SkillGroups.Select(g => new CatalogSkillGroupDto(g.Name,
            ApplicationCatalog.Skills.Where(s => s.Area == g.Area).Select(s => new CatalogItemDto(s.Key, s.Label)).ToList()))
            .ToList(),
        ApplicationCatalog.SkillLevels.ToList(),
        ApplicationCatalog.Credentials.Select(c => new CatalogItemDto(c.Key, c.Label)).ToList(),
        ApplicationCatalog.Causes.Select(c => new CatalogCauseDto(c.Key, c.Name, c.Description, c.Color)).ToList(),
        ApplicationCatalog.Hours.ToList(),
        ApplicationCatalog.Modes.ToList());

    /// <summary>Grupos das habilidades na tela, um por area (o nome do grupo nao diz a area).</summary>
    public static readonly (string Name, ApplicationArea Area)[] SkillGroups =
    {
        ("Projeto e obra", ApplicationArea.Projetos),
        ("Pessoas e organização", ApplicationArea.Pessoas),
        ("Comunicação e parcerias", ApplicationArea.Comunicacao),
        ("Dinheiro, contratos e papéis", ApplicationArea.Administrativo)
    };

    public static string CauseName(string key) =>
        ApplicationCatalog.Causes.FirstOrDefault(c => c.Key == key)?.Name ?? key;

    public static List<string> CauseNames(ApplicationAnswers a) => a.Causes.Select(CauseName).ToList();

    /// <summary>Nomes das formas de contribuir escolhidas, na ordem de preferencia.</summary>
    public static List<string> WayNames(ApplicationAnswers a) =>
        a.Ways.Select(key => ApplicationCatalog.Ways.FirstOrDefault(w => w.Key == key)?.Name ?? key).ToList();

    /// <summary>Respostas do "Na prática", na ordem do catalogo (o que a pessoa nao respondeu nao aparece).</summary>
    public static List<ApplicationCommitmentDto> Commitments(ApplicationAnswers a) =>
        ApplicationCatalog.Commitments
            .Where(c => a.Commitments.ContainsKey(c.Key))
            .Select(c => new ApplicationCommitmentDto(c.Label, a.Commitments[c.Key]))
            .ToList();

    /// <summary>Area de maior nota (empate: a primeira na ordem do organograma).</summary>
    public static ApplicationArea TopArea(int projetos, int pessoas, int comunicacao, int administrativo)
    {
        var scores = new[] { projetos, pessoas, comunicacao, administrativo };
        return (ApplicationArea)Array.IndexOf(scores, scores.Max());
    }
}
