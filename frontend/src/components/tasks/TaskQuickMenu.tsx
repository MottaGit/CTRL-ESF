import { useState } from 'react';
import type { Activity } from '../../types/api';
import { todayInputValue } from '../../utils/format';
import { Button } from '../ui/Button';
import { Select, TextInput } from '../ui/Field';
import { IconArchive, IconCalendar, IconMore, IconRestore, IconUserCheck, IconVolunteers } from '../ui/Icons';
import { usePopover } from '../ui/usePopover';

/** O que o menu rapido pede para a tela fazer (ela grava e mostra o aviso, com "Desfazer" quando cabe). */
export type QuickAction =
  | { type: 'assume' }
  | { type: 'assign'; volunteerId: string | null }
  | { type: 'due'; dueDate: string | null }
  | { type: 'urgent'; urgent: boolean }
  | { type: 'archive' }
  | { type: 'restore' };

interface TaskQuickMenuProps {
  activity: Activity;
  /** Voluntario de quem esta logado (para "Assumir"). */
  myVolunteerId: string | null;
  /** Quem pode ser responsavel (voluntarios ativos). */
  people: Array<{ id: string; name: string }>;
  onAction: (activity: Activity, action: QuickAction) => void;
}

// So um menu rapido aberto por vez: o clique dentro de um nao chega ao documento (para nao abrir a tarefa nem comecar
// o arraste), entao quem abre fecha o anterior.
let closeOpenMenu: (() => void) | null = null;

/** Dia daqui a `days` dias, como a API recebe (yyyy-mm-dd). */
function dayFromToday(days: number) {
  if (days === 0) return todayInputValue();
  const date = new Date(`${todayInputValue()}T12:00:00`);
  date.setDate(date.getDate() + days);
  const month = `${date.getMonth() + 1}`.padStart(2, '0');
  const day = `${date.getDate()}`.padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/**
 * Menu "..." do cartao do quadro e da linha da lista: muda responsavel, prazo e urgencia e arquiva sem abrir a tarefa
 * (regra L5: so o que e de um toque; o resto se edita abrindo). A visita tem dia, turno e duas pessoas: so urgencia e
 * arquivar. Na arquivada, so "Restaurar".
 */
export function TaskQuickMenu({ activity, myVolunteerId, people, onAction }: TaskQuickMenuProps) {
  const { open, setOpen, ref } = usePopover();
  const [panel, setPanel] = useState<'menu' | 'person' | 'due'>('menu');
  const [due, setDue] = useState(activity.dueDate?.slice(0, 10) ?? '');
  const visit = activity.kind === 'Visita';
  const done = activity.status === 'Concluida';
  const archived = Boolean(activity.archivedAt);
  const label = `Ações rápidas de "${activity.title}"`;

  function choose(action: QuickAction) {
    setOpen(false);
    setPanel('menu');
    onAction(activity, action);
  }

  function toggle() {
    setPanel('menu');
    setDue(activity.dueDate?.slice(0, 10) ?? '');
    if (!open) {
      closeOpenMenu?.();
      closeOpenMenu = () => setOpen(false);
    }
    setOpen(!open);
  }

  const sorted = [...people].sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'));

  return (
    // O clique no menu nao abre a tarefa nem comeca a arrastar o cartao. As teclas passam: o quadro nao arrasta pelo
    // teclado, e o Esc precisa chegar ao documento para fechar o menu.
    <div
      className="menu task-quick"
      ref={ref}
      onClick={(event) => event.stopPropagation()}
      onMouseDown={(event) => event.stopPropagation()}
      onTouchStart={(event) => event.stopPropagation()}
    >
      <Button
        small
        variant="ghost"
        icon={<IconMore size={16} />}
        aria-label={label}
        title="Ações rápidas"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={toggle}
      />
      {open ? (
        <div className="menu__list task-quick__list" role="menu" aria-label={label}>
          {archived ? (
            <button type="button" role="menuitem" className="menu__item" onClick={() => choose({ type: 'restore' })}>
              <IconRestore size={15} />
              Restaurar
            </button>
          ) : panel === 'person' ? (
            <div className="task-quick__panel">
              <label className="task-quick__label" htmlFor={`quick-person-${activity.id}`}>
                Responsável
              </label>
              <Select
                id={`quick-person-${activity.id}`}
                autoFocus
                value={activity.assignedVolunteerId ?? ''}
                onChange={(event) => choose({ type: 'assign', volunteerId: event.target.value || null })}
              >
                <option value="">Sem responsável</option>
                {activity.assignedVolunteerId && !sorted.some((person) => person.id === activity.assignedVolunteerId) ? (
                  <option value={activity.assignedVolunteerId}>{activity.assignedVolunteerName ?? 'Responsável atual'}</option>
                ) : null}
                {sorted.map((person) => (
                  <option key={person.id} value={person.id}>
                    {person.name}
                  </option>
                ))}
              </Select>
            </div>
          ) : panel === 'due' ? (
            <form
              className="task-quick__panel"
              onSubmit={(event) => {
                event.preventDefault();
                choose({ type: 'due', dueDate: due || null });
              }}
            >
              <label className="task-quick__label" htmlFor={`quick-due-${activity.id}`}>
                Prazo
              </label>
              <div className="task-quick__days">
                <button type="button" className="chip" onClick={() => choose({ type: 'due', dueDate: dayFromToday(0) })}>
                  Hoje
                </button>
                <button type="button" className="chip" onClick={() => choose({ type: 'due', dueDate: dayFromToday(1) })}>
                  Amanhã
                </button>
                <button type="button" className="chip" onClick={() => choose({ type: 'due', dueDate: dayFromToday(7) })}>
                  Em 1 semana
                </button>
              </div>
              <TextInput id={`quick-due-${activity.id}`} type="date" value={due} onChange={(event) => setDue(event.target.value)} />
              <div className="task-quick__actions">
                {activity.dueDate ? (
                  <Button small variant="ghost" onClick={() => choose({ type: 'due', dueDate: null })}>
                    Tirar prazo
                  </Button>
                ) : null}
                <Button small type="submit" variant="primary">
                  Salvar
                </Button>
              </div>
            </form>
          ) : (
            <>
              {!visit && !done && !activity.assignedVolunteerId && myVolunteerId ? (
                <button type="button" role="menuitem" className="menu__item" onClick={() => choose({ type: 'assume' })}>
                  <IconUserCheck size={15} />
                  Assumir
                </button>
              ) : null}
              {!visit ? (
                <button type="button" role="menuitem" className="menu__item" onClick={() => setPanel('person')}>
                  <IconVolunteers size={15} />
                  Responsável…
                </button>
              ) : null}
              {!visit && !done ? (
                <button type="button" role="menuitem" className="menu__item" onClick={() => setPanel('due')}>
                  <IconCalendar size={15} />
                  Prazo…
                </button>
              ) : null}
              {!done ? (
                <label className="menu__item task-quick__check">
                  <input
                    type="checkbox"
                    checked={activity.priority === 'Alta'}
                    onChange={(event) => choose({ type: 'urgent', urgent: event.target.checked })}
                  />
                  Urgente
                </label>
              ) : null}
              <button type="button" role="menuitem" className="menu__item" onClick={() => choose({ type: 'archive' })}>
                <IconArchive size={15} />
                Arquivar
              </button>
            </>
          )}
        </div>
      ) : null}
    </div>
  );
}
