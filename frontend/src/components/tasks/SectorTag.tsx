import type { Activity } from '../../types/api';
import { sectorLabel } from '../../utils/format';

/** A tarefa de projeto do setor Projetos e o caso comum: so as outras levam a etiqueta do setor. */
export function showsSector(activity: Pick<Activity, 'projectId' | 'sector'>) {
  return !activity.projectId || activity.sector !== 'Projetos';
}

/** Etiqueta do setor da tarefa, nas listas e no quadro (some quando nao diz nada de novo). */
export function SectorTag({ activity }: { activity: Pick<Activity, 'projectId' | 'sector'> }) {
  if (!showsSector(activity)) return null;
  return <span className="sector-tag">{sectorLabel(activity.sector)}</span>;
}
