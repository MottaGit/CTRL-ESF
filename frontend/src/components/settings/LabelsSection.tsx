import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import { sectorsApi, tagsApi } from '../../api/endpoints';
import { useToast } from '../../context/ToastContext';
import type { SaveLabelPayload } from '../../types/api';
import { byLabelName, nextLabelColor, sectorList, tagList, useSectors, useTags } from '../../utils/labels';
import { SectorName } from '../tasks/SectorTag';
import { Button } from '../ui/Button';
import { Field, TextInput } from '../ui/Field';
import { Alert, ConfirmDialog, EmptyState, LoadError, Loading } from '../ui/Feedback';
import { IconEdit, IconPlus, IconTrash } from '../ui/Icons';
import { ColorChoice, LabelChip } from '../ui/LabelChip';
import { Menu } from '../ui/Menu';
import { Modal } from '../ui/Modal';

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`;

/** Item da lista, igual para etiqueta e setor: nome, cor e onde e usado. */
interface LabelItem {
  id: string;
  name: string;
  color: string;
  usage: string;
  /** Quantas coisas perdem o item ao excluir (0: some sem levar nada). */
  inUse: number;
}

const kinds = {
  tags: {
    title: 'Etiquetas',
    one: 'etiqueta',
    newLabel: 'Nova etiqueta',
    api: tagsApi,
    list: tagList,
    empty: 'Nenhuma etiqueta ainda',
    emptyText: 'Crie aqui ou direto numa tarefa ou projeto, digitando no campo Etiquetas.',
    loadError: 'Não foi possível carregar as etiquetas.'
  },
  sectors: {
    title: 'Setores',
    one: 'setor',
    newLabel: 'Novo setor',
    api: sectorsApi,
    list: sectorList,
    empty: 'Nenhum setor ainda',
    emptyText: 'Os setores são as equipes do núcleo (Comunicação, Pessoas…) que cuidam das tarefas sem projeto.',
    loadError: 'Não foi possível carregar os setores.'
  }
} as const;

type Kind = keyof typeof kinds;

function useItems(kind: Kind): LabelItem[] {
  // A secao e montada com key={kind} (SettingsPage): cada montagem chama sempre o mesmo gancho.
  if (kind === 'tags') {
    return useTags().map((tag) => ({
      id: tag.id,
      name: tag.name,
      color: tag.color,
      usage:
        [tag.activitiesCount > 0 ? plural(tag.activitiesCount, 'tarefa', 'tarefas') : null,
          tag.projectsCount > 0 ? plural(tag.projectsCount, 'projeto', 'projetos') : null]
          .filter(Boolean)
          .join(' · ') || 'sem uso',
      inUse: tag.activitiesCount + tag.projectsCount
    }));
  }
  return useSectors().map((sector) => ({
    id: sector.id,
    name: sector.name,
    color: sector.color,
    usage:
      [sector.volunteersCount > 0 ? plural(sector.volunteersCount, 'voluntário', 'voluntários') : null,
        sector.activitiesCount > 0 ? plural(sector.activitiesCount, 'tarefa', 'tarefas') : null]
        .filter(Boolean)
        .join(' · ') || 'sem uso',
    inUse: sector.volunteersCount + sector.activitiesCount
  }));
}

/**
 * Configuracoes › Etiquetas e › Setores (coordenacao): a lista do nucleo com nome, cor e uso; criar, renomear, trocar
 * a cor e excluir. Etiqueta tambem se cria no proprio campo da tarefa e do projeto; setor, so aqui.
 */
export function LabelsSection({ kind }: { kind: Kind }) {
  const config = kinds[kind];
  const { notify, notifyError } = useToast();
  const items = [...useItems(kind)].sort(byLabelName);
  const [state, setState] = useState<'loading' | 'ready' | 'error'>('loading');
  const [editing, setEditing] = useState<LabelItem | 'new' | null>(null);
  const [removing, setRemoving] = useState<LabelItem | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    setState('loading');
    config.list
      .refresh()
      .then(() => setState('ready'))
      .catch(() => setState('error'));
  }, [config]);

  useEffect(() => {
    load();
  }, [load]);

  async function remove() {
    if (!removing) return;
    setBusy(true);
    try {
      await config.api.remove(removing.id);
      config.list.remove(removing.id);
      notify(kind === 'tags' ? 'Etiqueta excluída' : 'Setor excluído');
      setRemoving(null);
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : `Não foi possível excluir o ${config.one}.`);
    } finally {
      setBusy(false);
    }
  }

  function removeMessage(item: LabelItem) {
    if (item.inUse === 0) return `"${item.name}" sai da lista do núcleo. Não dá para desfazer.`;
    return kind === 'tags'
      ? `"${item.name}" sai de ${item.usage.replace(' · ', ' e de ')}. As tarefas e os projetos continuam. Não dá para desfazer.`
      : `"${item.name}" sai da lista, e quem está nele fica sem setor (${item.usage.replace(' · ', ', ')}). Não dá para desfazer.`;
  }

  if (state === 'error' && items.length === 0) return <LoadError message={config.loadError} onRetry={load} />;

  return (
    <section className="panel">
      <div className="panel__head">
        <h2>{config.title}</h2>
        <div className="panel__actions">
          <Button small icon={<IconPlus size={14} />} onClick={() => setEditing('new')}>
            {config.newLabel}
          </Button>
        </div>
      </div>

      {state === 'loading' && items.length === 0 ? (
        <Loading />
      ) : items.length === 0 ? (
        <EmptyState title={config.empty} description={config.emptyText} />
      ) : (
        <div className="table-wrap">
          <table className="table table--cards">
            <thead>
              <tr>
                <th>Nome</th>
                <th>Uso</th>
                <th className="right">
                  <span className="sr-only">Ações</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.id}>
                  <td className="cell--main">
                    {kind === 'tags' ? (
                      <LabelChip name={item.name} color={item.color} />
                    ) : (
                      <SectorName sector={{ id: item.id, name: item.name, color: item.color }} />
                    )}
                  </td>
                  <td className="table__secondary">{item.usage}</td>
                  <td className="cell--actions">
                    <div className="row-actions">
                      <Menu
                        label={`Ações de ${item.name}`}
                        items={[
                          { label: 'Editar', icon: <IconEdit size={14} />, onSelect: () => setEditing(item) },
                          { label: 'Excluir', icon: <IconTrash size={14} />, danger: true, onSelect: () => setRemoving(item) }
                        ]}
                      />
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {editing ? (
        <LabelFormModal
          kind={kind}
          item={editing === 'new' ? null : editing}
          suggestedColor={nextLabelColor(items)}
          onClose={() => setEditing(null)}
          onSaved={(isNew) => {
            setEditing(null);
            notify(kind === 'tags' ? (isNew ? 'Etiqueta criada' : 'Etiqueta salva') : isNew ? 'Setor criado' : 'Setor salvo');
            // As contagens vem do servidor: a lista toda volta atualizada (e as outras telas abertas com ela).
            config.list.refresh().catch(() => undefined);
          }}
        />
      ) : null}

      {removing ? (
        <ConfirmDialog
          title={kind === 'tags' ? 'Excluir etiqueta' : 'Excluir setor'}
          message={removeMessage(removing)}
          confirmLabel={kind === 'tags' ? 'Excluir etiqueta' : 'Excluir setor'}
          destructive
          busy={busy}
          onCancel={() => setRemoving(null)}
          onConfirm={() => void remove()}
        />
      ) : null}
    </section>
  );
}

function LabelFormModal({
  kind,
  item,
  suggestedColor,
  onClose,
  onSaved
}: {
  kind: Kind;
  item: LabelItem | null;
  suggestedColor: string;
  onClose: () => void;
  onSaved: (isNew: boolean) => void;
}) {
  const config = kinds[kind];
  const [name, setName] = useState(item?.name ?? '');
  const [color, setColor] = useState(item?.color ?? suggestedColor);
  const [nameError, setNameError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const title = item ? `Editar ${config.one}` : config.newLabel;

  async function submit(event: FormEvent) {
    event.preventDefault();
    const clean = name.trim().replace(/\s+/g, ' ');
    if (!clean) {
      setNameError(`Informe o nome do ${config.one}.`);
      return;
    }
    const payload: SaveLabelPayload = { name: clean, color };
    setSaving(true);
    setFormError(null);
    try {
      if (item) await config.api.update(item.id, payload);
      else await config.api.create(payload);
      onSaved(!item);
    } catch (err) {
      setFormError(err instanceof ApiError ? err.message : `Não foi possível salvar o ${config.one}.`);
    } finally {
      setSaving(false);
    }
  }

  return (
    <Modal
      guardChanges
      title={title}
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={saving} onClick={(event) => void submit(event)}>
            {item ? 'Salvar' : kind === 'tags' ? 'Criar etiqueta' : 'Criar setor'}
          </Button>
        </>
      }
    >
      <form onSubmit={submit} className="stack">
        {formError ? <Alert kind="error">{formError}</Alert> : null}
        <Field label="Nome" htmlFor="label-name" required error={nameError ?? undefined}>
          <TextInput
            id="label-name"
            autoFocus
            maxLength={40}
            value={name}
            invalid={Boolean(nameError)}
            placeholder={kind === 'tags' ? 'Ex.: Mutirão' : 'Ex.: Comunicação'}
            onChange={(event) => {
              setName(event.target.value);
              setNameError(null);
            }}
          />
        </Field>
        <Field label="Cor">
          <ColorChoice value={color} onChange={setColor} />
        </Field>
        <div>
          {kind === 'tags' ? (
            <LabelChip name={name.trim() || 'Etiqueta'} color={color} />
          ) : (
            <SectorName sector={{ id: 'preview', name: name.trim() || 'Setor', color }} />
          )}
        </div>
        <button type="submit" hidden aria-hidden="true" />
      </form>
    </Modal>
  );
}
