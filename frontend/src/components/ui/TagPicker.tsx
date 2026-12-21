import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { tagsApi } from '../../api/endpoints';
import { ApiError } from '../../api/client';
import type { Tag } from '../../types/api';
import { byLabelName, fold, nextLabelColor, tagList, useTags } from '../../utils/labels';
import { emitTasksChanged } from '../../utils/taskEvents';
import { Button } from './Button';
import { IconCheck, IconChevronLeft, IconClose, IconEdit, IconPlus } from './Icons';
import { ColorChoice, LabelChip, labelStyle } from './LabelChip';
import { usePopover } from './usePopover';

interface TagPickerProps {
  id?: string;
  value: Tag[];
  onChange: (tags: Tag[]) => void;
  /** Erro de criar, editar ou excluir a etiqueta (o campo nao tem aviso proprio). */
  onError?: (message: string) => void;
  /** Lado em que o painel abre: 'end' na coluna de propriedades (cresce para a esquerda). */
  align?: 'start' | 'end';
}

type Screen =
  | { kind: 'list' }
  | { kind: 'create'; name: string; color: string }
  | { kind: 'edit'; tag: Tag; name: string; color: string }
  | { kind: 'delete'; tag: Tag };

/**
 * Etiquetas da tarefa e do projeto, como no Trello: as escolhidas aparecem como chips e um clique abre o painel com
 * todas as do nucleo. No painel qualquer pessoa busca, marca e desmarca (cada clique vale na hora), cria uma nova com a
 * cor, renomeia, troca a cor e exclui, sem ir a Configuracoes.
 */
export function TagPicker({ id, value, onChange, onError, align = 'start' }: TagPickerProps) {
  const all = useTags();
  const { open, setOpen, ref } = usePopover();
  const [screen, setScreen] = useState<Screen>({ kind: 'list' });
  const [text, setText] = useState('');
  const [highlight, setHighlight] = useState(0);
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const search = useRef<HTMLInputElement>(null);

  // Ao abrir, sempre na lista, com a busca limpa e em foco.
  useEffect(() => {
    if (!open) return;
    setScreen({ kind: 'list' });
    setText('');
    setHighlight(0);
    setProblem(null);
  }, [open]);
  useEffect(() => {
    if (open && screen.kind === 'list') search.current?.focus();
  }, [open, screen.kind]);

  // O nome e a cor vem da lista do nucleo (outra tela pode ter renomeado); a tarefa so guarda quais sao.
  const shown = value.map((tag) => all.find((item) => item.id === tag.id) ?? tag);
  const chosen = new Set(value.map((tag) => tag.id));

  const term = fold(text);
  const options = useMemo(
    () => all.filter((tag) => !term || fold(tag.name).includes(term)).sort(byLabelName),
    [all, term]
  );
  const clean = text.trim().replace(/\s+/g, ' ');
  const exact = all.some((tag) => fold(tag.name) === term);
  const canCreate = clean.length > 0 && !exact;

  function close() {
    setOpen(false);
    trigger.current?.focus();
  }

  function fail(err: unknown, fallback: string) {
    const message = err instanceof ApiError ? err.message : fallback;
    setProblem(message);
    onError?.(message);
  }

  function toggle(tag: Tag) {
    onChange(
      chosen.has(tag.id)
        ? value.filter((item) => item.id !== tag.id)
        : [...value, { id: tag.id, name: tag.name, color: tag.color }]
    );
  }

  function startCreate(name = clean) {
    setProblem(null);
    setScreen({ kind: 'create', name: name.slice(0, 40), color: nextLabelColor(all) });
  }

  async function create(event?: FormEvent) {
    event?.preventDefault();
    if (screen.kind !== 'create' || busy) return;
    const name = screen.name.trim().replace(/\s+/g, ' ');
    if (!name) {
      setProblem('Dê um nome à etiqueta.');
      return;
    }
    setBusy(true);
    setProblem(null);
    try {
      const tag = await tagsApi.create({ name, color: screen.color });
      tagList.upsert(tag);
      onChange([...value, { id: tag.id, name: tag.name, color: tag.color }]);
      setText('');
      setScreen({ kind: 'list' });
    } catch (err) {
      fail(err, 'Não foi possível criar a etiqueta.');
    } finally {
      setBusy(false);
    }
  }

  async function saveEdit(event?: FormEvent) {
    event?.preventDefault();
    if (screen.kind !== 'edit' || busy) return;
    const name = screen.name.trim().replace(/\s+/g, ' ');
    if (!name) {
      setProblem('Dê um nome à etiqueta.');
      return;
    }
    setBusy(true);
    setProblem(null);
    try {
      const tag = await tagsApi.update(screen.tag.id, { name, color: screen.color });
      tagList.upsert(tag);
      // Os cartoes e listas atras da janela mostram o nome e a cor novos.
      emitTasksChanged();
      setScreen({ kind: 'list' });
    } catch (err) {
      fail(err, 'Não foi possível salvar a etiqueta.');
    } finally {
      setBusy(false);
    }
  }

  async function remove() {
    if (screen.kind !== 'delete' || busy) return;
    const tag = screen.tag;
    setBusy(true);
    setProblem(null);
    try {
      await tagsApi.remove(tag.id);
      tagList.remove(tag.id);
      emitTasksChanged();
      // Na tarefa aberta, a etiqueta ja saiu no servidor; aqui ela sai da tela (sem gravar de novo).
      if (chosen.has(tag.id)) onChange(value.filter((item) => item.id !== tag.id));
      setScreen({ kind: 'list' });
    } catch (err) {
      fail(err, 'Não foi possível excluir a etiqueta.');
    } finally {
      setBusy(false);
    }
  }

  // Teclado: setas andam pela lista, Enter marca ou cria, Esc volta (no formulario) ou fecha o painel sem fechar a janela.
  const total = options.length + (canCreate ? 1 : 0);
  function handleKey(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      if (screen.kind === 'list') close();
      else setScreen({ kind: 'list' });
      return;
    }
    if (screen.kind !== 'list') return;
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (total > 0) setHighlight((current) => (current + (event.key === 'ArrowDown' ? 1 : -1) + total) % total);
      return;
    }
    if (event.key === 'Enter' && event.target === search.current) {
      event.preventDefault();
      if (highlight < options.length && options[highlight]) toggle(options[highlight]);
      else if (canCreate) startCreate();
    }
  }

  const preview =
    screen.kind === 'create' || screen.kind === 'edit' ? (
      <div className="tag-pop__preview">
        <span className="tag-pop__bar" style={labelStyle(screen.color)}>
          {screen.name.trim() || 'Etiqueta'}
        </span>
      </div>
    ) : null;

  return (
    <div className="tag-select" ref={ref}>
      <button
        id={id}
        ref={trigger}
        type="button"
        className={`tag-select__trigger${shown.length > 0 ? "" : " is-empty"}`}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={
          shown.length > 0 ? `Etiquetas: ${shown.map((tag) => tag.name).join(', ')}. Mudar etiquetas` : 'Adicionar etiqueta'
        }
        onClick={() => setOpen(!open)}
      >
        {shown.map((tag) => (
          <LabelChip key={tag.id} name={tag.name} color={tag.color} />
        ))}
        <span className="tag-select__plus" aria-hidden="true">
          <IconPlus size={14} />
        </span>
        {shown.length > 0 ? null : <span>Adicionar etiqueta</span>}
      </button>

      {open ? (
        <div
          className={`tag-pop${align === 'end' ? ' tag-pop--end' : ''}`}
          role="dialog"
          aria-label="Etiquetas"
          onKeyDown={handleKey}
        >
          <div className="tag-pop__head">
            {screen.kind !== 'list' ? (
              <button
                type="button"
                className="tag-pop__icon"
                aria-label="Voltar para a lista"
                title="Voltar"
                onClick={() => setScreen({ kind: 'list' })}
              >
                <IconChevronLeft size={16} />
              </button>
            ) : null}
            <span className="tag-pop__title">
              {screen.kind === 'list'
                ? 'Etiquetas'
                : screen.kind === 'create'
                  ? 'Criar etiqueta'
                  : screen.kind === 'edit'
                    ? 'Editar etiqueta'
                    : 'Excluir etiqueta'}
            </span>
            <button type="button" className="tag-pop__icon" aria-label="Fechar etiquetas" title="Fechar" onClick={close}>
              <IconClose size={16} />
            </button>
          </div>

          {problem ? (
            <p className="tag-pop__error" role="alert">
              {problem}
            </p>
          ) : null}

          {screen.kind === 'list' ? (
            <>
              <input
                ref={search}
                className="input tag-pop__search"
                value={text}
                maxLength={40}
                placeholder="Buscar ou criar etiqueta"
                aria-label="Buscar ou criar etiqueta"
                autoComplete="off"
                onChange={(event) => {
                  setText(event.target.value);
                  setHighlight(0);
                }}
              />
              {options.length > 0 ? (
                <ul className="tag-pop__list" role="listbox" aria-multiselectable="true" aria-label="Etiquetas do núcleo">
                  {options.map((tag, index) => {
                    const on = chosen.has(tag.id);
                    return (
                      <li key={tag.id} className={`tag-pop__row${index === highlight ? ' is-active' : ''}`}>
                        <button
                          type="button"
                          role="option"
                          aria-selected={on}
                          className="tag-pop__option"
                          onMouseEnter={() => setHighlight(index)}
                          onClick={() => toggle(tag)}
                        >
                          <span className={`tag-pop__check${on ? ' is-on' : ''}`} aria-hidden="true">
                            {on ? <IconCheck size={12} /> : null}
                          </span>
                          <span className="tag-pop__bar" style={labelStyle(tag.color)}>
                            {tag.name}
                          </span>
                        </button>
                        <button
                          type="button"
                          className="tag-pop__icon"
                          aria-label={`Editar a etiqueta ${tag.name}`}
                          title="Editar etiqueta"
                          onClick={() => {
                            setProblem(null);
                            setScreen({ kind: 'edit', tag, name: tag.name, color: tag.color });
                          }}
                        >
                          <IconEdit size={14} />
                        </button>
                      </li>
                    );
                  })}
                </ul>
              ) : (
                <p className="tag-pop__empty">
                  {all.length === 0 ? 'O núcleo ainda não tem etiquetas.' : 'Nenhuma etiqueta com esse nome.'}
                </p>
              )}
              <button
                type="button"
                className={`tag-pop__create${highlight === options.length && canCreate ? ' is-active' : ''}`}
                onMouseEnter={() => canCreate && setHighlight(options.length)}
                onClick={() => startCreate()}
              >
                <IconPlus size={14} />
                {canCreate ? (
                  <span>
                    Criar <strong className="tag-pop__new-name">“{clean}”</strong>
                  </span>
                ) : (
                  <span>Criar etiqueta</span>
                )}
              </button>
            </>
          ) : null}

          {screen.kind === 'create' || screen.kind === 'edit' ? (
            <form className="tag-pop__form" onSubmit={(event) => void (screen.kind === 'create' ? create(event) : saveEdit(event))}>
              {preview}
              <label className="tag-pop__label" htmlFor="tag-pop-name">
                Nome
              </label>
              <input
                id="tag-pop-name"
                className="input"
                autoFocus
                value={screen.name}
                maxLength={40}
                autoComplete="off"
                onChange={(event) => setScreen({ ...screen, name: event.target.value })}
              />
              <span className="tag-pop__label">Cor</span>
              <ColorChoice
                value={screen.color}
                label="Cor da etiqueta"
                onChange={(color) => setScreen({ ...screen, color })}
              />
              <div className="tag-pop__actions">
                {screen.kind === 'edit' ? (
                  <Button
                    small
                    variant="ghost"
                    className="tag-pop__danger"
                    onClick={() => {
                      setProblem(null);
                      setScreen({ kind: 'delete', tag: screen.tag });
                    }}
                  >
                    Excluir
                  </Button>
                ) : null}
                <Button small type="submit" variant="primary" loading={busy} className="ml-auto">
                  {screen.kind === 'create' ? 'Criar' : 'Salvar'}
                </Button>
              </div>
            </form>
          ) : null}

          {screen.kind === 'delete' ? (
            <div className="tag-pop__form">
              <p className="tag-pop__text">
                “{screen.tag.name}” sai de todas as tarefas e projetos do núcleo. Nenhuma tarefa nem projeto é apagado.
                Não dá para desfazer.
              </p>
              <div className="tag-pop__actions">
                <Button small onClick={() => setScreen({ kind: 'edit', tag: screen.tag, name: screen.tag.name, color: screen.tag.color })}>
                  Cancelar
                </Button>
                <Button small variant="danger" loading={busy} className="ml-auto" onClick={() => void remove()}>
                  Excluir etiqueta
                </Button>
              </div>
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
