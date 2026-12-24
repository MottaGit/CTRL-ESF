using Esf.Api.Data;

namespace Esf.Api.Services;

// Encaixes que o nucleo oferece aos modulos opcionais (pasta Modules/). O nucleo chama a interface sem saber quem
// atende: sem o modulo, ninguem atende e a plataforma segue. O quarto encaixe e o IJobHandler (JobHandlers.cs).

/// <summary>Endereco da pasta de cada programa ou projeto fora da plataforma (hoje, o Google Drive do nucleo).</summary>
public interface IExternalFolders
{
    Task<string?> OfProjectAsync(Guid projectId);

    /// <summary>So os programas que tem pasta.</summary>
    Task<Dictionary<Guid, string>> OfProgramsAsync(List<Guid> programIds);
}

/// <summary>
/// Um acesso esta sendo desativado: em Configuracoes › Acessos (UserService) ou na saida do voluntario
/// (VolunteerService). Quem criar outro caminho que desativa um acesso de nucleo chama este encaixe tambem.
/// </summary>
public interface IAccessDeactivated
{
    /// <summary>
    /// So muda o que precisar no contexto recebido, sem salvar: quem chama grava tudo no mesmo SaveChanges, junto com
    /// a desativacao.
    /// </summary>
    Task OnAccessDeactivatedAsync(EsfDbContext db, Guid userId, Guid? deactivatedBy);
}

/// <summary>Rotina interna de hora em hora, para todos os nucleos (quem chama e o HourlyWorker).</summary>
public interface IHourlyRoutine
{
    /// <summary>O contexto vem com AllOrganizations ligado.</summary>
    Task RunAsync(EsfDbContext db);
}
