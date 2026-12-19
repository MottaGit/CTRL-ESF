import { Link } from 'react-router-dom';
import type { Activity, ActivityStatus, ProjectDetail } from '../../types/api';
import { dueDateTitle } from '../../utils/format';
import { requestNewTask } from '../../utils/taskEvents';
import { Button } from '../ui/Button';
import { EmptyState } from '../ui/Feedback';
import { IconBoard, IconListBullet, IconPlus } from '../ui/Icons';
import { compareOpen, dueText, isOverdue, peopleLabel, projectTasksPath } from '../tasks/taskUtils';

/** Quantas tarefas em aberto a lista "Proximos prazos" mostra. */
const NEXT_TASKS = 6;

const COLUMNS: Array<{ status: ActivityStatus; label: string }> = [
  { status: 'AFazer', label: 'Não iniciadas' },
  { status: 'EmAndamento', label: 'Em andamento' },
  { status: 'Bloqueada', label: 'Bloqueadas' },
  { status: 'Concluida', label: 'Concluídas' }
];

/**
 * Aba Tarefas do projeto: um resumo (quantas em cada status, atrasadas, sem responsavel e os proximos prazos) e o
 * caminho para a tela Tarefas ja filtrada pelo projeto, onde ficam o quadro, a lista e o calendario. Assim existe um
 * lugar so para mexer nas tarefas, com os mesmos atalhos em todo projeto.
 */
export function ProjectTasksSummary({ project }: { project: ProjectDetail }) {
  const activities = project.activities;
  const open = activities.filter((activity) => activity.status !== 'Concluida').sort(compareOpen);
  const late = open.filter(isOverdue).length;
  const unassigned = open.filter((activity) => !activity.assignedVolunteerId && activity.kind !== 'Visita').length;
  const newTask = () => requestNewTask({ projectId: project.id });

  if (activities.length === 0) {
    return (
      <section className="panel">
        <EmptyState
          title="Nenhuma tarefa ainda"
          description="Divida o projeto em tarefas com responsável e prazo: elas aparecem aqui e na tela Tarefas."
          action={
            <Button variant="primary" icon={<IconPlus size={15} />} onClick={newTask}>
              Nova tarefa
            </Button>
          }
        />
      </section>
    );
  }

  return (
    <section className="panel project-tasks">
      <div className="panel__head project-tasks__head">
        <h2>Tarefas do projeto</h2>
        <div className="project-tasks__actions">
          <Button small icon={<IconPlus size={14} />} onClick={newTask}>
            Nova tarefa
          </Button>
          <Link className="btn btn--sm" to={projectTasksPath(project.id)}>
            <IconListBullet size={14} />
            Ver em lista
          </Link>
          <Link className="btn btn--sm btn--primary" to={projectTasksPath(project.id, { visao: 'quadro' })}>
            <IconBoard size={14} />
            Abrir no quadro
          </Link>
        </div>
      </div>

      <div className="project-tasks__columns">
        {COLUMNS.map((column) => (
          <Link
            key={column.status}
            className="project-tasks__column"
            to={projectTasksPath(project.id, { visao: 'quadro' })}
          >
            <span className="project-tasks__label">
              <span className={`board__dot board__dot--${column.status}`} aria-hidden="true" />
              {column.label}
            </span>
            <span className="project-tasks__value num">
              {activities.filter((activity) => activity.status === column.status).length}
            </span>
          </Link>
        ))}
      </div>

      {late > 0 || unassigned > 0 ? (
        <div className="project-tasks__alerts">
          {late > 0 ? (
            <Link className="project-tasks__alert project-tasks__alert--late" to={projectTasksPath(project.id, { recorte: 'atrasadas' })}>
              {late} atrasada{late === 1 ? '' : 's'}
            </Link>
          ) : null}
          {unassigned > 0 ? (
            <Link className="project-tasks__alert" to={projectTasksPath(project.id, { responsavel: 'nenhum' })}>
              {unassigned} sem responsável
            </Link>
          ) : null}
        </div>
      ) : null}

      <h3 className="project-tasks__subtitle">Próximos prazos</h3>
      {open.length === 0 ? (
        <p className="project-tasks__empty">Todas as tarefas estão concluídas.</p>
      ) : (
        <ul className="side-list">
          {open.slice(0, NEXT_TASKS).map((activity) => (
            <li key={activity.id}>
              <NextTask projectId={project.id} activity={activity} />
            </li>
          ))}
        </ul>
      )}
      {open.length > NEXT_TASKS ? (
        <Link className="feed-side__more" to={projectTasksPath(project.id)}>
          Ver as {open.length} em aberto
        </Link>
      ) : null}
    </section>
  );
}

function NextTask({ projectId, activity }: { projectId: string; activity: Activity }) {
  const late = isOverdue(activity);
  return (
    <Link className="side-list__item" to={projectTasksPath(projectId, { tarefa: activity.id })}>
      <span className="side-list__title">{activity.title}</span>
      <span className="side-list__meta">
        {activity.kind === 'Visita' ? 'Visita: ' : ''}
        {peopleLabel(activity, true)}
        {' · '}
        <span className={late ? 'late-text' : undefined} title={activity.kind === 'Visita' ? undefined : dueDateTitle(activity.dueDate)}>
          {dueText(activity)}
        </span>
        {activity.status === 'Bloqueada' ? <span className="side-list__blocked"> · bloqueada</span> : null}
      </span>
    </Link>
  );
}
