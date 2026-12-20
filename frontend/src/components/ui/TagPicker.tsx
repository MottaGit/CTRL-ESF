import { useMemo, useRef, useState, type KeyboardEvent } from 'react';
import { tagsApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import type { Tag } from '../../types/api';
import { byLabelName, fold, nextLabelColor, tagList, useTags } from '../../utils/labels';
import { ColorChoice, LabelChip, labelStyle } from './LabelChip';
import { usePopover } from './usePopover';

interface TagPickerProps {
  id?: string;
  value: Tag[];
  onChange: (tags: Tag[]) => void;
  /** Erro de criar a etiqueta (o campo nao tem aviso proprio). */
  onError?: (message: string) => void;
}

/**
 * Campo de etiquetas da tarefa e do projeto: as escolhidas viram chips com ×; digitar filtra as do nucleo e, se nao
 * houver uma com esse nome, oferece criar na hora, com a cor escolhida ali mesmo (como no Trello).
 */
export function TagPicker({ id, value, onChange, onError }: TagPickerProps) {
  const all = useTags();
  const { open, setOpen, ref } = usePopover();
  const [text, setText] = useState('');
  const [highlight, setHighlight] = useState(0);
  const [creating, setCreating] = useState(false);
  const [newColor, setNewColor] = useState<string | null>(null);
  const input = useRef<HTMLInputElement>(null);

  const term = fold(text);
  const options = useMemo(
    () => all
      .filter((tag) => !value.some((chosen) => chosen.id === tag.id))
      .filter((tag) => !term || fold(tag.name).includes(term))
      .sort(byLabelName),
    [all, value, term]
  );
  const clean = text.trim().replace(/\s+/g, ' ');
  const exact = all.find((tag) => fold(tag.name) === term);
  const canCreate = clean.length > 0 && !exact;
  const color = newColor ?? nextLabelColor(all);
  // A ultima linha da lista e "Criar" (quando cabe).
  const total = options.length + (canCreate ? 1 : 0);

  function choose(tag: Tag) {
    onChange([...value, { id: tag.id, name: tag.name, color: tag.color }]);
    setText('');
    setHighlight(0);
    input.current?.focus();
  }

  async function create() {
    if (!canCreate || creating) return;
    setCreating(true);
    try {
      const tag = await tagsApi.create({ name: clean.slice(0, 40), color });
      tagList.upsert(tag);
      setNewColor(null);
      choose(tag);
    } catch (err) {
      onError?.(err instanceof ApiError ? err.message : 'Não foi possível criar a etiqueta.');
    } finally {
      setCreating(false);
    }
  }

  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setOpen(true);
      if (total > 0) setHighlight((current) => (current + (event.key === 'ArrowDown' ? 1 : -1) + total) % total);
      return;
    }
    if (event.key === 'Enter') {
      // Enter no campo nunca envia o formulario: escolhe ou cria.
      event.preventDefault();
      if (highlight < options.length) {
        if (options[highlight]) choose(options[highlight]);
      } else void create();
      return;
    }
    if (event.key === 'Escape' && open && total > 0) {
      // Com a lista a mostra, o Esc fecha so ela; sem lista, ele chega a janela (que fecha, como sempre).
      event.preventDefault();
      event.stopPropagation();
      setOpen(false);
      return;
    }
    if (event.key === 'Backspace' && text === '' && value.length > 0) onChange(value.slice(0, -1));
  }

  return (
    <div className="tag-picker" ref={ref}>
      <div className="tag-picker__field" onClick={() => input.current?.focus()}>
        {value.map((tag) => (
          <LabelChip key={tag.id} name={tag.name} color={tag.color} onRemove={() => onChange(value.filter((item) => item.id !== tag.id))} />
        ))}
        <input
          id={id}
          ref={input}
          className="tag-picker__input"
          value={text}
          maxLength={40}
          placeholder={value.length === 0 ? 'Escolher ou criar etiqueta' : ''}
          autoComplete="off"
          role="combobox"
          aria-expanded={open}
          aria-autocomplete="list"
          onFocus={() => setOpen(true)}
          onChange={(event) => {
            setText(event.target.value);
            setHighlight(0);
            setOpen(true);
          }}
          onKeyDown={handleKey}
        />
      </div>
      {open && total > 0 ? (
        <div className="tag-picker__menu" role="listbox">
          {options.map((tag, index) => (
            <button
              key={tag.id}
              type="button"
              role="option"
              aria-selected={index === highlight}
              className={`tag-picker__option${index === highlight ? ' is-active' : ''}`}
              onMouseEnter={() => setHighlight(index)}
              onMouseDown={(event) => event.preventDefault()}
              onClick={() => choose(tag)}
            >
              <LabelChip name={tag.name} color={tag.color} />
            </button>
          ))}
          {canCreate ? (
            <div className={`tag-picker__create${highlight === options.length ? ' is-active' : ''}`}>
              <button
                type="button"
                className="tag-picker__option"
                onMouseEnter={() => setHighlight(options.length)}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => void create()}
                disabled={creating}
                aria-label={`Criar a etiqueta ${clean}`}
              >
                Criar <span className="label-chip" style={labelStyle(color)}>{clean}</span>
              </button>
              <ColorChoice
                value={color}
                label="Cor da etiqueta nova"
                onChange={(next) => {
                  setNewColor(next);
                  // O foco volta para o campo: o Enter cria com a cor escolhida.
                  input.current?.focus();
                }}
              />
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
