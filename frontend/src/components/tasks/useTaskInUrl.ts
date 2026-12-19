import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { activitiesApi } from '../../api/endpoints';
import { useToast } from '../../context/ToastContext';
import type { Activity } from '../../types/api';

/**
 * Tarefa aberta pelo endereco (?tarefa=id, regra P7): o link copiado, o aviso do sininho e a busca abrem a mesma
 * tarefa. Ela pode nao estar na lista da tela (projeto pausado, concluida ha mais tempo): entao vem da API. Abrir pela
 * tela poe a entrada no historico, e o "voltar" do navegador (e do celular) fecha; ?comentarios=1 abre ja nos
 * comentarios. Usado pelas telas Tarefas e Agenda.
 */
export function useTaskInUrl(activities: Activity[], loading: boolean) {
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const { notifyError } = useToast();
  const [editing, setEditing] = useState<Activity | null>(null);
  /** Aberta por link (aviso, busca): ja nos comentarios, quando o aviso era de um. */
  const [focusComments, setFocusComments] = useState(false);
  // A tarefa aberta por esta tela entrou no historico: fechar pela tela volta uma entrada.
  const openedHere = useRef(false);
  // Ultimo link ja aberto: evita reabrir a tarefa que acabou de fechar enquanto a URL ainda nao mudou.
  const handledLink = useRef<string | null>(null);
  const linkedId = searchParams.get('tarefa');

  const removeParams = useCallback(
    (...keys: string[]) =>
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current);
          keys.forEach((key) => next.delete(key));
          return next;
        },
        { replace: true }
      ),
    [setSearchParams]
  );

  useEffect(() => {
    if (!linkedId) {
      handledLink.current = null;
      return;
    }
    if (loading || handledLink.current === linkedId) return;
    handledLink.current = linkedId;
    const comments = searchParams.get('comentarios') === '1';
    if (comments) removeParams('comentarios');
    const open = (activity: Activity) => {
      setFocusComments(comments);
      setEditing(activity);
    };
    const listed = activities.find((activity) => activity.id === linkedId);
    if (listed) open(listed);
    else
      activitiesApi
        .get(linkedId)
        .then(open)
        .catch(() => {
          notifyError('Essa tarefa não existe mais: foi excluída.');
          removeParams('tarefa');
        });
    // So quando o link muda, depois de a lista carregar.
  }, [linkedId, loading, activities, searchParams, removeParams, notifyError]);

  const openTask = useCallback(
    (activity: Activity) => {
      handledLink.current = activity.id;
      setFocusComments(false);
      setEditing(activity);
      openedHere.current = true;
      setSearchParams((current) => {
        const next = new URLSearchParams(current);
        next.set('tarefa', activity.id);
        return next;
      });
    },
    [setSearchParams]
  );

  const closeTask = useCallback(() => {
    setEditing(null);
    if (openedHere.current) {
      openedHere.current = false;
      navigate(-1);
    } else removeParams('tarefa', 'comentarios');
  }, [navigate, removeParams]);

  // Voltou (o parametro saiu da URL): a janela fecha.
  useEffect(() => {
    if (!linkedId) {
      openedHere.current = false;
      setEditing(null);
    }
  }, [linkedId]);

  return { editing, focusComments, openTask, closeTask };
}
