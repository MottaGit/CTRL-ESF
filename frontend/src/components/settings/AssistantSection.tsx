import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import { aiAssistantApi } from '../../api/endpoints';
import { useToast } from '../../context/ToastContext';
import type { AiAssistant, AiKey, CreatedAiKey } from '../../types/api';
import { changedFields } from '../../utils/changedFields';
import { formatDate } from '../../utils/format';
import { Button } from '../ui/Button';
import { Field, TextArea, TextInput } from '../ui/Field';
import { LoadError, Loading } from '../ui/Feedback';
import { CreatedKeyModal, CreateKeyModal, KeysTable, RevokeKeyDialog } from './AiKeyParts';

const ROUTINE = 'Entre no CTRL ESF, leia suas orientações e faça o trabalho de hoje.';

const EXAMPLE = `Exemplo:

Comunicação
- Todo dia 25, crie as revisões dos posts do mês seguinte, com o checklist: datas, texto, arte e aprovação.
- Lembre quem é responsável 2 dias antes do prazo.

Não faça
- Não conclua tarefa de ninguém.`;

const formOf = (assistant: AiAssistant) => ({ name: assistant.name, guidelines: assistant.guidelines ?? '' });

/**
 * Configuracoes › Assistente (so administradores): a conta com que um agente de IA trabalha sozinho no nucleo. Aqui
 * ficam o nome, as orientacoes que ele le a cada rodada e as IAs ligadas a ele; quando ele roda, quem define e a IA.
 */
export function AssistantSection() {
  const { notify, notifyError } = useToast();
  const [assistant, setAssistant] = useState<AiAssistant | null>(null);
  const [form, setForm] = useState({ name: '', guidelines: '' });
  const [loadError, setLoadError] = useState<string | null>(null);
  const [nameError, setNameError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [creatingKey, setCreatingKey] = useState(false);
  const [created, setCreated] = useState<CreatedAiKey | null>(null);
  const [revoking, setRevoking] = useState<AiKey | null>(null);

  // Recarregar por causa de uma chave nao mexe no que a pessoa esta escrevendo.
  const load = useCallback(async (keepForm: boolean) => {
    try {
      const data = await aiAssistantApi.get();
      setAssistant(data);
      if (!keepForm) setForm(formOf(data));
      setLoadError(null);
    } catch (err) {
      setLoadError(err instanceof ApiError ? err.message : 'Não foi possível carregar o assistente.');
    }
  }, []);

  useEffect(() => {
    void load(false);
  }, [load]);

  async function handleSave(event: FormEvent) {
    event.preventDefault();
    if (!assistant) return;
    const name = form.name.trim();
    if (name.length < 2) {
      setNameError('Informe o nome do assistente.');
      return;
    }
    setSaving(true);
    try {
      const saved = await aiAssistantApi.update(changedFields(formOf(assistant), { ...form, name }));
      notify(assistant.exists ? 'Assistente salvo.' : 'Assistente criado.');
      setAssistant(saved);
      setForm(formOf(saved));
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível salvar.');
    } finally {
      setSaving(false);
    }
  }

  async function copy(text: string, message: string) {
    try {
      await navigator.clipboard.writeText(text);
      notify(message);
    } catch {
      notifyError('Não foi possível copiar. Selecione o texto e copie à mão.');
    }
  }

  if (loadError && !assistant) return <LoadError message={loadError} onRetry={() => void load(false)} />;
  if (!assistant) return <Loading />;

  return (
    <div className="stack">
      <section className="panel">
        <div className="panel__head">
          <h2>Assistente do núcleo</h2>
        </div>
        <form className="panel__body stack stack--tight" onSubmit={(event) => void handleSave(event)}>
          <div className="measure-narrow">
            <Field
              label="Nome"
              htmlFor="assistant-name"
              required
              error={nameError ?? undefined}
              hint={`Assina como "${form.name.trim() || assistant.name} (IA)" nos comentários e avisos.`}
            >
              <TextInput
                id="assistant-name"
                value={form.name}
                maxLength={40}
                invalid={Boolean(nameError)}
                onChange={(event) => {
                  setNameError(null);
                  setForm((current) => ({ ...current, name: event.target.value }));
                }}
              />
            </Field>
          </div>
          <Field
            label="Orientações"
            htmlFor="assistant-guidelines"
            hint="Ele lê toda vez que começa a trabalhar. Em branco, segue só o que você programar na IA."
          >
            <TextArea
              id="assistant-guidelines"
              value={form.guidelines}
              maxLength={8000}
              rows={12}
              placeholder={EXAMPLE}
              onChange={(event) => setForm((current) => ({ ...current, guidelines: event.target.value }))}
            />
          </Field>
          <div className="row row--center">
            <Button type="submit" variant="primary" loading={saving}>
              {assistant.exists ? 'Salvar' : 'Criar assistente'}
            </Button>
            {assistant.guidelinesUpdatedAt ? (
              <span className="text-muted">
                Orientações de {formatDate(assistant.guidelinesUpdatedAt)}
                {assistant.guidelinesUpdatedByName ? `, por ${assistant.guidelinesUpdatedByName}` : ''}
              </span>
            ) : null}
          </div>
          <details className="how-it-works">
            <summary>Como funciona</summary>
            <div className="how-it-works__body">
              <p>
                É uma conta que só uma IA usa: ninguém entra na plataforma com ela, e ela não é voluntário nem recebe
                tarefa. Pode o mesmo que um usuário comum: cria e atualiza tarefas, comenta e cobra. Não exclui nada nem
                mexe em acessos, configurações ou cadastro de projetos.
              </p>
              <p>
                Ela não repete uma tarefa que já está em aberto e não cobra a mesma tarefa duas vezes no dia sem resposta.
                O que fizer aparece no histórico.
              </p>
              <p>
                Só administradores ligam uma IA ao assistente. A ligação cai se quem a fez perder o acesso ou deixar de
                ser administrador.
              </p>
            </div>
          </details>
        </form>
      </section>

      {assistant.exists ? (
        <section className="panel">
          <div className="panel__head">
            <h2>IAs ligadas ao assistente</h2>
          </div>
          <div className="panel__body stack">
            {assistant.keys.length > 0 ? (
              <KeysTable keys={assistant.keys} onRevoke={setRevoking} emptyTitle="Nenhuma IA ligada ainda" />
            ) : null}
            <ol className="import-steps">
              <li>
                <div>
                  <strong>No Claude (claude.ai ou aplicativo):</strong> adicione um conector personalizado com este
                  endereço e, ao autorizar, escolha "Como {assistant.name}".
                  <span className="drive-email">
                    <code>{assistant.mcpUrl}</code>
                    <button
                      type="button"
                      className="btn btn--sm btn--ghost"
                      onClick={() => void copy(assistant.mcpUrl, 'Endereço copiado.')}
                    >
                      Copiar
                    </button>
                  </span>
                </div>
              </li>
              <li>
                <div>
                  <strong>Ou numa IA que pede chave (como o Claude Code):</strong> crie uma chave e cole nela.
                </div>
                <Button onClick={() => setCreatingKey(true)}>Criar chave</Button>
              </li>
              <li>
                <div>
                  <strong>Diga quando ele trabalha:</strong> na IA, agende uma tarefa (todo dia útil às 8h, por exemplo)
                  com este pedido.
                  <span className="drive-email">
                    <code>{ROUTINE}</code>
                    <button type="button" className="btn btn--sm btn--ghost" onClick={() => void copy(ROUTINE, 'Pedido copiado.')}>
                      Copiar
                    </button>
                  </span>
                </div>
              </li>
            </ol>
          </div>
        </section>
      ) : null}

      {creatingKey ? (
        <CreateKeyModal
          asAssistant
          lifetimeDays={assistant.keyLifetimeDays}
          onClose={() => setCreatingKey(false)}
          onCreated={(result) => {
            setCreatingKey(false);
            setCreated(result);
            void load(true);
          }}
        />
      ) : null}

      {created ? <CreatedKeyModal created={created} mcpUrl={assistant.mcpUrl} onClose={() => setCreated(null)} /> : null}

      {revoking ? (
        <RevokeKeyDialog
          aiKey={revoking}
          onClose={() => setRevoking(null)}
          onRevoked={() => {
            setRevoking(null);
            void load(true);
          }}
        />
      ) : null}
    </div>
  );
}
