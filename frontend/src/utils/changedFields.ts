/**
 * O que a pessoa mudou no formulario, em relacao ao que a tela mostrava ao abrir. E so isso que vai no PATCH: mandar o
 * resto devolveria valores antigos por cima do que outra pessoa gravou enquanto o formulario estava aberto.
 */
export function changedFields<T extends object>(before: T, after: T): Partial<T> {
  return Object.fromEntries(
    Object.entries(after).filter(([key, value]) => value !== before[key as keyof T])
  ) as Partial<T>;
}
