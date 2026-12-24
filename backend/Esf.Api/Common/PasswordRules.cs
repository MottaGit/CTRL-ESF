namespace Esf.Api.Common;

/// <summary>Regra da senha, a mesma em todo lugar que cria ou troca uma (o frontend repete em utils/password.ts).</summary>
public static class PasswordRules
{
    public const int MinLength = 8;

    public const string TooShort = "A senha deve ter ao menos 8 caracteres.";
}
