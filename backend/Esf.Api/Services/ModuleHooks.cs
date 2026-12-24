using Esf.Api.Data;

namespace Esf.Api.Services;

// Encaixes que o nucleo oferece aos modulos opcionais (pasta Modules/). O nucleo chama a interface sem saber quem
// atende: sem o modulo, ninguem atende e a plataforma segue. Ha mais um encaixe, o IJobHandler (JobHandlers.cs).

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

/// <summary>
/// Quem esta sendo anonimizado, com o que ainda serve para achar os dados da pessoa: o e-mail que o cadastro tinha e os
/// acessos dela. NewName e o que aparece no lugar do nome.
/// </summary>
public record AnonymizedVolunteer(Guid VolunteerId, string? Email, IReadOnlyCollection<Guid> UserIds, string NewName);

/// <summary>
/// Os dados pessoais de um voluntario estao sendo apagados (VolunteerService.AnonymizeAsync e DeleteAsync): o modulo
/// apaga os que ele guarda da mesma pessoa.
/// </summary>
public interface IVolunteerAnonymized
{
    /// <summary>So muda o contexto recebido, sem salvar: tudo sai no mesmo SaveChanges da anonimizacao.</summary>
    Task OnVolunteerAnonymizedAsync(EsfDbContext db, AnonymizedVolunteer person);
}

/// <summary>Rotina interna de hora em hora, para todos os nucleos (quem chama e o HourlyWorker).</summary>
public interface IHourlyRoutine
{
    /// <summary>O contexto vem com AllOrganizations ligado.</summary>
    Task RunAsync(EsfDbContext db);
}
