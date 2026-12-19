import type { Activity } from '../../types/api';
import { formatDate } from '../../utils/format';
import { Button } from '../ui/Button';
import { EmptyState } from '../ui/Feedback';
import { IconRestore, IconTrash } from '../ui/Icons';
import { SectorTag } from './SectorTag';

interface ArchivedTaskListProps {
  /** Arquivadas ja filtradas pela tela, as mais recentes primeiro. */
  activities: Activity[];
  hasFilters: boolean;
  /** Coordenacao e administracao: "Excluir de vez" (so a arquivada se exclui). */
  canDelete: boolean;
  onOpen: (activity: Activity) => void;
  onRestore: (activity: Activity) => void;
  onDelete: (activity: Activity) => void;
}

/**
 * Situacao "Arquivadas" da tela Tarefas: o que saiu do quadro, do Inicio e das contas. "Restaurar" devolve a tarefa como
 * estava; "Excluir de vez" (coordenacao) pede confirmacao, porque nao se desfaz.
 */
export function ArchivedTaskList({ activities, hasFilters, canDelete, onOpen, onRestore, onDelete }: ArchivedTaskListProps) {
  if (activities.length === 0) {
    return (
      <section className="panel">
        <EmptyState
          title={hasFilters ? 'Nenhuma arquivada com esses filtros' : 'Nenhuma tarefa arquivada'}
          description={
            hasFilters
              ? 'Ajuste os filtros para ver as demais arquivadas.'
              : 'Tarefas arquivadas saem do quadro e das contas e ficam aqui, para restaurar quando precisar.'
          }
        />
      </section>
    );
  }

  return (
    <section className="panel task-list" aria-label="Tarefas arquivadas">
      <div className="task-list__group">
        <h3 className="task-list__title">
          Arquivadas
          <span className="num">{activities.length}</span>
        </h3>
        <ul className="task-list__items">
          {activities.map((activity) => (
            <li key={activity.id} className="task-row task-row--archived">
              <button type="button" className="task-row__main" onClick={() => onOpen(activity)}>
                <span className="task-row__title">{activity.title}</span>
                <span className="task-row__meta">
                  <SectorTag activity={activity} />
                  {activity.projectName ? <span className="task-row__project">{activity.projectName}</span> : null}
                  <span>arquivada em {formatDate(activity.archivedAt)}</span>
                </span>
              </button>
              <span className="task-row__actions">
                {canDelete ? (
                  <Button
                    small
                    variant="ghost"
                    icon={<IconTrash size={14} />}
                    aria-label={`Excluir de vez "${activity.title}"`}
                    title="Excluir de vez"
                    onClick={() => onDelete(activity)}
                  />
                ) : null}
                <Button small icon={<IconRestore size={14} />} onClick={() => onRestore(activity)}>
                  Restaurar
                </Button>
              </span>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
