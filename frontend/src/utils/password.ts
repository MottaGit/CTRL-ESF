/** Regra da senha, a mesma da API (Common/PasswordRules.cs). */
export const PASSWORD_MIN_LENGTH = 8;
export const PASSWORD_HINT = `Mínimo de ${PASSWORD_MIN_LENGTH} caracteres.`;

/** O que falta na senha nova (null: pode salvar). */
export function newPasswordProblem(password: string, confirmation: string) {
  if (password.length < PASSWORD_MIN_LENGTH) return `A senha deve ter ao menos ${PASSWORD_MIN_LENGTH} caracteres.`;
  if (password !== confirmation) return 'As duas senhas não são iguais.';
  return null;
}
