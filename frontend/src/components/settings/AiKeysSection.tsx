import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { aiKeysApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import type { AiKey, AiKeys, CreatedAiKey } from '../../types/api';
import { Button } from '../ui/Button';
import { LoadError, Loading } from '../ui/Feedback';
import { CreatedKeyModal, CreateKeyModal, KeysTable, RevokeKeyDialog } from './AiKeyParts';

/**
 * Configuracoes › Conectar uma IA: como uma IA entra no servidor MCP da plataforma, pelo login (OAuth: claude.ai,
 * ChatGPT) ou por chave colada (Claude Code), e age como a pessoa, com as mesmas permissoes da tela. Cada um cuida das
 * proprias conexoes; o administrador ve as do nucleo.
 */
export function AiKeysSection() {
  const { isAdmin } = useAuth();
  const { notify, notifyError } = useToast();
  const [mine, setMine] = useState<AiKeys | null>(null);
  const [nucleo, setNucleo] = useState<AiKey[] | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [created, setCreated] = useState<CreatedAiKey | null>(null);
  const [revoking, setRevoking] = useState<AiKey | null>(null);

  const load = useCallback(async () => {
    try {
      const [own, all] = await Promise.all([aiKeysApi.mine(), isAdmin ? aiKeysApi.nucleo() : Promise.resolve(null)]);
      setMine(own);
      setNucleo(all?.keys ?? null);
      setLoadError(null);
    } catch (err) {
      setLoadError(err instanceof ApiError ? err.message : 'Não foi possível carregar as chaves.');
    }
  }, [isAdmin]);

  useEffect(() => {
    void load();
  }, [load]);

  async function copyUrl() {
    if (!mine) return;
    try {
      await navigator.clipboard.writeText(mine.mcpUrl);
      notify('Endereço copiado.');
    } catch {
      notifyError('Não foi possível copiar. Selecione o endereço e copie à mão.');
    }
  }

  if (loadError && !mine) return <LoadError message={loadError} onRetry={() => void load()} />;
  if (!mine) return <Loading />;

  return (
    <div className="stack">
      <section className="panel">
        <div className="panel__head">
          <h2>Conectar uma IA</h2>
        </div>
        <div className="panel__body">
          <ol className="import-steps">
            <li>
              <div>
                <strong>No Claude (claude.ai ou aplicativo) ou no ChatGPT:</strong> adicione um conector personalizado
                com este endereço e entre com seu e-mail e senha da plataforma quando ele pedir.
                <span className="drive-email">
                  <code>{mine.mcpUrl}</code>
                  <button type="button" className="btn btn--sm btn--ghost" onClick={() => void copyUrl()}>
                    Copiar
                  </button>
                </span>
              </div>
            </li>
            <li>
              <div>
                <strong>No Claude Code (ou VS Code, Cursor):</strong> crie uma chave e cole no terminal o comando que
                aparece.
              </div>
              <Button onClick={() => setCreating(true)}>Criar chave</Button>
            </li>
          </ol>
          <details className="how-it-works">
            <summary>Como funciona</summary>
            <div className="how-it-works__body">
              <p>
                Uma IA conectada consulta a plataforma e, se você deixar, cria, atualiza e arquiva tarefas, comenta,
                registra andamento, lança horas e atualiza indicadores, <strong>como você</strong>: no seu núcleo e só com
                o que você já pode fazer aqui. Ela nunca exclui nada, e o que ela gravar aparece no histórico como feito por você "via IA".
              </p>
              <p>
                O que a IA consultar vai para o serviço da IA que você escolheu. Não use uma chave em computador de outra
                pessoa, e desconecte o que não usar mais.
              </p>
              {isAdmin ? (
                <p>
                  Para um agente que trabalha sozinho, com nome próprio, ligue a IA ao{' '}
                  <Link to="/configuracoes?aba=assistente">assistente do núcleo</Link>.
                </p>
              ) : null}
            </div>
          </details>
        </div>
      </section>

      <section className="panel">
        <div className="panel__head">
          <h2>Minhas conexões</h2>
        </div>
        <div className="panel__body">
          <KeysTable keys={mine.keys} onRevoke={setRevoking} emptyTitle="Nenhuma IA conectada ainda" />
        </div>
      </section>

      {nucleo ? (
        <section className="panel">
          <div className="panel__head">
            <h2>Conexões do núcleo</h2>
          </div>
          <div className="panel__body">
            <KeysTable keys={nucleo} onRevoke={setRevoking} showOwner emptyTitle="Ninguém do núcleo conectou uma IA ainda" />
          </div>
        </section>
      ) : null}

      {creating ? (
        <CreateKeyModal
          lifetimeDays={mine.keyLifetimeDays}
          onClose={() => setCreating(false)}
          onCreated={(result) => {
            setCreating(false);
            setCreated(result);
            void load();
          }}
        />
      ) : null}

      {created ? <CreatedKeyModal created={created} mcpUrl={mine.mcpUrl} onClose={() => setCreated(null)} /> : null}

      {revoking ? (
        <RevokeKeyDialog
          aiKey={revoking}
          onClose={() => setRevoking(null)}
          onRevoked={() => {
            setRevoking(null);
            void load();
          }}
        />
      ) : null}
    </div>
  );
}

