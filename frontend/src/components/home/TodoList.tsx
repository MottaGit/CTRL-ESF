import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { activitiesApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import type { Activity, MyChecklistItem } from '../../types/api';
import { UNLINKED_MESSAGE, daysFromToday, dueDateLabel, dueDateTitle, nearDay, shortDate } from '../../utils/format';
import { compareOpen, useJustDone } from '../tasks/taskUtils';
import { Alert } from '../ui/Feedback';
import { TagChips } from '../ui/LabelChip';

/** Quantas das minhas tarefas aparecem no Inicio (o resto fica em Tarefas). */
const TASKS_VISIBLE = 8;

/** Prazo em palavras (regra C5): "venceu quarta, 23", "hoje", "amanhã", "até quarta, 30", "até 14/02", "sem prazo". */
function dueWords(dueDate: string | null) {
  if (!dueDate) return { text: 'sem prazo', tone: '' };
  const days = daysFromToday(dueDate);
  const near = nearDay(dueDate);
  const name = near && Math.abs(days) > 1 ? `${near}, ${Number(dueDate.slice(8, 10))}` : near;
  if (days < 0) return { text: `venceu ${name ?? `em ${shortDate(dueDate)}`}`, tone: ' todo__due--late' };
  if (days <= 1) return { text: name!, tone: ' todo__due--soon' };
  return { text: name ? `até ${name}` : dueDateLabel(dueDate), tone: '' };
}

interface TodoListProps {
  tasks: Activity[];
  /** Total em aberto: a API manda so as primeiras. */
  total: number;
  items: MyChecklistItem[];
  /** Nome curto do projeto ("Sra. Beatriz"). */
  projectLabel: (id: string | null, name: string | null) => string | null;
  onOpen: (activity: Activity) => void;
  onChanged: () => void;
}

/**
 * Para fazer: as tarefas da pessoa e os itens de checklist que estao com ela, numa lista so, pelo prazo. O item fica
 * embaixo da tarefa quando a tarefa tambem e dela; o de tarefa de outra pessoa e uma linha propria. A caixinha conclui
 * na hora (a linha fica riscada, com "Desfazer"); clicar abre a tarefa.
 */
export function TodoList({ tasks, total, items, projectLabel, onOpen, onChanged }: TodoListProps) {
  const { user } = useAuth();
  const { notifyError } = useToast();
  // Concluidos nesta visita: ficam riscados no lugar mesmo depois que a lista recarrega (a API so manda os em aberto).
  const justDone = useJustDone();
  const [checkedItems, setCheckedItems] = useState<Map<string, MyChecklistItem>>(() => new Map());

  async function complete(activity: Activity) {
    justDone.remember(activity);
    try {
      await activitiesApi.updateStatus(activity.id, 'Concluida');
      onChanged();
    } catch (err) {
      justDone.forget(activity.id);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível concluir a tarefa.');
    }
  }

  /** Desmarcar ou "Desfazer": volta ao status de antes (com o motivo, se estava bloqueada). */
  async function reopen(activity: Activity) {
    const before = justDone.before.get(activity.id) ?? activity;
    justDone.forget(activity.id);
    try {
      await activitiesApi.updateStatus(activity.id, before.status, before.blockedReason ?? null);
      onChanged();
    } catch (err) {
      justDone.remember(before);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível reabrir a tarefa.');
    }
  }

  function markItem(item: MyChecklistItem, done: boolean) {
    setCheckedItems((current) => {
      const next = new Map(current);
      if (done) next.set(item.id, item);
      else next.delete(item.id);
      return next;
    });
  }

  async function toggleItem(item: MyChecklistItem, done: boolean) {
    markItem(item, done);
    try {
      await activitiesApi.updateChecklistItem(item.id, { done });
      onChanged();
    } catch (err) {
      markItem(item, !done);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível atualizar o item.');
    }
  }

  async function openItem(item: MyChecklistItem) {
    try {
      onOpen(await activitiesApi.get(item.activityId));
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível abrir a tarefa.');
    }
  }

  if (!user?.volunteerId) return <Alert kind="info">{UNLINKED_MESSAGE}</Alert>;

  const shownTasks = [...tasks.filter((task) => !justDone.before.has(task.id)), ...justDone.before.values()]
    .sort(compareOpen)
    .slice(0, TASKS_VISIBLE);
  const hidden = total - shownTasks.filter((task) => !justDone.before.has(task.id)).length;

  const byDue = (a: MyChecklistItem, b: MyChecklistItem) =>
    (a.dueDate ?? '9999-12-31').localeCompare(b.dueDate ?? '9999-12-31') || a.text.localeCompare(b.text);
  const shownItems = [...items.filter((item) => !checkedItems.has(item.id)), ...checkedItems.values()].sort(byDue);
  const taskIds = new Set(shownTasks.map((task) => task.id));

  // Tarefas e itens soltos juntos, pelo prazo; no mesmo dia, a tarefa vem antes.
  const rows = [
    ...shownTasks.map((task) => ({ key: task.id, dueDate: task.dueDate, task, item: null })),
    ...shownItems
      .filter((item) => !taskIds.has(item.activityId))
      .map((item) => ({ key: item.id, dueDate: item.dueDate, task: null, item }))
  ].sort((a, b) => (a.dueDate ?? '9999-12-31').localeCompare(b.dueDate ?? '9999-12-31'));

  // Nada em aberto: a frase do topo ja diz.
  if (rows.length === 0) return null;

  function itemRow(item: MyChecklistItem, nested: boolean) {
    const done = checkedItems.has(item.id);
    const place = projectLabel(item.projectId, item.projectName) ?? (item.sector ? `Setor ${item.sector.name}` : null);
    return (
      <TodoRow
        title={item.text}
        where={nested ? null : `Item de “${item.activityTitle}”${place ? `, ${place}` : ''}`}
        done={done}
        // O item embaixo da tarefa so mostra o prazo que tem: o "sem prazo" dela ja esta logo acima.
        side={nested && !item.dueDate ? null : <DueWords dueDate={item.dueDate} />}
        checkTitle={done ? 'Desmarcar item' : 'Marcar como feito'}
        checkLabel={done ? `Desmarcar "${item.text}"` : `Marcar "${item.text}" como feito`}
        onToggle={(next) => void toggleItem(item, next)}
        onOpen={() => void openItem(item)}
      />
    );
  }

  return (
    <section aria-labelledby="home-todo">
      <div className="home__head">
        <h2 id="home-todo">Para fazer</h2>
        <Link to="/tarefas?de=minhas">Ver em Tarefas</Link>
      </div>
      <div className="home-sheet">
        <ul className="todo-list">
          {rows.map(({ key, task, item }) => {
            if (item) return <li key={key}>{itemRow(item, false)}</li>;
            const done = justDone.before.has(task.id);
            const steps = shownItems.filter((step) => step.activityId === task.id);
            const place =
              projectLabel(task.projectId, task.projectName) ?? (task.sector ? `Setor ${task.sector.name}` : null);
            return (
              <li key={key}>
                <TodoRow
                  title={task.title}
                  where={
                    place || task.tags.length > 0 ? (
                      <>
                        {place}
                        <TagChips tags={task.tags} />
                      </>
                    ) : null
                  }
                  done={done}
                  side={
                    task.status === 'Bloqueada' ? (
                      <span className="todo__due">
                        <span className="badge badge--blocked">bloqueada</span>
                      </span>
                    ) : (
                      <DueWords dueDate={task.dueDate} />
                    )
                  }
                  checkTitle={done ? 'Reabrir tarefa' : 'Marcar como concluída'}
                  checkLabel={done ? `Reabrir "${task.title}"` : `Concluir "${task.title}"`}
                  onToggle={(next) => void (next ? complete(task) : reopen(task))}
                  onOpen={() => onOpen(done ? { ...task, status: 'Concluida' } : task)}
                />
                {steps.length > 0 ? (
                  <ul className="todo-list todo-list--steps">
                    {steps.map((step) => (
                      <li key={step.id}>{itemRow(step, true)}</li>
                    ))}
                  </ul>
                ) : null}
              </li>
            );
          })}
        </ul>
        {hidden > 0 ? (
          <Link className="home-sheet__more" to="/tarefas?de=minhas">
            e mais {hidden} {hidden === 1 ? 'tarefa' : 'tarefas'} em Tarefas
          </Link>
        ) : null}
      </div>
    </section>
  );
}

function DueWords({ dueDate }: { dueDate: string | null }) {
  const due = dueWords(dueDate);
  return (
    <span className={`todo__due${due.tone}`} title={dueDateTitle(dueDate)}>
      {due.text}
    </span>
  );
}

interface TodoRowProps {
  title: string;
  where: ReactNode;
  done: boolean;
  /** O que fica a direita: prazo ou "bloqueada". Feito, da lugar ao "Desfazer". */
  side: ReactNode;
  checkTitle: string;
  checkLabel: string;
  onToggle: (done: boolean) => void;
  onOpen: () => void;
}

function TodoRow({ title, where, done, side, checkTitle, checkLabel, onToggle, onOpen }: TodoRowProps) {
  return (
    <div className={`todo${done ? ' todo--done' : ''}`}>
      <label className="check-hit" title={checkTitle}>
        <input
          type="checkbox"
          className="task-row__check"
          checked={done}
          aria-label={checkLabel}
          onChange={(event) => onToggle(event.target.checked)}
        />
      </label>
      <button type="button" className="todo__main" onClick={onOpen}>
        <span className="todo__title">{title}</span>
        {where ? <span className="todo__where">{where}</span> : null}
      </button>
      {done ? (
        <button type="button" className="todo__undo" onClick={() => onToggle(false)}>
          Desfazer
        </button>
      ) : (
        side
      )}
    </div>
  );
}
