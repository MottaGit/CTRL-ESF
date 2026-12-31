using System.Text;
using System.Text.RegularExpressions;
using Esf.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Tests;

/// <summary>
/// Os modulos opcionais (pasta Modules/) saem sem mexer no resto: o nucleo nao cita nenhum deles, e um modulo so cita
/// outro quando esta declarado aqui. Para tirar um modulo: apague os arquivos dele, a linha no Program.cs e a entrada
/// nesta lista; o que ainda prender aparece nas excecoes (KnownTies).
/// </summary>
/// <remarks>
/// Le o codigo-fonte, sem os comentarios, procurando os nomes que cada modulo declara (tipos, metodos de extensao e as
/// tabelas dele no EsfDbContext). Precisa citar um modulo a partir do nucleo? Crie um encaixe em Services/ModuleHooks.cs
/// que o modulo atende, em vez de aumentar as excecoes.
/// </remarks>
public class ModuleBoundaryTests
{
    /// <summary>Paths: arquivos ou pastas (terminadas em /) do modulo, a partir de Esf.Api. Uses: modulos de que depende.</summary>
    private sealed record Module(string Name, string[] Paths, params string[] Uses);

    private static readonly Module[] Modules =
    {
        new("Relatorios", new[]
        {
            "Modules/ReportsModule.cs", "Controllers/ReportsController.cs", "Dtos/ReportDtos.cs",
            "Services/ReportService.cs", "Reports/ReportJobHandler.cs", "Reports/ProjectReportBuilder.cs",
            "Reports/ReportModel.cs"
        }),
        new("Planilhas", new[]
        {
            "Modules/SpreadsheetsModule.cs", "Controllers/SpreadsheetsController.cs", "Dtos/SpreadsheetDtos.cs",
            "Services/SpreadsheetService.cs", "Services/SpreadsheetImportService.cs", "Spreadsheets/"
        }),
        new("Pagina publica", new[]
        {
            "Modules/PublicPageModule.cs", "Controllers/PublicController.cs", "Services/PublicProgramService.cs"
        }),
        new("Candidaturas", new[]
        {
            "Modules/ApplicationsModule.cs", "Controllers/ApplicationsController.cs",
            "Controllers/PublicApplicationsController.cs", "Dtos/ApplicationDtos.cs", "Services/ApplicationService.cs",
            "Services/ApplicationScoring.cs", "Services/ApplicationRetentionRoutine.cs", "Common/ApplicationCatalog.cs",
            "Domain/Entities/VolunteerApplication.cs"
        }),
        // O relatorio final de cada projeto encerrado vai para a pasta dele.
        new("Google Drive", new[]
        {
            "Modules/DriveModule.cs", "Controllers/DriveController.cs", "Dtos/DriveDtos.cs", "Drive/",
            "Services/DriveSettingsService.cs", "Services/DriveSyncService.cs", "Domain/Entities/DriveItem.cs"
        }, "Relatorios"),
        new("IA", new[]
        {
            "Modules/AiModule.cs", "Controllers/AiKeysController.cs", "Controllers/OAuthController.cs", "Dtos/AiKeyDtos.cs",
            "Dtos/OAuthDtos.cs", "Mcp/", "Services/AiAccessKeyService.cs", "Services/OAuthService.cs",
            "Common/AiKeyAuthentication.cs", "Domain/Entities/AiAccessKey.cs", "Domain/Entities/OAuthClient.cs",
            "Domain/Entities/OAuthAuthorizationCode.cs", "Controllers/AiAssistantController.cs",
            "Dtos/AiAssistantDtos.cs", "Services/AiAssistantService.cs", "Domain/Entities/AiAssistant.cs"
        })
    };

    /// <summary>O que do nucleo ainda cita um modulo, e por que. Resolveu uma: tire daqui (o teste cobra).</summary>
    private static readonly (string File, string Module, string Reason)[] KnownTies =
    {
        ("Data/EsfDbContext.cs", "Candidaturas", "tabelas"),
        ("Data/EsfDbContext.cs", "Google Drive", "tabelas e o aviso gravado no mesmo SaveChanges (QueueDriveSync)"),
        ("Data/EsfDbContext.cs", "IA", "tabelas"),
        ("Data/DbSeeder.cs", "Candidaturas", "candidaturas de demonstracao"),
        ("Services/AuditTrail.cs", "IA", "nome e campos da chave e do assistente no historico de alteracoes")
    };

    private static readonly string Root = OpenApiContractTests.RepositoryFile("backend/Esf.Api");

    [Fact]
    public void TheCoreDoesNotKnowTheOptionalModules()
    {
        var ties = FindTies().Where(t => t.From is null).ToList();

        var unexpected = ties.Where(t => !KnownTies.Any(k => k.File == t.File && k.Module == t.To)).ToList();
        Assert.True(unexpected.Count == 0, "O nucleo cita um modulo opcional (use um encaixe de Services/ModuleHooks.cs):\n"
                                           + Describe(unexpected));

        var solved = KnownTies.Where(k => !ties.Any(t => t.File == k.File && t.To == k.Module)).ToList();
        Assert.True(solved.Count == 0, "Estes ja nao citam mais o modulo; tire de KnownTies:\n"
                                       + string.Join("\n", solved.Select(k => $"  {k.File} -> {k.Module}")));
    }

    [Fact]
    public void AModuleOnlyKnowsTheOnesItDeclares()
    {
        var ties = FindTies().Where(t => t.From is not null).ToList();

        var undeclared = ties.Where(t => !Modules.Single(m => m.Name == t.From).Uses.Contains(t.To)).ToList();
        Assert.True(undeclared.Count == 0, "Um modulo cita outro sem declarar em Uses:\n" + Describe(undeclared));

        foreach (var module in Modules)
        foreach (var used in module.Uses)
            Assert.True(ties.Any(t => t.From == module.Name && t.To == used), $"{module.Name} nao usa mais {used}: tire de Uses.");
    }

    [Fact]
    public void EveryPathOfAModuleExists()
    {
        var missing = Modules.SelectMany(m => m.Paths)
            .Where(p => p.EndsWith('/') ? !Directory.Exists(Path.Combine(Root, p)) : !File.Exists(Path.Combine(Root, p)))
            .ToList();
        Assert.True(missing.Count == 0, "Arquivo de modulo que mudou de lugar ou de nome: " + string.Join(", ", missing));

        // Modulo novo: entra na lista (sem isso, ele contaria como nucleo).
        var registered = Directory.GetFiles(Path.Combine(Root, "Modules"), "*.cs").Select(f => "Modules/" + Path.GetFileName(f));
        Assert.Equal(registered.Order(), Modules.SelectMany(m => m.Paths).Where(p => p.StartsWith("Modules/")).Order());
    }

    // ---------- leitura do codigo ----------

    /// <summary>From null: o arquivo e do nucleo.</summary>
    private sealed record Tie(string File, int Line, string? From, string To, string Name);

    private static string Describe(IEnumerable<Tie> ties) =>
        string.Join("\n", ties.GroupBy(t => (t.File, t.To)).Select(g =>
            $"  {g.Key.File}:{g.First().Line} -> {g.Key.To} ({string.Join(", ", g.Select(t => t.Name).Distinct())})"));

    private static List<Tie> FindTies()
    {
        // Migrations sao historico; o Program.cs e onde os modulos se registram.
        var files = Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Name: Path.GetRelativePath(Root, path).Replace('\\', '/')))
            .Where(f => !Regex.IsMatch(f.Name, "^(bin|obj|Data/Migrations|Migrations)/") && f.Name != "Program.cs")
            .Select(f => (f.Name, Owner: OwnerOf(f.Name), Code: WithoutComments(File.ReadAllText(f.Path))))
            .ToList();
        Assert.True(files.Count > 100, $"So {files.Count} arquivos lidos em {Root}.");

        var ties = new List<Tie>();
        foreach (var module in Modules)
        {
            var names = NamesOf(files.Where(f => f.Owner == module.Name).Select(f => f.Code));
            Assert.NotEmpty(names);
            var mention = new Regex($@"\b(?:{string.Join('|', names)})\b");
            foreach (var file in files.Where(f => f.Owner != module.Name))
            foreach (Match match in mention.Matches(file.Code))
                ties.Add(new Tie(file.Name, file.Code.AsSpan(0, match.Index).Count('\n') + 1, file.Owner, module.Name, match.Value));
        }

        return ties;
    }

    private static string? OwnerOf(string file)
    {
        var owners = Modules.Where(m => m.Paths.Any(p => p.EndsWith('/') ? file.StartsWith(p) : file == p)).ToList();
        Assert.True(owners.Count <= 1, $"{file} esta em mais de um modulo.");
        return owners.SingleOrDefault()?.Name;
    }

    /// <summary>Tipos e metodos de extensao que o modulo declara e, para as entidades dele, o nome da tabela no contexto.</summary>
    private static HashSet<string> NamesOf(IEnumerable<string> sources)
    {
        var names = new HashSet<string>();
        foreach (var code in sources)
        {
            foreach (Match type in Regex.Matches(code,
                         @"^(?:public|internal)\s+(?:(?:sealed|static|abstract|partial|readonly)\s+)*(?:class|record\s+struct|record|interface|enum|struct)\s+(\w+)",
                         RegexOptions.Multiline))
                names.Add(type.Groups[1].Value);
            foreach (Match method in Regex.Matches(code, @"\bstatic\s[^=;{}()]*?(\w+)(?:<[^>]*>)?\(this\s"))
                names.Add(method.Groups[1].Value);
        }

        var tables = typeof(EsfDbContext).GetProperties()
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>)
                                                     && names.Contains(p.PropertyType.GetGenericArguments()[0].Name))
            .Select(p => p.Name)
            .ToList();
        names.UnionWith(tables);
        return names;
    }

    /// <summary>Tira os comentarios (que podem citar qualquer modulo) sem mudar o numero das linhas nem mexer nos textos.</summary>
    private static string WithoutComments(string code) => Regex.Replace(code,
        """"
        (?<text>"{3}[\s\S]*?"{3}|\$?@\$?"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+')|//[^\n]*|/\*[\s\S]*?\*/
        """",
        match => match.Groups["text"].Success ? match.Value : new StringBuilder().Append('\n', match.Value.Count(c => c == '\n')).ToString());
}
