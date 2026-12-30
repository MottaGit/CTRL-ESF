import { useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { Button } from './Button';
import { IconCheck, IconClose } from './Icons';

interface InlineTextProps {
  value: string;
  /** Nome do campo, para o leitor de tela e o title ("Editar título"). */
  label: string;
  /** Grava o valor novo; devolve uma mensagem de erro (fica aberto) ou nada (fecha). */
  onSave: (value: string) => Promise<string | null | void>;
  /** Texto longo: abre uma caixa de varias linhas, que nao fecha ao clicar fora. */
  multiline?: boolean;
  /** Mostrado quando o valor esta vazio (ex.: "Adicionar descrição"). */
  placeholder?: string;
  /** Como o valor aparece na leitura (ex.: com links). */
  display?: ReactNode;
  className?: string;
  disabled?: boolean;
}

/**
 * Edicao no lugar (regra FO11): o valor aparece como texto; um clique troca pelo campo, com a mesma letra.
 * Enter grava (no texto longo, Ctrl+Enter) e Esc cancela; os botoes de gravar e cancelar ficam a mostra.
 */
export function InlineText({
  value,
  label,
  onSave,
  multiline = false,
  placeholder,
  display,
  className,
  disabled = false
}: InlineTextProps) {
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(value);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const fieldRef = useRef<HTMLInputElement & HTMLTextAreaElement>(null);

  useEffect(() => {
    if (!editing) setDraft(value);
  }, [value, editing]);

  useEffect(() => {
    if (!editing) return;
    const field = fieldRef.current;
    field?.focus();
    field?.setSelectionRange(field.value.length, field.value.length);
  }, [editing]);

  function cancel() {
    setDraft(value);
    setError(null);
    setEditing(false);
  }

  async function save() {
    if (draft.trim() === value.trim()) {
      cancel();
      return;
    }
    setSaving(true);
    try {
      const problem = await onSave(draft);
      if (problem) setError(problem);
      else {
        setError(null);
        setEditing(false);
      }
    } finally {
      setSaving(false);
    }
  }

  function handleKey(event: KeyboardEvent) {
    if (event.key === 'Escape') {
      // So fecha a edicao, nao a janela.
      event.stopPropagation();
      event.nativeEvent.stopImmediatePropagation();
      cancel();
    } else if (event.key === 'Enter' && (!multiline || event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      void save();
    }
  }

  if (!editing) {
    const empty = value.trim() === '';
    return (
      <button
        type="button"
        className={`inline-edit${empty ? ' inline-edit--empty' : ''}${className ? ` ${className}` : ''}`}
        title={disabled ? undefined : `Editar ${label.toLowerCase()}`}
        aria-label={empty ? placeholder ?? label : `${label}: ${value}. Editar`}
        disabled={disabled}
        onClick={() => setEditing(true)}
      >
        {empty ? placeholder : (display ?? value)}
      </button>
    );
  }

  return (
    <div className={`inline-edit__form${className ? ` ${className}` : ''}`}>
      {multiline ? (
        <textarea
          ref={fieldRef}
          className={`textarea inline-edit__field${error ? ' textarea--invalid' : ''}`}
          aria-invalid={Boolean(error)}
          aria-label={label}
          value={draft}
          rows={4}
          onChange={(event) => {
            setDraft(event.target.value);
            setError(null);
          }}
          onKeyDown={handleKey}
        />
      ) : (
        <input
          ref={fieldRef}
          className={`input inline-edit__field${error ? ' input--invalid' : ''}`}
          aria-invalid={Boolean(error)}
          aria-label={label}
          value={draft}
          onChange={(event) => {
            setDraft(event.target.value);
            setError(null);
          }}
          onKeyDown={handleKey}
        />
      )}
      {error ? <span className="field__error" role="alert">{error}</span> : null}
      <div className="inline-edit__actions">
        <Button small variant="primary" icon={<IconCheck size={14} />} loading={saving} onClick={() => void save()}>
          Salvar
        </Button>
        <Button small variant="ghost" icon={<IconClose size={14} />} onClick={cancel}>
          Cancelar
        </Button>
      </div>
    </div>
  );
}
