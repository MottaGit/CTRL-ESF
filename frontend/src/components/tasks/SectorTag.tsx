import type { Sector } from '../../types/api';
import { labelStyle } from '../ui/LabelChip';

/** Se a tarefa mostra o setor: so quando tem um (a de projeto em geral nao tem). */
export function showsSector(activity: { sector?: Sector | null }) {
  return !!activity.sector;
}

/** Setor da tarefa ou da pessoa: o nome com a bolinha da cor dele, nas listas e no quadro. */
export function SectorTag({ activity }: { activity: { sector?: Sector | null } }) {
  if (!activity.sector) return null;
  return <SectorName sector={activity.sector} />;
}

export function SectorName({ sector }: { sector: Sector }) {
  return (
    <span className="sector-tag" style={labelStyle(sector.color)}>
      <span className="sector-tag__dot" aria-hidden="true" />
      {sector.name}
    </span>
  );
}
