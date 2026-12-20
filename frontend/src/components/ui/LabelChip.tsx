import type { CSSProperties } from 'react';
import type { Tag } from '../../types/api';
import { PROGRAM_COLORS, programHex } from '../../utils/programs';
import { IconClose } from './Icons';

/** Cor da etiqueta como variavel de CSS: o fundo e o texto do chip saem dela (styles/components.css). */
export function labelStyle(color: string | null | undefined) {
  return { '--label': programHex(color) } as CSSProperties;
}

/** Etiqueta colorida (nome numa faixa tingida da cor dela), como as do Trello. */
export function LabelChip({ name, color, onRemove }: { name: string; color: string; onRemove?: () => void }) {
  return (
    <span className="label-chip" style={labelStyle(color)} title={name}>
      <span className="label-chip__name">{name}</span>
      {onRemove ? (
        <button type="button" className="label-chip__remove" onClick={onRemove} aria-label={`Tirar a etiqueta ${name}`} title={`Tirar ${name}`}>
          <IconClose size={12} />
        </button>
      ) : null}
    </span>
  );
}

/** As etiquetas de uma tarefa ou projeto numa linha; passando de `max`, as outras viram "+N". */
export function TagChips({ tags, max = 3 }: { tags: Tag[] | null | undefined; max?: number }) {
  if (!tags || tags.length === 0) return null;
  const shown = tags.slice(0, max);
  const hidden = tags.slice(max);
  return (
    <span className="label-chips">
      {shown.map((tag) => (
        <LabelChip key={tag.id} name={tag.name} color={tag.color} />
      ))}
      {hidden.length > 0 ? (
        <span className="label-chips__more" title={hidden.map((tag) => tag.name).join(', ')}>
          +{hidden.length}
        </span>
      ) : null}
    </span>
  );
}

/** Escolha da cor (as mesmas dos programas), em bolinhas. */
export function ColorChoice({ value, onChange, label = 'Cor' }: { value: string; onChange: (color: string) => void; label?: string }) {
  return (
    <div className="color-choice" role="radiogroup" aria-label={label}>
      {PROGRAM_COLORS.map((color) => (
        <button
          key={color.key}
          type="button"
          role="radio"
          aria-checked={value === color.key}
          aria-label={color.label}
          title={color.label}
          className={`color-choice__dot${value === color.key ? ' is-selected' : ''}`}
          style={labelStyle(color.key)}
          onClick={() => onChange(color.key)}
        />
      ))}
    </div>
  );
}
