/** A pessoa esta digitando (campo, editor de texto): os atalhos de uma tecla ("/" busca, "C" cria) nao valem ali. */
export function isTyping(target: EventTarget | null) {
  const element = target as HTMLElement | null;
  if (!element) return false;
  const tag = element.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || element.isContentEditable;
}

/** Ha uma janela aberta: o atalho nao abre outra por cima (regra J5). */
export function modalOpen() {
  return Boolean(document.querySelector('.modal-backdrop'));
}
