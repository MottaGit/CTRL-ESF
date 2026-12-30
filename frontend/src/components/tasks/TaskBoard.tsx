import {
  DndContext,
  DragOverlay,
  MouseSensor,
  TouchSensor,
  pointerWithin,
  rectIntersection,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type CollisionDetection,
  type DragEndEvent,
  type DragStartEvent,
  type DraggableSyntheticListeners
} from '@dnd-kit/core';
import { useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { Activity, ActivityStatus } from '../../types/api';
import { dueDateTitle, formatDate, shortDate } from '../../utils/format';
import { shortProjectName } from '../../utils/projectName';
import { ActivityCounters } from '../projects/ActivityCounters';
import { ActivityStatusSelect, UrgentBadge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { IconPlus } from '../ui/Icons';
import { TaskPeople } from './TaskPeople';
import { TagChips } from '../ui/LabelChip';
import { SectorTag, showsSector } from './SectorTag';
import type { TaskQuickProps } from './TaskList';
import { TaskQuickMenu } from './TaskQuickMenu';
import { DONE_DAYS, compareDone, compareOpen, dueText, isOverdue } from './taskUtils';

const COLUMNS: Array<{ status: ActivityStatus; title: string; hint?: string }> = [
  { status: 'AFazer', title: 'Não iniciadas' },
  { status: 'EmAndamento', title: 'Em andamento' },
  { status: 'Bloqueada', title: 'Bloqueadas' },
  { status: 'Concluida', title: 'Concluídas', hint: `últimos ${DONE_DAYS} dias` }
];

/** Coluna sob o ponteiro (ou o dedo); fora de todas, a que mais cobre o card arrastado. */
const detectColumn: CollisionDetection = (args) => {
  const hits = pointerWithin(args);
  return hits.length > 0 ? hits : rectIntersection(args);
};

interface TaskBoardProps {
  /** Tarefas ja filtradas pela tela. */
  activities: Activity[];
  hasFilters: boolean;
  onOpen: (activity: Activity) => void;
  /** Bloquear pergunta o motivo antes (quem chama decide). */
  onRequestStatus: (activity: Activity, status: ActivityStatus) => void;
  /**
   * Criacao rapida no fim das colunas Nao iniciadas e Em andamento (regra Q10): so o titulo, no status da coluna.
   * Devolve se criou (o campo limpa e continua aberto para a proxima).
   */
  onQuickAdd?: (title: string, status: ActivityStatus) => Promise<boolean>;
  /** Menu rapido "..." e "Assumir" no cartao. */
  quick?: TaskQuickProps;
}

/** Colunas com "+ Adicionar tarefa": bloquear pede um motivo e concluir nao e criar. */
const QUICK_ADD: ActivityStatus[] = ['AFazer', 'EmAndamento'];

/**
 * Quadro de tarefas em quatro colunas por status. Arrastar um card para outra coluna muda o status; no celular,
 * segurar o card antes de arrastar (ou usar o selo de status). A explicacao fica na Ajuda, nao na tela.
 */
export function TaskBoard({ activities, hasFilters, onOpen, onRequestStatus, onQuickAdd, quick }: TaskBoardProps) {
  const [dragging, setDragging] = useState<Activity | null>(null);

  const sensors = useSensors(
    // Mouse: o arraste so comeca depois de mover alguns pixels, entao um clique simples abre o card.
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    // Toque: segurar o card um instante antes de arrastar; deslizar o dedo direto continua rolando a tela.
    useSensor(TouchSensor, { activationConstraint: { delay: 250, tolerance: 8 } })
  );

  function handleDragStart(event: DragStartEvent) {
    setDragging(activities.find((activity) => activity.id === event.active.id) ?? null);
  }

  /** Soltar numa coluna muda o status (na mesma coluna, nada acontece). */
  function handleDragEnd(event: DragEndEvent) {
    setDragging(null);
    const activity = activities.find((item) => item.id === event.active.id);
    const status = event.over?.id as ActivityStatus | undefined;
    if (activity && status && activity.status !== status) onRequestStatus(activity, status);
  }

  return (
    <>
      <DndContext
        sensors={sensors}
        collisionDetection={detectColumn}
        onDragStart={handleDragStart}
        onDragEnd={handleDragEnd}
        onDragCancel={() => setDragging(null)}
      >
        <div className="board">
          {COLUMNS.map((column) => {
            const cards = activities
              .filter((activity) => activity.status === column.status)
              .sort(column.status === 'Concluida' ? compareDone : compareOpen);

            return (
              <BoardColumn key={column.status} {...column} count={cards.length}>
                {cards.length === 0 ? (
                  <p className="board__empty">{hasFilters ? 'Nenhuma tarefa com esses filtros.' : 'Nenhuma tarefa.'}</p>
                ) : (
                  <div className="board__cards">
                    {cards.map((activity) => (
                      <DraggableCard
                        key={activity.id}
                        activity={activity}
                        onOpen={() => onOpen(activity)}
                        onStatusChange={(status) => onRequestStatus(activity, status)}
                        quick={quick}
                      />
                    ))}
                  </div>
                )}
                {onQuickAdd && QUICK_ADD.includes(column.status) ? (
                  <QuickAdd onAdd={(title) => onQuickAdd(title, column.status)} />
                ) : null}
              </BoardColumn>
            );
          })}
        </div>

        {/* O card muda de coluna assim que e solto, entao nao ha animacao de volta. */}
        <DragOverlay dropAnimation={null}>{dragging ? <BoardCard activity={dragging} overlay /> : null}</DragOverlay>
      </DndContext>
    </>
  );
}

/** "+ Adicionar tarefa": abre um campo so de titulo; Enter cria, Esc cancela, e o campo fica aberto para a proxima. */
function QuickAdd({ onAdd }: { onAdd: (title: string) => Promise<boolean> }) {
  const [open, setOpen] = useState(false);
  const [title, setTitle] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function cancel() {
    setOpen(false);
    setTitle('');
    setError(null);
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (title.trim().length < 3) {
      setError('Informe um título com ao menos 3 caracteres.');
      return;
    }
    setBusy(true);
    const created = await onAdd(title.trim());
    setBusy(false);
    if (created) {
      setTitle('');
      setError(null);
    }
  }

  if (!open) {
    return (
      <button type="button" className="board__add" onClick={() => setOpen(true)}>
        <IconPlus size={14} />
        Adicionar tarefa
      </button>
    );
  }

  return (
    <form className="board__add-form" onSubmit={(event) => void submit(event)}>
      <input
        className={`input${error ? ' input--invalid' : ''}`}
        aria-invalid={Boolean(error)}
        autoFocus
        aria-label="Título da nova tarefa"
        placeholder="Título da tarefa"
        value={title}
        disabled={busy}
        onChange={(event) => {
          setTitle(event.target.value);
          setError(null);
        }}
        onKeyDown={(event) => {
          if (event.key === 'Escape') cancel();
        }}
      />
      {error ? <span className="field__error" role="alert">{error}</span> : null}
      <div className="board__add-actions">
        <Button type="submit" small variant="primary" loading={busy}>
          Adicionar
        </Button>
        <Button type="button" small variant="ghost" onClick={cancel}>
          Cancelar
        </Button>
      </div>
    </form>
  );
}

interface BoardColumnProps {
  status: ActivityStatus;
  title: string;
  hint?: string;
  count: number;
  children: ReactNode;
}

/** Coluna que recebe os cards soltos; fica destacada enquanto um card de outra coluna passa por cima. */
function BoardColumn({ status, title, hint, count, children }: BoardColumnProps) {
  const { setNodeRef, isOver, active } = useDroppable({ id: status });
  const highlighted = isOver && active?.data.current?.status !== status;

  return (
    <section ref={setNodeRef} className={`board__col${highlighted ? ' board__col--over' : ''}`} aria-label={title}>
      <header className="board__head">
        {/* Bolinha na cor do selo de status (a mesma da lista). */}
        <span className={`board__dot board__dot--${status}`} aria-hidden="true" />
        <span>{title}</span>
        {hint ? <span className="board__hint">{hint}</span> : null}
        <span className="board__count num">{count}</span>
      </header>
      {children}
    </section>
  );
}

interface BoardCardProps {
  activity: Activity;
  onOpen?: () => void;
  onStatusChange?: (status: ActivityStatus) => void;
  /** Copia que acompanha o ponteiro durante o arraste. */
  overlay?: boolean;
  cardRef?: (element: HTMLElement | null) => void;
  listeners?: DraggableSyntheticListeners;
  /** O card original, enquanto a copia esta sendo arrastada. */
  dragging?: boolean;
  quick?: TaskQuickProps;
}

function DraggableCard(props: BoardCardProps) {
  const { setNodeRef, listeners, isDragging } = useDraggable({
    id: props.activity.id,
    data: { status: props.activity.status }
  });
  return <BoardCard {...props} cardRef={setNodeRef} listeners={listeners} dragging={isDragging} />;
}

/** Card da tarefa: clicar abre a tarefa; o nome do projeto leva para o projeto. */
function BoardCard({ activity, onOpen, onStatusChange, overlay, cardRef, listeners, dragging, quick }: BoardCardProps) {
  const done = activity.status === 'Concluida';
  const canAssume = Boolean(quick?.myVolunteerId) && !done && !overlay;
  const modifiers = [
    done ? ' board-card--done' : '',
    overlay ? ' board-card--overlay' : '',
    dragging ? ' board-card--dragging' : ''
  ].join('');

  return (
    <article ref={cardRef} className={`board-card${modifiers}`} onClick={onOpen} {...listeners}>
      <div className="board-card__top">
        {/* O clique sobe ate o card; o botao existe para abrir pelo teclado. */}
        <button type="button" className="board-card__title">
          {activity.title}
        </button>
        {!done ? <UrgentBadge priority={activity.priority} /> : null}
        {quick && !overlay ? (
          <TaskQuickMenu activity={activity} myVolunteerId={quick.myVolunteerId} people={quick.people} onAction={quick.onAction} />
        ) : null}
      </div>

      {activity.projectId || showsSector(activity) ? (
        <div className="board-card__where">
          <SectorTag activity={activity} />
          {activity.projectId ? (
            <Link
              className="board-card__project"
              to={`/projetos/${activity.projectId}`}
              draggable={false}
              title={activity.projectName ?? undefined}
              onClick={(event) => event.stopPropagation()}
            >
              {/* So "Sra. Rosangela": com o programa na frente, a coluna estreita cortava justo o nome da pessoa. */}
              {shortProjectName(activity.projectName ?? '', activity.programName).title}
            </Link>
          ) : null}
        </div>
      ) : null}

      {activity.tags.length > 0 ? (
        <div className="board-card__tags">
          <TagChips tags={activity.tags} />
        </div>
      ) : null}

      {activity.status === 'Bloqueada' && activity.blockedReason ? (
        <p className="board-card__blocked">{activity.blockedReason}</p>
      ) : null}

      <ActivityCounters activity={activity} />

      <div className="board-card__foot">
        {activity.assignedVolunteerName ? (
          <span className="board-card__person">
            <TaskPeople activity={activity} size={20} />
          </span>
        ) : canAssume ? (
          // Botao dentro do card: o clique e o "segurar" nao abrem a tarefa nem comecam o arraste.
          <button
            type="button"
            className="task-assume"
            title="Ficar com esta tarefa"
            onClick={(event) => {
              event.stopPropagation();
              quick!.onAction(activity, { type: 'assume' });
            }}
            onMouseDown={(event) => event.stopPropagation()}
            onTouchStart={(event) => event.stopPropagation()}
          >
            Assumir
          </button>
        ) : (
          <span className="board-card__person board-card__person--none">Sem responsável</span>
        )}

        <span
          className={`board-card__due${!done && isOverdue(activity) ? ' board-card__due--late' : ''}`}
          title={
            done
              ? activity.completedAt
                ? `Concluída em ${formatDate(activity.completedAt)}`
                : undefined
              : dueDateTitle(activity.dueDate)
          }
        >
          {/* Ja esta na coluna Concluidas: basta o dia curto, e o nome da pessoa nao corta. */}
          {done ? (activity.completedAt ? `em ${shortDate(activity.completedAt)}` : 'concluída') : dueText(activity)}
        </span>
      </div>

      {/* No celular (e em telas de toque) o status tambem muda pelo selo, alem de arrastar. Tocar nele
          nao abre o card nem comeca um arraste. */}
      <div
        className="board-card__status"
        onClick={(event) => event.stopPropagation()}
        onMouseDown={(event) => event.stopPropagation()}
        onTouchStart={(event) => event.stopPropagation()}
      >
        <ActivityStatusSelect
          status={activity.status}
          label={`Status de ${activity.title}`}
          onChange={(status) => onStatusChange?.(status)}
        />
      </div>
    </article>
  );
}
