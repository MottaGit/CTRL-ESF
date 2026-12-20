import type { Activity } from '../../types/api';
import { Avatar } from '../ui/Avatar';
import { peopleLabel, peopleOf } from './taskUtils';

/** Quem esta na tarefa: a foto e o nome do responsavel. Sem ninguem, nao mostra nada (quem usa decide o "Sem responsavel"). */
export function TaskPeople({ activity, size = 22 }: { activity: Activity; size?: number }) {
  const people = peopleOf(activity);
  if (people.length === 0) return null;
  return (
    <span className="task-people">
      <span className="task-people__faces">
        {people.map((person) => (
          <Avatar key={person.id} name={person.name} photoUrl={person.photoUrl} size={size} />
        ))}
      </span>
      <span className="task-people__names">{peopleLabel(activity)}</span>
    </span>
  );
}
