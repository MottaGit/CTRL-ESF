namespace Esf.Api.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nucleo do acesso (o mesmo do voluntario). Vazio so em contas da gestao nacional.</summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>
    /// Faz parte da gestao nacional (ve os numeros de todos os nucleos e cuida dos nucleos e dos indicadores nacionais).
    /// Pode ser uma conta so nacional ou o acesso de alguem de um nucleo.
    /// </summary>
    public bool IsNational { get; set; }

    /// <summary>Ve e cuida das candidaturas de voluntarios do nucleo (o administrador sempre pode).</summary>
    public bool CanRecruit { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// Conta Google com que a pessoa entra, gravada na primeira vez: depois so ela serve, mesmo que o e-mail passe a ser
    /// de outra pessoa. Um link de acesso usado ou o e-mail trocado zeram (<see cref="ChangeEmail"/>).
    /// </summary>
    public string? GoogleSubject { get; set; }

    /// <summary>Acesso criado e ainda nao usado: sem senha e sem conta Google.</summary>
    public bool AwaitingFirstAccess => PasswordHash.Length == 0 && GoogleSubject is null;
    public UserRole Role { get; set; } = UserRole.Usuario;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Voluntario que este acesso representa. Permite saber quais atividades sao "minhas".</summary>
    public Guid? VolunteerId { get; set; }
    public Volunteer? Volunteer { get; set; }

    /// <summary>Quando aceitou a politica de privacidade e os termos de uso, e qual versao.</summary>
    public DateTime? TermsAcceptedAt { get; set; }
    public string? TermsVersion { get; set; }

    /// <summary>Senhas erradas seguidas; ao chegar no limite, o acesso fica bloqueado ate LockedUntil.</summary>
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }

    /// <summary>Vai no token do login; quando muda, os tokens ja emitidos param de valer (ver SessionValidation).</summary>
    public int SessionVersion { get; set; }

    /// <summary>
    /// Conta que assina o que um sistema faz, e nao uma pessoa: ninguem entra com ela (sem senha, sem link de acesso) e
    /// ela nao aparece entre os acessos nem e voluntario.
    /// </summary>
    public bool IsServiceAccount { get; set; }

    /// <summary>Conta de servico do nucleo. O e-mail e unico e obrigatorio, mas este nao existe nem serve de login.</summary>
    public static User NewServiceAccount(Guid organizationId, string name)
    {
        var account = new User { OrganizationId = organizationId, Name = name, Role = UserRole.Usuario, IsServiceAccount = true };
        account.Email = $"{account.Id:N}@servico.invalid";
        return account;
    }

    /// <summary>Fim do e-mail que fica no acesso de quem foi anonimizado (o campo e unico e obrigatorio).</summary>
    public const string AnonymizedEmailDomain = "@anonimizado.invalid";

    /// <summary>Encerra as sessoes abertas em todos os aparelhos (senha trocada, acesso desativado).</summary>
    public void EndSessions() => SessionVersion++;

    /// <summary>Troca o login. A conta Google era a do e-mail anterior: vale a do novo, no proximo "Entrar com Google".</summary>
    public void ChangeEmail(string email)
    {
        if (Email == email) return;
        Email = email;
        GoogleSubject = null;
    }

    /// <summary>Desativa o acesso e encerra as sessoes: reativar depois nao devolve as de antes.</summary>
    public void Deactivate()
    {
        IsActive = false;
        EndSessions();
    }

    /// <summary>
    /// Apaga nome, e-mail, senha e permissoes de um acesso ja desativado. O registro fica (sem ninguem poder entrar)
    /// porque comentarios, registros e o historico apontam para ele: passam a mostrar o nome novo.
    /// </summary>
    public void Anonymize(string name)
    {
        Name = name;
        Role = UserRole.Usuario;
        IsNational = CanRecruit = false;
        Email = $"{Id:N}{AnonymizedEmailDomain}";
        PasswordHash = string.Empty;
        GoogleSubject = null;
        VolunteerId = null;
    }
}
