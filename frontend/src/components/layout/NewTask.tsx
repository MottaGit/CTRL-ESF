import { useEffect, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { projectsApi } from '../../api/endpoints';
import { isTyping, modalOpen } from '../../utils/keyboard';
import { type NewTaskRequest, emitTasksChanged, requestNewTask, useNewTaskHandler } from '../../utils/taskEvents';
import { ActivityFormModal } from '../projects/ActivityFormModal';
import { Button } from '../ui/Button';
import { IconPlus } from '../ui/Icons';

/** "Nova tarefa" no topo de toda tela do nucleo (regra N3); no celular, o "+" da barra de baixo faz esse papel. */
export function NewTaskButton() {
  return (
    <Button small icon={<IconPlus size={15} />} className="header__new" title="Nova tarefa (atalho: C)" onClick={() => requestNewTask()}>
      Nova tarefa
    </Button>
  );
}

/**
 * Janela de "Nova tarefa" de qualquer tela (botao do topo, atalho C, "+" do celular). A tela Tarefas atende o pedido
 * ela mesma, com os filtros dela (prioridade maior); nas outras, a tarefa vem com o projeto aberto, se houver um.
 * Depois de criar, avisa as telas abertas (Inicio, projeto) para recarregar.
 */
export function NewTaskHost() {
  const { pathname } = useLocation();
  const [request, setRequest] = useState<NewTaskRequest | null>(null);
  const [projects, setProjects] = useState<Array<{ id: string; name: string }> | null>(null);

  useNewTaskHandler((next) => setRequest(next), 0);

  // Saiu da tela por um link de dentro da janela (ex.: o nome do projeto): a janela fecha.
  useEffect(() => setRequest(null), [pathname]);

  // Atalho C (sem Ctrl/Alt e fora de campo de texto), como em Jira, Linear e Trello.
  useEffect(() => {
    function onKey(event: KeyboardEvent) {
      if (event.key.toLowerCase() !== 'c' || event.ctrlKey || event.metaKey || event.altKey || event.repeat) return;
      if (isTyping(event.target) || modalOpen()) return;
      event.preventDefault();
      requestNewTask();
    }
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, []);

  // So busca os projetos quando a janela vai abrir (planejamento e em andamento, como no campo "Onde").
  useEffect(() => {
    if (!request || projects) return;
    projectsApi
      .list({ sort: 'name' })
      .then((list) =>
        setProjects(
          list
            .filter((project) => project.status === 'Planejamento' || project.status === 'EmAndamento')
            .map((project) => ({ id: project.id, name: project.name }))
        )
      )
      .catch(() => setProjects([]));
  }, [request, projects]);

  if (!request || !projects) return null;

  // Dentro de um projeto, a tarefa ja nasce nele.
  const openProject = /^\/projetos\/([0-9a-f-]{36})/i.exec(pathname)?.[1];
  const projectId = request.projectId ?? (openProject && projects.some((project) => project.id === openProject) ? openProject : '');

  return (
    <ActivityFormModal
      projectId={projectId}
      // Projeto pausado ou encerrado (pedido da propria pagina dele) nao esta na lista: fica fixo.
      projects={projectId && !projects.some((project) => project.id === projectId) ? undefined : projects}
      activity={null}
      initialKind={request.kind}
      initialDueDate={request.dueDate}
      onClose={() => setRequest(null)}
      onSaved={() => {
        setRequest(null);
        emitTasksChanged();
      }}
    />
  );
}
