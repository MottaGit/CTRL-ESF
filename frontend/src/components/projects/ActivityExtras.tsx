import { useCallback, useEffect, useRef, useState, type ChangeEvent, type FormEvent, type PointerEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError, assetUrl } from '../../api/client';
import { activitiesApi, filesApi } from '../../api/endpoints';
import { useToast } from '../../context/ToastContext';
import type { Activity, ActivityDetails, ChecklistItem, ProjectFile } from '../../types/api';
import { daysFromToday, formatDate, formatFileSize } from '../../utils/format';
import { emitTasksChanged } from '../../utils/taskEvents';
import { Avatar } from '../ui/Avatar';
import { Button } from '../ui/Button';
import { Select, TextInput } from '../ui/Field';
import { ConfirmDialog, LoadError, Loading } from '../ui/Feedback';
import {
  IconCalendar,
  IconChevronDown,
  IconChevronUp,
  IconClose,
  IconEdit,
  IconGrip,
  IconPaperclip,
  IconPlus,
  IconPromote,
  IconTrash,
  IconUpload
} from '../ui/Icons';
import { Menu, type MenuItem } from '../ui/Menu';
import { ActivityComments } from './ActivityComments';

interface ActivityExtrasProps {
  activity: Activity;
  /** Avisa que algo mudou (o card e a lista atualizam os contadores ao fechar). */
  onChanged: () => void;
  /** Abre ja nos comentarios (aviso de comentario ou mencao). */
  focusComments?: boolean;
  /** Quem pode cuidar de um passo do checklist (voluntarios ativos). */
  people?: Array<{ id: string; name: string }>;
  /** Tarefa arquivada: so leitura (restaurar antes de mudar). */
  readOnly?: boolean;
  /** Recebe os detalhes carregados (quem criou, se a pessoa segue). */
  onDetails?: (details: ActivityDetails) => void;
  /** Muda quando a tarefa mudou na janela: a linha do tempo recarrega, se estiver aberta. */
  refreshKey?: number;
}

/** Prazo do passo com texto (regra C5): "hoje", "amanhã", "atrasado", ou o dia. */
export function stepDue(dueDate: string, done: boolean) {
  const days = daysFromToday(dueDate);
  const text = days === 0 ? 'hoje' : days === 1 ? 'amanhã' : formatDate(dueDate).slice(0, 5);
  const tone = done ? '' : days < 0 ? ' checklist__due--late' : days <= 1 ? ' checklist__due--soon' : '';
  return { text: days < 0 && !done ? `${text} · atrasado` : text, tone };
}

/** Move o item da posicao `from` para `to` (sem mudar a lista original). */
function moved<T>(list: T[], from: number, to: number) {
  const next = [...list];
  const [item] = next.splice(from, 1);
  next.splice(to, 0, item);
  return next;
}

/**
 * Coluna de conteudo da janela da tarefa: checklist, anexos e a atividade (comentarios e, com "Mostrar detalhes", o
 * historico). Cada mudanca grava na hora, sem depender do "Salvar" do formulario.
 */
export function ActivityExtras({
  activity,
  onChanged: notifyParent,
  focusComments = false,
  people = [],
  readOnly = false,
  onDetails,
  refreshKey = 0
}: ActivityExtrasProps) {
  const { notify, notifyError } = useToast();
  const navigate = useNavigate();
  // Checklist e anexos tambem entram na linha do tempo: cada mudanca aqui a recarrega (se os detalhes estiverem a mostra).
  const [localVersion, setLocalVersion] = useState(0);
  function onChanged() {
    notifyParent();
    setLocalVersion((version) => version + 1);
  }
  const [details, setDetails] = useState<ActivityDetails | null>(null);
  const [newItem, setNewItem] = useState('');
  const [adding, setAdding] = useState(false);
  // Campo do item novo fechado ate a pessoa pedir (Trello): a secao vazia e so o titulo e "Adicionar item".
  const [addOpen, setAddOpen] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [removingFile, setRemovingFile] = useState<ProjectFile | null>(null);
  const [busy, setBusy] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);

  // Sem internet, o erro fica no lugar do checklist, com "Tentar de novo" (antes ficava "Carregando…" para sempre).
  const [loadError, setLoadError] = useState<string | null>(null);
  const onDetailsRef = useRef(onDetails);
  onDetailsRef.current = onDetails;
  const load = useCallback(async () => {
    setLoadError(null);
    try {
      const loaded = await activitiesApi.details(activity.id);
      setDetails(loaded);
      onDetailsRef.current?.(loaded);
    } catch (err) {
      setLoadError(err instanceof ApiError ? err.message : 'Não foi possível carregar o checklist, os anexos e os comentários.');
    }
  }, [activity.id]);

  useEffect(() => {
    void load();
  }, [load]);

  function fail(err: unknown, fallback: string) {
    notifyError(err instanceof ApiError ? err.message : fallback);
  }

  function setChecklist(checklist: ChecklistItem[]) {
    setDetails((current) => (current ? { ...current, checklist } : current));
  }

  async function addItem(event: FormEvent) {
    event.preventDefault();
    const text = newItem.trim();
    if (!text || !details) return;
    setAdding(true);
    try {
      const item = await activitiesApi.addChecklistItem(activity.id, text);
      setChecklist([...details.checklist, item]);
      setNewItem('');
      onChanged();
    } catch (err) {
      fail(err, 'Não foi possível incluir o item.');
    } finally {
      setAdding(false);
    }
  }

  async function toggleItem(id: string, done: boolean) {
    if (!details) return;
    // Marca na hora; se a API recusar, volta.
    const before = details.checklist;
    setChecklist(details.checklist.map((item) => (item.id === id ? { ...item, done } : item)));
    try {
      await activitiesApi.updateChecklistItem(id, { done });
      onChanged();
    } catch (err) {
      setChecklist(before);
      fail(err, 'Não foi possível atualizar o item.');
    }
  }

  // Remover item: some na hora e, no lugar dele, "Item removido · Desfazer" por alguns segundos. So entao (ou ao
  // remover outro, ou ao fechar a janela) a remocao vai para a API: o x fica ao lado da caixinha e e facil errar.
  const [removed, setRemoved] = useState<{ item: ChecklistItem; index: number } | null>(null);
  const pendingRemoval = useRef<ChecklistItem | null>(null);
  const removalTimer = useRef<number | null>(null);
  // As funcoes do pai mudam a cada render: a remocao pendente usa sempre as mais recentes, sem ser disparada antes.
  const latest = useRef({ onChanged, notifyError, load });
  latest.current = { onChanged, notifyError, load };

  const flushRemoval = useCallback(() => {
    if (removalTimer.current) window.clearTimeout(removalTimer.current);
    removalTimer.current = null;
    const item = pendingRemoval.current;
    pendingRemoval.current = null;
    setRemoved(null);
    if (!item) return;
    activitiesApi
      .removeChecklistItem(item.id)
      .then(() => latest.current.onChanged())
      .catch((err) => {
        latest.current.notifyError(err instanceof ApiError ? err.message : 'Não foi possível remover o item.');
        void latest.current.load();
      });
  }, []);

  // Fechar a janela com uma remocao esperando: confirma a remocao.
  useEffect(() => () => flushRemoval(), [flushRemoval]);

  function removeItem(item: ChecklistItem, index: number) {
    if (!details) return;
    flushRemoval();
    setChecklist(details.checklist.filter((current) => current.id !== item.id));
    pendingRemoval.current = item;
    setRemoved({ item, index });
    removalTimer.current = window.setTimeout(flushRemoval, 8000);
  }

  function undoRemoval() {
    if (removalTimer.current) window.clearTimeout(removalTimer.current);
    removalTimer.current = null;
    pendingRemoval.current = null;
    const back = removed;
    setRemoved(null);
    if (!back || !details) return;
    const checklist = [...details.checklist];
    checklist.splice(back.index, 0, back.item);
    setChecklist(checklist);
  }

  // Corrigir o texto de um item.
  const [editingItem, setEditingItem] = useState<string | null>(null);
  const [editText, setEditText] = useState('');

  async function saveItemText(item: ChecklistItem) {
    const text = editText.trim();
    setEditingItem(null);
    if (!details || !text || text === item.text) return;
    const before = details.checklist;
    setChecklist(details.checklist.map((current) => (current.id === item.id ? { ...current, text } : current)));
    try {
      await activitiesApi.updateChecklistItem(item.id, { text });
    } catch (err) {
      setChecklist(before);
      fail(err, 'Não foi possível alterar o item.');
    }
  }

  // Quem cuida do passo e o prazo: abre logo abaixo do item.
  const [planning, setPlanning] = useState<{ id: string; person: string; due: string } | null>(null);
  const [planBusy, setPlanBusy] = useState(false);

  function openPlan(item: ChecklistItem) {
    setEditingItem(null);
    setPlanning({ id: item.id, person: item.assignedVolunteerId ?? '', due: item.dueDate?.slice(0, 10) ?? '' });
  }

  async function savePlan(event: FormEvent) {
    event.preventDefault();
    if (!planning || !details) return;
    setPlanBusy(true);
    try {
      const saved = await activitiesApi.planChecklistItem(planning.id, {
        assignedVolunteerId: planning.person || null,
        dueDate: planning.due || null
      });
      setChecklist(details.checklist.map((item) => (item.id === saved.id ? saved : item)));
      setPlanning(null);
      onChanged();
    } catch (err) {
      fail(err, 'Não foi possível salvar o responsável e o prazo do item.');
    } finally {
      setPlanBusy(false);
    }
  }

  // Nova ordem: muda na hora e vai para a API; se ela recusar, volta.
  async function reorder(next: ChecklistItem[]) {
    if (!details) return;
    const before = details.checklist;
    setChecklist(next);
    try {
      await activitiesApi.reorderChecklist(activity.id, next.map((item) => item.id));
      onChanged();
    } catch (err) {
      setChecklist(before);
      fail(err, 'Não foi possível mudar a ordem do checklist.');
    }
  }

  // Arrastar pela alca (mouse ou dedo): a lista mostra a nova ordem enquanto arrasta e grava ao soltar.
  const listRef = useRef<HTMLUListElement>(null);
  const [drag, setDrag] = useState<{ id: string; from: number; over: number } | null>(null);

  function startDrag(event: PointerEvent<HTMLButtonElement>, index: number, id: string) {
    if (event.button !== 0) return;
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    setDrag({ id, from: index, over: index });
  }

  function moveDrag(event: PointerEvent<HTMLButtonElement>) {
    if (!drag || !listRef.current) return;
    const rows = Array.from(listRef.current.querySelectorAll<HTMLElement>('[data-step]'));
    let over = rows.length - 1;
    for (let index = 0; index < rows.length; index++) {
      const box = rows[index].getBoundingClientRect();
      if (event.clientY < box.top + box.height / 2) {
        over = index;
        break;
      }
    }
    if (over !== drag.over) setDrag({ ...drag, over });
  }

  function endDrag() {
    if (!drag || !details) return;
    const { from, over } = drag;
    setDrag(null);
    if (from !== over) void reorder(moved(details.checklist, from, over));
  }

  // "Virar tarefa": o passo sai do checklist e vira uma tarefa no mesmo projeto ou setor.
  async function convert(item: ChecklistItem) {
    if (!details) return;
    try {
      const created = await activitiesApi.convertChecklistItem(item.id);
      setChecklist(details.checklist.filter((current) => current.id !== item.id));
      onChanged();
      emitTasksChanged();
      notify(`"${created.title}" virou tarefa`, {
        label: 'Abrir',
        onClick: () => navigate(`/tarefas?tarefa=${created.id}`)
      });
    } catch (err) {
      fail(err, 'Não foi possível transformar o item em tarefa.');
    }
  }

  async function upload(event: ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.target.files ?? []);
    event.target.value = '';
    if (files.length === 0) return;
    setUploading(true);
    try {
      const sent: ProjectFile[] = [];
      for (const file of files) sent.push(await filesApi.uploadToActivity(activity.id, file));
      setDetails((current) => (current ? { ...current, attachments: [...current.attachments, ...sent] } : current));
      onChanged();
    } catch (err) {
      fail(err, 'Não foi possível anexar o arquivo.');
      void load();
    } finally {
      setUploading(false);
    }
  }

  async function removeFile() {
    if (!removingFile || !details) return;
    setBusy(true);
    try {
      await filesApi.remove(removingFile.id);
      setDetails({ ...details, attachments: details.attachments.filter((file) => file.id !== removingFile.id) });
      setRemovingFile(null);
      onChanged();
    } catch (err) {
      fail(err, 'Não foi possível remover o anexo.');
    } finally {
      setBusy(false);
    }
  }

  if (!details) {
    return loadError ? <LoadError message={loadError} onRetry={() => void load()} /> : <Loading label="Carregando…" />;
  }

  const total = details.checklist.length;
  const done = details.checklist.filter((item) => item.done).length;
  const shown = drag ? moved(details.checklist, drag.from, drag.over) : details.checklist;
  const sortedPeople = [...people].sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'));

  function itemMenu(item: ChecklistItem, index: number): MenuItem[] {
    const last = details ? details.checklist.length - 1 : 0;
    return [
      { label: 'Responsável e prazo', icon: <IconCalendar size={15} />, onSelect: () => openPlan(item) },
      {
        label: 'Editar texto',
        icon: <IconEdit size={15} />,
        onSelect: () => {
          setPlanning(null);
          setEditText(item.text);
          setEditingItem(item.id);
        }
      },
      ...(index > 0 && details
        ? [{ label: 'Mover para cima', icon: <IconChevronUp size={15} />, onSelect: () => void reorder(moved(details.checklist, index, index - 1)) }]
        : []),
      ...(index < last && details
        ? [{ label: 'Mover para baixo', icon: <IconChevronDown size={15} />, onSelect: () => void reorder(moved(details.checklist, index, index + 1)) }]
        : []),
      { label: 'Virar tarefa', icon: <IconPromote size={15} />, onSelect: () => void convert(item) },
      { label: 'Remover item', icon: <IconTrash size={15} />, danger: true, onSelect: () => removeItem(item, index) }
    ];
  }

  return (
    <div className="extras">
      <section className="extras__section">
        <div className="extras__head">
          <h3>Checklist</h3>
          {total > 0 ? <span className="extras__count num">{done}/{total}</span> : null}
        </div>
        {total > 0 ? (
          <div className="extras__progress" aria-hidden="true">
            <span style={{ width: `${Math.round((done / total) * 100)}%` }} />
          </div>
        ) : null}
        <ul className="checklist" ref={listRef}>
          {shown.map((item, index) => {
            const due = item.dueDate ? stepDue(item.dueDate, item.done) : null;
            const dragging = drag?.id === item.id;
            return (
              <li key={item.id} data-step className={`checklist__row${dragging ? ' checklist__row--dragging' : ''}`}>
                <div className={`checklist__item${item.done ? ' checklist__item--done' : ''}`}>
                  {readOnly ? null : (
                    <button
                      type="button"
                      className="checklist__grip"
                      aria-label={`Arrastar "${item.text}" para mudar a ordem`}
                      title="Arrastar para mudar a ordem"
                      onPointerDown={(event) => startDrag(event, index, item.id)}
                      onPointerMove={moveDrag}
                      onPointerUp={endDrag}
                      onPointerCancel={() => setDrag(null)}
                    >
                      <IconGrip size={14} />
                    </button>
                  )}
                  {editingItem === item.id ? (
                    <form
                      className="checklist__edit"
                      onSubmit={(event) => {
                        event.preventDefault();
                        void saveItemText(item);
                      }}
                    >
                      <TextInput
                        autoFocus
                        value={editText}
                        maxLength={300}
                        aria-label="Texto do item"
                        onChange={(event) => setEditText(event.target.value)}
                        onBlur={() => void saveItemText(item)}
                        onKeyDown={(event) => {
                          if (event.key === 'Escape') {
                            event.preventDefault();
                            event.stopPropagation();
                            setEditingItem(null);
                          }
                        }}
                      />
                    </form>
                  ) : (
                    <>
                      <label>
                        <input
                          type="checkbox"
                          checked={item.done}
                          disabled={readOnly}
                          onChange={(event) => void toggleItem(item.id, event.target.checked)}
                        />
                        <span>{item.text}</span>
                      </label>
                      {item.assignedVolunteerName || due ? (
                        <button
                          type="button"
                          className="checklist__plan"
                          disabled={readOnly}
                          title="Responsável e prazo do item"
                          onClick={() => openPlan(item)}
                        >
                          {item.assignedVolunteerName ? (
                            <span className="checklist__who">
                              <Avatar name={item.assignedVolunteerName} size={18} />
                              {item.assignedVolunteerName.split(' ')[0]}
                            </span>
                          ) : null}
                          {due ? <span className={`checklist__due${due.tone}`}>{due.text}</span> : null}
                        </button>
                      ) : null}
                      {readOnly ? null : <Menu items={itemMenu(item, index)} label={`Ações do item "${item.text}"`} />}
                    </>
                  )}
                </div>
                {planning?.id === item.id ? (
                  <form className="checklist__planner" onSubmit={(event) => void savePlan(event)}>
                    <Select
                      aria-label="Quem cuida do item"
                      value={planning.person}
                      onChange={(event) => setPlanning({ ...planning, person: event.target.value })}
                    >
                      <option value="">Sem responsável</option>
                      {item.assignedVolunteerId && !sortedPeople.some((person) => person.id === item.assignedVolunteerId) ? (
                        <option value={item.assignedVolunteerId}>{item.assignedVolunteerName ?? 'Responsável atual'}</option>
                      ) : null}
                      {sortedPeople.map((person) => (
                        <option key={person.id} value={person.id}>
                          {person.name}
                        </option>
                      ))}
                    </Select>
                    <TextInput
                      type="date"
                      aria-label="Prazo do item"
                      value={planning.due}
                      onChange={(event) => setPlanning({ ...planning, due: event.target.value })}
                    />
                    <div className="checklist__planner-actions">
                      <Button small variant="ghost" onClick={() => setPlanning(null)}>
                        Cancelar
                      </Button>
                      <Button small type="submit" variant="primary" loading={planBusy}>
                        Salvar
                      </Button>
                    </div>
                  </form>
                ) : null}
              </li>
            );
          })}
          {removed ? (
            <li className="checklist__removed" role="status">
              <span>Item removido: "{removed.item.text}"</span>
              <button type="button" className="link-button" onClick={undoRemoval}>
                Desfazer
              </button>
            </li>
          ) : null}
        </ul>
        {readOnly ? null : addOpen ? (
          <form className="checklist__add" onSubmit={addItem}>
            <TextInput
              autoFocus
              value={newItem}
              maxLength={300}
              placeholder="O que precisa ser feito"
              aria-label="Novo item do checklist"
              onChange={(event) => setNewItem(event.target.value)}
              onKeyDown={(event) => {
                // Esc fecha so o campo, nao a janela.
                if (event.key === 'Escape') {
                  event.preventDefault();
                  event.stopPropagation();
                  setNewItem('');
                  setAddOpen(false);
                }
              }}
            />
            <div className="checklist__add-actions">
              <Button type="submit" small variant="primary" loading={adding}>
                Adicionar
              </Button>
              <Button
                small
                variant="ghost"
                onClick={() => {
                  setNewItem('');
                  setAddOpen(false);
                }}
              >
                Cancelar
              </Button>
            </div>
          </form>
        ) : (
          <button type="button" className="extras__add" onClick={() => setAddOpen(true)}>
            <IconPlus size={14} />
            Adicionar item
          </button>
        )}
      </section>

      <section className="extras__section">
        <div className="extras__head">
          <h3>Anexos</h3>
          {details.attachments.length > 0 ? (
            <span className="extras__count num">{details.attachments.length}</span>
          ) : null}
          {readOnly ? null : (
            <>
              <input ref={fileInput} type="file" multiple hidden onChange={(event) => void upload(event)} />
              <Button
                small
                variant="ghost"
                className="ml-auto"
                icon={<IconUpload size={14} />}
                loading={uploading}
                onClick={() => fileInput.current?.click()}
              >
                Anexar
              </Button>
            </>
          )}
        </div>
        {details.attachments.length > 0 ? (
          <ul className="attachments">
            {details.attachments.map((file) => (
              <li key={file.id}>
                <a href={assetUrl(file.url)} target="_blank" rel="noreferrer" className="attachments__link">
                  {file.isImage ? (
                    <img src={assetUrl(file.thumbnailUrl ?? file.url)} alt="" className="attachments__thumb" />
                  ) : (
                    <span className="attachments__icon">
                      <IconPaperclip size={15} />
                    </span>
                  )}
                  <span className="attachments__name">{file.fileName}</span>
                </a>
                <span className="attachments__size">{formatFileSize(file.sizeBytes)}</span>
                {readOnly ? null : (
                  <button
                    type="button"
                    className="extras__remove"
                    aria-label={`Remover o anexo ${file.fileName}`}
                    title="Remover anexo"
                    onClick={() => setRemovingFile(file)}
                  >
                    <IconClose size={14} />
                  </button>
                )}
              </li>
            ))}
          </ul>
        ) : null}
        {details.attachments.length === 0 ? (
          <p className="extras__empty">Nenhum arquivo anexado.</p>
        ) : activity.projectId ? (
          <p className="field__hint extras__hint">Os anexos também aparecem na aba Arquivos do projeto.</p>
        ) : null}
      </section>

      <ActivityComments
        activityId={activity.id}
        activityTitle={activity.title}
        initial={details.comments}
        onChanged={notifyParent}
        focus={focusComments}
        teamLabel={activity.projectId ? 'equipe' : 'setor'}
        readOnly={readOnly}
        refreshKey={refreshKey + localVersion}
      />

      {removingFile ? (
        <ConfirmDialog
          title="Remover anexo"
          message={`"${removingFile.fileName}" será apagado da tarefa${activity.projectId ? ' e da aba Arquivos do projeto' : ''}.`}
          confirmLabel="Remover"
          destructive
          busy={busy}
          onCancel={() => setRemovingFile(null)}
          onConfirm={() => void removeFile()}
        />
      ) : null}
    </div>
  );
}
