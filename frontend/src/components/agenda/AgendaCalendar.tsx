import {
  DndContext,
  DragOverlay,
  MouseSensor,
  TouchSensor,
  pointerWithin,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragStartEvent
} from '@dnd-kit/core';
import { useState, type CSSProperties, type ReactNode } from 'react';
import type { Activity } from '../../types/api';
import { formatDate, shiftLabel, todayInputValue } from '../../utils/format';
import { programHex } from '../../utils/programs';
import { ProgramIcon, ProgramMark } from '../programs/ProgramMark';
import { compareOpen, isOverdue, peopleLabel } from '../tasks/taskUtils';
import { Button } from '../ui/Button';
import { IconChevronLeft, IconChevronRight, IconMapPin, IconPlus } from '../ui/Icons';

export type CalendarMode = 'mes' | 'semana';

/** Data de um projeto na agenda: o inicio ou a previsao de termino. */
export interface AgendaProjectDate {
  projectId: string;
  name: string;
  /** yyyy-mm-dd */
  day: string;
  kind: 'inicio' | 'fim';
  icon: string;
  color: string;
  /** A previsao de termino passou e o projeto continua aberto. */
  late: boolean;
}

/** O que um dia mostra: datas de projeto primeiro, depois as tarefas. */
type Entry = { type: 'project'; date: AgendaProjectDate } | { type: 'task'; activity: Activity };

function entryKey(entry: Entry) {
  return entry.type === 'task' ? entry.activity.id : `${entry.date.projectId}:${entry.date.kind}`;
}

function isLateEntry(entry: Entry) {
  return entry.type === 'task' ? isOverdue(entry.activity) : entry.date.late;
}

/** Quantos itens o dia mostra no mes antes do "+N"; a semana mostra todos. */
const MONTH_VISIBLE = 3;
/** Quantas tarefas sem prazo aparecem antes do "Mostrar mais". */
const UNDATED_VISIBLE = 12;
const WEEK_DAYS = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'];

// Datas como texto yyyy-mm-dd (o mesmo da API); a conta e feita ao meio-dia para o horario de verao nao mudar o dia.
function toDate(day: string) {
  return new Date(`${day}T12:00:00`);
}
function toDay(date: Date) {
  const month = `${date.getMonth() + 1}`.padStart(2, '0');
  const day = `${date.getDate()}`.padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
export function addDays(day: string, days: number) {
  const date = toDate(day);
  date.setDate(date.getDate() + days);
  return toDay(date);
}
function addMonths(day: string, months: number) {
  const date = toDate(day);
  date.setDate(1);
  date.setMonth(date.getMonth() + months);
  return toDay(date);
}
/** Domingo da semana do dia (a semana comeca no domingo, como no calendario de parede). */
function weekStart(day: string) {
  return addDays(day, -toDate(day).getDay());
}
function range(first: string, count: number) {
  return Array.from({ length: count }, (_, index) => addDays(first, index));
}

/** Os dias que a grade mostra: o mes inteiro em semanas completas, ou a semana do dia. */
function visibleDays(mode: CalendarMode, anchor: string) {
  if (mode === 'semana') return range(weekStart(anchor), 7);
  const first = `${anchor.slice(0, 7)}-01`;
  const last = addDays(addMonths(first, 1), -1);
  const start = weekStart(first);
  const end = addDays(weekStart(last), 6);
  const count = Math.round((toDate(end).getTime() - toDate(start).getTime()) / 86400000) + 1;
  return range(start, count);
}

function title(mode: CalendarMode, anchor: string) {
  if (mode === 'mes') {
    const text = toDate(anchor).toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' });
    return text.charAt(0).toUpperCase() + text.slice(1);
  }
  const days = visibleDays('semana', anchor);
  const short = (day: string) => toDate(day).toLocaleDateString('pt-BR', { day: 'numeric', month: 'short' }).replace('.', '');
  return `${short(days[0])} a ${short(days[6])} de ${days[6].slice(0, 4)}`;
}

interface AgendaCalendarProps {
  /** Tarefas ja filtradas pela tela. */
  activities: Activity[];
  /** Inicio e previsao de termino dos projetos abertos. */
  projectDates: AgendaProjectDate[];
  mode: CalendarMode;
  /** Dia de referencia: o mes ou a semana mostrados (yyyy-mm-dd). */
  anchor: string;
  onNavigate: (mode: CalendarMode, anchor: string) => void;
  onOpen: (activity: Activity) => void;
  onOpenProject: (projectId: string) => void;
  /** Soltar num dia: o prazo (ou o dia da visita) muda para ele. */
  onMove: (activity: Activity, day: string) => void;
  /** "Nova tarefa" ja com o prazo no dia. */
  onCreate: (day: string) => void;
}

/**
 * Calendario da Agenda, em mes ou semana: cada tarefa no dia do prazo (a visita, no dia dela) e o inicio e a previsao de
 * termino de cada projeto aberto. Arrastar uma tarefa para outro dia muda a data (as datas do projeto mudam em Editar
 * projeto), e as sem prazo ficam embaixo, prontas para ganhar um dia. Tocar num dia mostra a lista dele (no celular, a
 * grade do mes so tem a contagem).
 */
export function AgendaCalendar({
  activities,
  projectDates,
  mode,
  anchor,
  onNavigate,
  onOpen,
  onOpenProject,
  onMove,
  onCreate
}: AgendaCalendarProps) {
  const today = todayInputValue();
  const days = visibleDays(mode, anchor);
  const [selected, setSelected] = useState<string | null>(null);
  const [dragging, setDragging] = useState<Activity | null>(null);
  const [showAllUndated, setShowAllUndated] = useState(false);

  // Dia escolhido para a lista de baixo: o tocado, senao hoje (se esta na grade), senao o primeiro do mes ou da semana.
  const focusDay =
    selected && days.includes(selected)
      ? selected
      : days.includes(today)
        ? today
        : mode === 'mes'
          ? `${anchor.slice(0, 7)}-01`
          : days[0];

  const byDay = new Map<string, Entry[]>();
  const add = (day: string, entry: Entry) => byDay.set(day, [...(byDay.get(day) ?? []), entry]);
  [...projectDates].sort((a, b) => a.name.localeCompare(b.name)).forEach((date) => add(date.day, { type: 'project', date }));
  [...activities]
    .filter((activity) => activity.dueDate)
    .sort(compareCalendar)
    .forEach((activity) => add(activity.dueDate!.slice(0, 10), { type: 'task', activity }));
  const undated = activities.filter((activity) => !activity.dueDate && activity.status !== 'Concluida').sort(compareOpen);

  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    useSensor(TouchSensor, { activationConstraint: { delay: 250, tolerance: 8 } })
  );

  function handleDragStart(event: DragStartEvent) {
    setDragging(activities.find((activity) => activity.id === event.active.id) ?? null);
  }

  function handleDragEnd(event: DragEndEvent) {
    setDragging(null);
    const activity = activities.find((item) => item.id === event.active.id);
    const over = event.over?.id ? String(event.over.id) : null;
    if (!activity || !over?.startsWith('dia:')) return;
    const day = over.slice(4);
    if (activity.dueDate?.slice(0, 10) !== day) onMove(activity, day);
  }

  function step(direction: number) {
    onNavigate(mode, mode === 'mes' ? addMonths(anchor, direction) : addDays(anchor, 7 * direction));
    setSelected(null);
  }

  const focusList = byDay.get(focusDay) ?? [];

  return (
    <DndContext
      sensors={sensors}
      collisionDetection={pointerWithin}
      onDragStart={handleDragStart}
      onDragEnd={handleDragEnd}
      onDragCancel={() => setDragging(null)}
    >
      <section className="panel calendar" aria-label="Agenda">
        <div className="calendar__bar">
          <div className="calendar__nav">
            <Button
              small
              variant="ghost"
              icon={<IconChevronLeft size={16} />}
              aria-label={mode === 'mes' ? 'Mês anterior' : 'Semana anterior'}
              title={mode === 'mes' ? 'Mês anterior' : 'Semana anterior'}
              onClick={() => step(-1)}
            />
            <Button
              small
              variant="ghost"
              icon={<IconChevronRight size={16} />}
              aria-label={mode === 'mes' ? 'Próximo mês' : 'Próxima semana'}
              title={mode === 'mes' ? 'Próximo mês' : 'Próxima semana'}
              onClick={() => step(1)}
            />
            <h2 className="calendar__title">{title(mode, anchor)}</h2>
          </div>
          <div className="calendar__nav">
            <Button
              small
              onClick={() => {
                onNavigate(mode, today);
                setSelected(today);
              }}
            >
              Hoje
            </Button>
            <div className="segmented" role="group" aria-label="Período">
              {(['mes', 'semana'] as const).map((option) => (
                <button
                  key={option}
                  type="button"
                  className={`segmented__option${mode === option ? ' segmented__option--active' : ''}`}
                  aria-pressed={mode === option}
                  onClick={() => onNavigate(option, focusDay)}
                >
                  {option === 'mes' ? 'Mês' : 'Semana'}
                </button>
              ))}
            </div>
          </div>
        </div>

        <div className={`calendar__grid calendar__grid--${mode}`}>
          {WEEK_DAYS.map((name) => (
            <div key={name} className="calendar__weekday" aria-hidden="true">
              {name}
            </div>
          ))}
          {days.map((day) => {
            const list = byDay.get(day) ?? [];
            const shown = mode === 'mes' ? list.slice(0, MONTH_VISIBLE) : list;
            return (
              <CalendarDay
                key={day}
                day={day}
                mode={mode}
                outside={mode === 'mes' && day.slice(0, 7) !== anchor.slice(0, 7)}
                today={day === today}
                selected={day === focusDay}
                count={list.length}
                lateCount={list.filter(isLateEntry).length}
                onSelect={() => setSelected(day)}
                onCreate={() => onCreate(day)}
              >
                {shown.map((entry) =>
                  entry.type === 'task' ? (
                    <DraggableChip key={entryKey(entry)} activity={entry.activity} onOpen={() => onOpen(entry.activity)} />
                  ) : (
                    <ProjectChip key={entryKey(entry)} date={entry.date} onOpen={() => onOpenProject(entry.date.projectId)} />
                  )
                )}
                {list.length > shown.length ? (
                  <button type="button" className="calendar__more" onClick={() => setSelected(day)}>
                    +{list.length - shown.length}
                  </button>
                ) : null}
              </CalendarDay>
            );
          })}
        </div>

        {/* No mes, a lista do dia escolhido: no celular e o que mostra o dia; no computador, o "+N" do dia cheio.
            A semana ja mostra tudo. */}
        {mode === 'mes' ? (
        <div className="calendar__agenda">
          <div className="calendar__agenda-head">
            <h3 className="calendar__agenda-title">
              {toDate(focusDay).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })}
            </h3>
            <Button small variant="ghost" icon={<IconPlus size={14} />} onClick={() => onCreate(focusDay)}>
              Nova tarefa
            </Button>
          </div>
          {focusList.length === 0 ? (
            <p className="calendar__empty">Nada marcado neste dia.</p>
          ) : (
            <ul className="calendar__list">
              {focusList.map((entry) => (
                <li key={entryKey(entry)}>
                  {entry.type === 'task' ? (
                    <AgendaRow activity={entry.activity} onOpen={() => onOpen(entry.activity)} />
                  ) : (
                    <ProjectRow date={entry.date} onOpen={() => onOpenProject(entry.date.projectId)} />
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
        ) : null}

        {undated.length > 0 ? (
          <div className="calendar__undated">
            <h3 className="calendar__agenda-title">
              Sem prazo <span className="num">{undated.length}</span>
            </h3>
            <p className="calendar__hint">Arraste para um dia para dar o prazo.</p>
            <div className="calendar__undated-list">
              {(showAllUndated ? undated : undated.slice(0, UNDATED_VISIBLE)).map((activity) => (
                <DraggableChip key={activity.id} activity={activity} onOpen={() => onOpen(activity)} />
              ))}
            </div>
            {undated.length > UNDATED_VISIBLE ? (
              <button type="button" className="link-button" onClick={() => setShowAllUndated((current) => !current)}>
                {showAllUndated ? 'Mostrar menos' : `Mostrar mais ${undated.length - UNDATED_VISIBLE}`}
              </button>
            ) : null}
          </div>
        ) : null}
      </section>

      <DragOverlay dropAnimation={null}>{dragging ? <Chip activity={dragging} overlay /> : null}</DragOverlay>
    </DndContext>
  );
}

/** No dia: visitas primeiro (tem hora marcada), depois urgentes, depois pelo titulo; concluidas no fim. */
function compareCalendar(a: Activity, b: Activity) {
  const done = Number(a.status === 'Concluida') - Number(b.status === 'Concluida');
  const visit = Number(b.kind === 'Visita') - Number(a.kind === 'Visita');
  return done || visit || compareOpen(a, b);
}

interface CalendarDayProps {
  day: string;
  mode: CalendarMode;
  outside: boolean;
  today: boolean;
  selected: boolean;
  count: number;
  lateCount: number;
  onSelect: () => void;
  onCreate: () => void;
  children: ReactNode;
}

function CalendarDay({ day, mode, outside, today, selected, count, lateCount, onSelect, onCreate, children }: CalendarDayProps) {
  const { setNodeRef, isOver } = useDroppable({ id: `dia:${day}` });
  const date = toDate(day);
  const label = date.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' });
  const classes = [
    'calendar__day',
    outside ? 'calendar__day--outside' : '',
    today ? 'calendar__day--today' : '',
    selected ? 'calendar__day--selected' : '',
    isOver ? 'calendar__day--over' : ''
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <div ref={setNodeRef} className={classes}>
      <div className="calendar__day-head">
        <button
          type="button"
          className="calendar__date"
          aria-label={`${label}${count ? `: ${count} ${count === 1 ? 'item' : 'itens'}` : ''}`}
          aria-pressed={selected}
          onClick={onSelect}
        >
          {mode === 'semana' ? <span className="calendar__date-week">{WEEK_DAYS[date.getDay()]}</span> : null}
          {date.getDate()}
        </button>
        <button
          type="button"
          className="calendar__add"
          aria-label={`Nova tarefa em ${formatDate(day)}`}
          title="Nova tarefa neste dia"
          onClick={onCreate}
        >
          <IconPlus size={14} />
        </button>
      </div>
      {/* Celular, no mes: so pontinhos (a lista do dia fica embaixo). */}
      {count > 0 ? (
        <span className={`calendar__dots${lateCount ? ' calendar__dots--late' : ''}`} aria-hidden="true">
          {count}
        </span>
      ) : null}
      <div className="calendar__chips">{children}</div>
    </div>
  );
}

function DraggableChip({ activity, onOpen }: { activity: Activity; onOpen: () => void }) {
  const done = activity.status === 'Concluida';
  const { setNodeRef, listeners, attributes, isDragging } = useDraggable({ id: activity.id, disabled: done });
  return (
    <Chip
      activity={activity}
      onOpen={onOpen}
      chipRef={setNodeRef}
      dragging={isDragging}
      dragProps={done ? undefined : { ...listeners, ...attributes }}
    />
  );
}

interface ChipProps {
  activity: Activity;
  onOpen?: () => void;
  overlay?: boolean;
  dragging?: boolean;
  chipRef?: (element: HTMLElement | null) => void;
  dragProps?: Record<string, unknown>;
}

/** Tarefa no dia: a cor da borda e a do status; atrasada fica em vermelho e diz no title. */
function Chip({ activity, onOpen, overlay, dragging, chipRef, dragProps }: ChipProps) {
  const late = isOverdue(activity);
  const visit = activity.kind === 'Visita';
  const classes = [
    'cal-chip',
    `cal-chip--${activity.status}`,
    late ? 'cal-chip--late' : '',
    overlay ? 'cal-chip--overlay' : '',
    dragging ? 'cal-chip--dragging' : ''
  ]
    .filter(Boolean)
    .join(' ');
  const details = [
    activity.title,
    visit ? `Visita${activity.visitShift ? ` · ${shiftLabel(activity.visitShift).toLowerCase()}` : ''}` : null,
    activity.projectName,
    peopleLabel(activity),
    late ? 'atrasada' : null
  ]
    .filter(Boolean)
    .join(' · ');

  return (
    <button ref={chipRef} type="button" className={classes} title={details} onClick={onOpen} {...dragProps}>
      {visit ? <IconMapPin size={12} /> : null}
      <span className="cal-chip__title">{activity.title}</span>
    </button>
  );
}

/** Data de projeto no dia: icone e cor do projeto, sem arrastar (as datas do projeto mudam em Editar projeto). */
function ProjectChip({ date, onOpen }: { date: AgendaProjectDate; onOpen: () => void }) {
  const style = { '--program-color': programHex(date.color) } as CSSProperties;
  const what = date.kind === 'inicio' ? 'Início' : 'Fim';
  return (
    <button
      type="button"
      className={`cal-chip cal-chip--project${date.late ? ' cal-chip--late' : ''}`}
      style={style}
      title={`${date.kind === 'inicio' ? 'Início' : 'Previsão de término'} do projeto ${date.name}${date.late ? ' · atrasado' : ''}`}
      onClick={onOpen}
    >
      <ProgramIcon icon={date.icon} size={12} />
      <span className="cal-chip__title">
        {what}: {date.name}
      </span>
    </button>
  );
}

/** Linha da lista do dia para a data de um projeto. */
function ProjectRow({ date, onOpen }: { date: AgendaProjectDate; onOpen: () => void }) {
  return (
    <button type="button" className="calendar__row" onClick={onOpen}>
      <ProgramMark icon={date.icon} color={date.color} size={20} />
      <span className="calendar__row-main">
        <span className="calendar__row-title">{date.name}</span>
        <span className={`calendar__row-meta${date.late ? ' calendar__row-meta--late' : ''}`}>
          {date.kind === 'inicio' ? 'Início do projeto' : date.late ? 'Previsão de término · atrasado' : 'Previsão de término'}
        </span>
      </span>
    </button>
  );
}

/** Linha da lista do dia: titulo, onde fica e quem faz. */
function AgendaRow({ activity, onOpen }: { activity: Activity; onOpen: () => void }) {
  const late = isOverdue(activity);
  const visit = activity.kind === 'Visita';
  return (
    <button
      type="button"
      className={`calendar__row${activity.status === 'Concluida' ? ' calendar__row--done' : ''}`}
      onClick={onOpen}
    >
      <span className={`board__dot board__dot--${activity.status}`} aria-hidden="true" />
      <span className="calendar__row-main">
        <span className="calendar__row-title">
          {visit ? <IconMapPin size={14} /> : null}
          {activity.title}
        </span>
        <span className="calendar__row-meta">
          {[
            visit && activity.visitShift ? shiftLabel(activity.visitShift) : null,
            activity.projectName,
            peopleLabel(activity, true),
            late ? 'atrasada' : null
          ]
            .filter(Boolean)
            .join(' · ')}
        </span>
      </span>
    </button>
  );
}
