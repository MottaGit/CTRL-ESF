import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { oauthApi } from '../api/endpoints';
import { TermsGate } from '../components/layout/TermsGate';
import { scopeHints } from '../components/settings/AiKeyParts';
import { BrandMark } from '../components/ui/BrandMark';
import { Button } from '../components/ui/Button';
import { Alert, Loading } from '../components/ui/Feedback';
import { useAuth } from '../context/AuthContext';
import type { AiKeyScope, OAuthAuthorizationInfo, OAuthAuthorizationPayload } from '../types/api';

/**
 * Tela Autorizar (OAuth): um aplicativo de IA (claude.ai, app do Claude, ChatGPT) mandou a pessoa para ca. Ela ve qual
 * aplicativo, como quem e em que nucleo, escolhe se a IA so consulta ou tambem grava, e volta para o aplicativo. O
 * administrador tambem pode ligar a IA ao assistente do nucleo (um agente que trabalha sozinho). Fica
 * fora do menu (o ProtectedRoute leva antes ao login, e de volta para ca).
 */
export function AuthorizePage() {
  const { user, logout } = useAuth();
  const [params] = useSearchParams();
  const payload = useMemo<OAuthAuthorizationPayload>(
    () => ({
      responseType: params.get('response_type'),
      clientId: params.get('client_id'),
      redirectUri: params.get('redirect_uri'),
      state: params.get('state'),
      codeChallenge: params.get('code_challenge'),
      codeChallengeMethod: params.get('code_challenge_method'),
      scope: params.get('scope'),
      resource: params.get('resource')
    }),
    [params]
  );
  const [info, setInfo] = useState<OAuthAuthorizationInfo | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [scope, setScope] = useState<AiKeyScope>('Leitura');
  const [asAssistant, setAsAssistant] = useState(false);
  const [deciding, setDeciding] = useState<'approve' | 'deny' | null>(null);

  useEffect(() => {
    let current = true;
    oauthApi
      .check(payload)
      .then((result) => {
        if (!current) return;
        setInfo(result);
        if (result.suggestsAssistant) chooseAssistant(true);
      })
      .catch((err) => {
        if (current) setError(err instanceof ApiError ? err.message : 'Não foi possível conferir o pedido do aplicativo.');
      });
    return () => {
      current = false;
    };
  }, [payload]);

  // O assistente existe para gravar: ja vem marcado, e a pessoa ainda pode deixar so consultar.
  function chooseAssistant(value: boolean) {
    setAsAssistant(value);
    setScope(value ? 'LeituraEscrita' : 'Leitura');
  }

  async function decide(approve: boolean) {
    setDeciding(approve ? 'approve' : 'deny');
    setError(null);
    try {
      const { redirectTo } = await oauthApi.decide({ ...payload, approve, grantedScope: scope, asAssistant });
      // Volta para o aplicativo (outro site, ou um aplicativo neste computador).
      window.location.assign(redirectTo);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível concluir. Tente conectar de novo pelo aplicativo.');
      setDeciding(null);
    }
  }

  return (
    <div className="login">
      <section className="login__aside">
        <div className="login__brand">
          <BrandMark />
          <span className="login__brand-name">Engenheiros Sem Fronteiras</span>
        </div>
        <div>
          <h1 className="login__headline">Conectar uma IA à plataforma.</h1>
          <ul className="login__points">
            <li>
              {asAssistant
                ? 'A IA age como o assistente do núcleo, com as permissões de um usuário comum'
                : 'A IA age como você, só com o que você já pode fazer aqui'}
            </li>
            <li>Ela nunca exclui nada, e o que gravar aparece no histórico como "via IA"</li>
            <li>Dá para desconectar quando quiser, em {asAssistant ? 'Configurações › Assistente' : 'Conectar uma IA'}</li>
          </ul>
        </div>
      </section>

      <section className="login__panel">
        <div className="login__form">
          {error && !info ? (
            <>
              <h1>Não deu para conectar</h1>
              <div className="mb-16">
                <Alert kind="error">{error}</Alert>
              </div>
              <Link className="btn btn--block" to="/">
                Ir para a plataforma
              </Link>
            </>
          ) : !info ? (
            <Loading label="Conferindo o pedido…" />
          ) : (
            <>
              <h1>Autorizar {info.clientName}?</h1>
              <p className="login__form-desc">
                <strong>{info.clientName}</strong> quer acessar a plataforma como{' '}
                <strong>{asAssistant ? info.assistantName : info.userName}</strong>, no núcleo{' '}
                <strong>{info.nucleoName}</strong>.
              </p>
              {error ? (
                <div className="mb-16">
                  <Alert kind="error">{error}</Alert>
                </div>
              ) : null}
              {info.assistantName ? (
                <fieldset className="ai-scope mb-16">
                  <legend>Como a IA vai agir</legend>
                  <label className="checkbox ai-scope__option">
                    <input type="radio" name="ai-identity" checked={!asAssistant} onChange={() => chooseAssistant(false)} />
                    <span>
                      <strong>Como você</strong>
                      <span className="text-muted">Para você conversar e pedir. O que ela gravar sai no seu nome.</span>
                    </span>
                  </label>
                  <label className="checkbox ai-scope__option">
                    <input type="radio" name="ai-identity" checked={asAssistant} onChange={() => chooseAssistant(true)} />
                    <span>
                      <strong>Como {info.assistantName}</strong>
                      <span className="text-muted">
                        Para um agente que trabalha sozinho, pelas orientações do núcleo, sem pedir confirmação a cada passo.
                      </span>
                    </span>
                  </label>
                </fieldset>
              ) : null}
              <fieldset className="ai-scope mb-16">
                <legend>O que a IA pode fazer</legend>
                <label className="checkbox ai-scope__option">
                  <input type="radio" name="ai-scope" checked={scope === 'Leitura'} onChange={() => setScope('Leitura')} />
                  <span>
                    <strong>Só consultar</strong>
                    <span className="text-muted">{scopeHints(asAssistant).Leitura}</span>
                  </span>
                </label>
                <label className="checkbox ai-scope__option">
                  <input
                    type="radio"
                    name="ai-scope"
                    checked={scope === 'LeituraEscrita'}
                    onChange={() => setScope('LeituraEscrita')}
                  />
                  <span>
                    <strong>Consultar e gravar</strong>
                    <span className="text-muted">{scopeHints(asAssistant).LeituraEscrita}</span>
                  </span>
                </label>
              </fieldset>
              <div className="stack stack--tight">
                <Button
                  variant="primary"
                  block
                  loading={deciding === 'approve'}
                  disabled={deciding !== null}
                  onClick={() => void decide(true)}
                >
                  Autorizar
                </Button>
                <Button block loading={deciding === 'deny'} disabled={deciding !== null} onClick={() => void decide(false)}>
                  Recusar
                </Button>
              </div>
              <p className="login__legal">
                Depois, você volta para {info.redirectHost}. O que a IA consultar vai para o serviço dela. Não é{' '}
                {user?.name ?? 'você'}?{' '}
                <button type="button" className="link-button" onClick={logout}>
                  Entrar com outra conta
                </button>
              </p>
            </>
          )}
        </div>
      </section>
      <TermsGate />
    </div>
  );
}
