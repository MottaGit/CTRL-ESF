import type { Tag } from '../types/api';

/**
 * O que a pessoa mudou no formulario, em relacao ao que a tela mostrava ao abrir. E so isso que vai no PATCH: mandar o
 * resto devolveria valores antigos por cima do que outra pessoa gravou enquanto o formulario estava aberto.
 *
 * together: campos que formam um valor so (dia e mes, latitude e longitude). Mudou um, vao todos; senao o dia novo
 * poderia se juntar ao mes que outra pessoa gravou.
 */
export function changedFields<T extends object>(before: T, after: T, together: Array<keyof T> = []): Partial<T> {
  const changed = (key: keyof T) => after[key] !== before[key];
  const groupChanged = together.some(changed);
  return Object.fromEntries(
    (Object.keys(after) as Array<keyof T>)
      .filter((key) => changed(key) || (groupChanged && together.includes(key)))
      .map((key) => [key, after[key]])
  ) as Partial<T>;
}

/** Etiquetas marcadas e desmarcadas em relacao ao que a tela mostrava; as outras ficam como estao no servidor. */
export function changedTags(before: Tag[], after: Tag[]) {
  const missingIn = (list: Tag[]) => (tag: Tag) => !list.some((item) => item.id === tag.id);
  return {
    addTagIds: after.filter(missingIn(before)).map((tag) => tag.id),
    removeTagIds: before.filter(missingIn(after)).map((tag) => tag.id)
  };
}
