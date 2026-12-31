import { useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import { aiKeysApi } from '../../api/endpoints';
import { useToast } from '../../context/ToastContext';
import type { AiKey, AiKeyScope, CreatedAiKey } from '../../types/api';
import { formatDate, formatDateTime } from '../../utils/format';
import { NeutralBadge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Field, TextInput } from '../ui/Field';
import { Alert, ConfirmDialog, EmptyState } from '../ui/Feedback';
import { IconTrash } from '../ui/Icons';
import { Modal } from '../ui/Modal';

// Pecas das conexoes de IA, usadas em Conectar uma IA (as da pessoa) e em Assistente (as dele).

const scopeLabel: Record<AiKeyScope, string> = {
  Leitura: 'Só consultar',
  LeituraEscrita: 'Consultar e gravar'
};

/** O que cada permissao deixa a IA fazer (na tela Autorizar e ao criar a chave). O assistente nao tem avisos nem horas. */
export function scopeHints(asAssistant: boolean): Record<AiKeyScope, string> {
  return {
    Leitura: `Projetos, tarefas, andamento, indicadores, horas${asAssistant ? ' e' : ','} voluntários (nome e setor)${asAssistant ? '' : ' e seus avisos'}.`,
    LeituraEscrita: `Também criar, atualizar e arquivar tarefas, comentar, registrar andamento${asAssistant ? '' : ', lançar horas'} e atualizar indicadores. Nunca excluir.`
  };
}

function keyStatus(key: AiKey) {
  // Conexao pelo login: a validade anda sozinha enquanto o aplicativo usa.
  if (key.kind === 'OAuth' && key.isActive) return 'Conectada';
  if (key.revokedAt) return `Revogada em ${formatDate(key.revokedAt)}`;
  if (!key.isActive) return `Venceu em ${formatDate(key.expiresAt)}`;
  return `Vale até ${formatDate(key.expiresAt)}`;
}

export function KeysTable({
  keys,
  showOwner,
  emptyTitle,
  onRevoke
}: {
  keys: AiKey[];
  showOwner?: boolean;
  emptyTitle: string;
  onRevoke: (key: AiKey) => void;
}) {
  if (keys.length === 0) return <EmptyState title={emptyTitle} />;
  return (
    <div className="table-wrap">
      <table className="table table--cards">
        <thead>
          <tr>
            <th>Conexão</th>
            {showOwner ? <th>Pessoa</th> : null}
            <th>Permissão</th>
            <th>Último uso</th>
            <th>Situação</th>
            <th className="right">
              <span className="sr-only">Ações</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {keys.map((key) => (
            <tr key={key.id}>
              <td className="cell--main">
                <div className="table__primary">{key.name}</div>
                <div className="table__secondary">
                  {key.kind === 'OAuth' ? (
                    <>conectada pelo login em {formatDate(key.createdAt)}</>
                  ) : (
                    <>
                      chave <code>{key.prefix}…</code> · criada em {formatDate(key.createdAt)}
                    </>
                  )}
                  {key.connectedByName ? <> por {key.connectedByName}</> : null}
                </div>
              </td>
              {showOwner ? <td data-label="Pessoa">{key.userName}</td> : null}
              <td data-label="Permissão">{scopeLabel[key.scope]}</td>
              <td data-label="Último uso">{key.lastUsedAt ? formatDateTime(key.lastUsedAt) : 'Nunca usada'}</td>
              <td data-label="Situação">
                <NeutralBadge>{keyStatus(key)}</NeutralBadge>
              </td>
              <td className="cell--actions">
                {key.isActive ? (
                  <div className="row-actions">
                    <Button
                      small
                      variant="ghost"
                      icon={<IconTrash size={15} />}
                      title={key.kind === 'OAuth' ? 'Desconectar' : 'Revogar'}
                      aria-label={`${key.kind === 'OAuth' ? 'Desconectar' : 'Revogar a chave'} ${key.name}`}
                      onClick={() => onRevoke(key)}
                    />
                  </div>
                ) : null}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** asAssistant: a chave e do assistente do nucleo, e nao de quem cria. */
export function CreateKeyModal({
  lifetimeDays,
  asAssistant = false,
  onClose,
  onCreated
}: {
  lifetimeDays: number;
  asAssistant?: boolean;
  onClose: () => void;
  onCreated: (created: CreatedAiKey) => void;
}) {
  const hints = scopeHints(asAssistant);
  const [name, setName] = useState('');
  const [scope, setScope] = useState<AiKeyScope>(asAssistant ? 'LeituraEscrita' : 'Leitura');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      onCreated(await aiKeysApi.create({ name: name.trim(), scope, asAssistant }));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível criar a chave.');
      setSaving(false);
    }
  }

  return (
    <Modal
      guardChanges
      title={asAssistant ? 'Criar chave para o assistente' : 'Criar chave para IA'}
      subtitle={`Vale por ${lifetimeDays} dias.`}
      size="narrow"
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={saving} disabled={name.trim().length < 2} onClick={(event) => void handleSubmit(event)}>
            Criar chave
          </Button>
        </>
      }
    >
      <form className="stack stack--tight" onSubmit={(event) => void handleSubmit(event)}>
        {error ? <Alert kind="error">{error}</Alert> : null}
        <Field label="Nome" htmlFor="ai-key-name" required hint={'Para você reconhecer depois, por exemplo "Claude do notebook".'}>
          <TextInput id="ai-key-name" value={name} maxLength={80} onChange={(event) => setName(event.target.value)} autoFocus />
        </Field>
        <fieldset className="ai-scope">
          <legend>O que a IA pode fazer</legend>
          <label className="checkbox ai-scope__option">
            <input type="radio" name="ai-scope" checked={scope === 'Leitura'} onChange={() => setScope('Leitura')} />
            <span>
              <strong>Só consultar</strong>
              <span className="text-muted">{hints.Leitura}</span>
            </span>
          </label>
          <label className="checkbox ai-scope__option">
            <input type="radio" name="ai-scope" checked={scope === 'LeituraEscrita'} onChange={() => setScope('LeituraEscrita')} />
            <span>
              <strong>Consultar e gravar</strong>
              <span className="text-muted">{hints.LeituraEscrita}</span>
            </span>
          </label>
        </fieldset>
      </form>
    </Modal>
  );
}

export function CreatedKeyModal({ created, mcpUrl, onClose }: { created: CreatedAiKey; mcpUrl: string; onClose: () => void }) {
  const { notify, notifyError } = useToast();
  const claudeCode = `claude mcp add --transport http esf ${mcpUrl} --header "Authorization: Bearer ${created.token}"`;

  async function copy(text: string, what: string) {
    try {
      await navigator.clipboard.writeText(text);
      notify(`${what} copiad${what === 'Chave' ? 'a' : 'o'}.`);
    } catch {
      notifyError('Não foi possível copiar. Selecione o texto e copie à mão.');
    }
  }

  return (
    <Modal
      title="Chave criada"
      subtitle={`${created.key.name} · ${scopeLabel[created.key.scope]}`}
      onClose={onClose}
      footer={
        <Button variant="primary" onClick={onClose}>
          Pronto
        </Button>
      }
    >
      <div className="stack stack--tight">
        <Alert kind="warning">Copie a chave agora: ela não aparece de novo. Se perder, revogue e crie outra.</Alert>
        <div>
          <strong>Chave</strong>
          <div className="drive-email">
            <code>{created.token}</code>
            <button type="button" className="btn btn--sm btn--ghost" onClick={() => void copy(created.token, 'Chave')}>
              Copiar
            </button>
          </div>
        </div>
        <div>
          <strong>Endereço do servidor (MCP)</strong>
          <div className="drive-email">
            <code>{mcpUrl}</code>
            <button type="button" className="btn btn--sm btn--ghost" onClick={() => void copy(mcpUrl, 'Endereço')}>
              Copiar
            </button>
          </div>
        </div>
        <div>
          <strong>No Claude Code</strong>, rode no terminal:
          <div className="drive-email">
            <code>{claudeCode}</code>
            <button type="button" className="btn btn--sm btn--ghost" onClick={() => void copy(claudeCode, 'Comando')}>
              Copiar
            </button>
          </div>
        </div>
        <p className="drive-note">
          Em outra IA, adicione um servidor MCP do tipo HTTP com o endereço acima e o cabeçalho{' '}
          <code>Authorization: Bearer</code> seguido da chave.
        </p>
      </div>
    </Modal>
  );
}

/** Confirma e revoga: a IA deixa de entrar no pedido seguinte. */
export function RevokeKeyDialog({ aiKey, onClose, onRevoked }: { aiKey: AiKey; onClose: () => void; onRevoked: () => void }) {
  const { notify, notifyError } = useToast();
  const [busy, setBusy] = useState(false);
  const isLogin = aiKey.kind === 'OAuth';

  async function revoke() {
    setBusy(true);
    try {
      await aiKeysApi.revoke(aiKey.id);
      notify(isLogin ? 'IA desconectada.' : 'Chave revogada. A IA não entra mais com ela.');
      onRevoked();
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível revogar a chave.');
      setBusy(false);
    }
  }

  return (
    <ConfirmDialog
      title={isLogin ? `Desconectar ${aiKey.name}?` : 'Revogar a chave?'}
      message={
        isLogin
          ? `${aiKey.name} para de entrar na plataforma no próximo pedido. Para usar de novo, conecte outra vez pelo aplicativo.`
          : `A IA que usa "${aiKey.name}" para de entrar na plataforma no próximo pedido. Não dá para desfazer: para conectar de novo, crie outra chave.`
      }
      confirmLabel={isLogin ? 'Desconectar' : 'Revogar'}
      destructive
      busy={busy}
      onConfirm={() => void revoke()}
      onCancel={onClose}
    />
  );
}
