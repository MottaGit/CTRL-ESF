import { useEffect, useRef } from 'react';

/**
 * Aviso entre telas de que alguma tarefa mudou fora delas: criada pelo "Nova tarefa" do topo, restaurada pelo
 * "Desfazer" de um aviso de rodape, arquivada. Quem mostra tarefas (Tarefas, Inicio, projeto) recarrega ao ouvir.
 */
const EVENT = 'esf:tarefas-mudaram';

export function emitTasksChanged() {
  window.dispatchEvent(new Event(EVENT));
}

/** Chama `onChange` sempre que alguma tarefa mudar fora da tela. */
export function useTasksChanged(onChange: () => void) {
  const latest = useRef(onChange);
  latest.current = onChange;
  useEffect(() => {
    const handle = () => latest.current();
    window.addEventListener(EVENT, handle);
    return () => window.removeEventListener(EVENT, handle);
  }, []);
}

/** Pedido de "Nova tarefa" (botao do topo, atalho C, "+" da barra do celular, dia do calendario). */
export interface NewTaskRequest {
  projectId?: string;
  kind?: 'Tarefa' | 'Visita';
  dueDate?: string;
}

// Quem atende o pedido: a tela aberta, se ela sabe criar com o contexto dela (Tarefas usa os filtros), senao o topo.
type Handler = { priority: number; handle: (request: NewTaskRequest) => void };
const handlers: Handler[] = [];

export function requestNewTask(request: NewTaskRequest = {}) {
  const best = handlers.reduce<Handler | null>((chosen, item) => (!chosen || item.priority >= chosen.priority ? item : chosen), null);
  best?.handle(request);
}

/** Atende os pedidos de "Nova tarefa"; priority maior ganha (a tela, 1; o topo, 0). */
export function useNewTaskHandler(onRequest: (request: NewTaskRequest) => void, priority = 1) {
  const latest = useRef(onRequest);
  latest.current = onRequest;
  useEffect(() => {
    const handler: Handler = { priority, handle: (request) => latest.current(request) };
    handlers.push(handler);
    return () => {
      handlers.splice(handlers.indexOf(handler), 1);
    };
  }, [priority]);
}
