import { useCallback, useState } from 'react';
import type { Activity, ActivityChanges, ActivityPriority, ActivityStatus } from '../../types/api';
import { daysFromToday, dueDateLabel } from '../../utils/format';

/** A pessoa esta na tarefa (e a responsavel). */
export function involves(activity: Activity, volunteerId: string | null | undefined) {
  return Boolean(volunteerId) && activity.assignedVolunteerId === volunteerId;
}

/** O responsavel, com nome e foto (lista vazia sem responsavel). */
export function peopleOf(activity: Activity) {
  const people: Array<{ id: string; name: string; photoUrl: string | null }> = [];
  if (activity.assignedVolunteerId && activity.assignedVolunteerName)
    people.push({ id: activity.assignedVolunteerId, name: activity.assignedVolunteerName, photoUrl: activity.assignedVolunteerPhotoUrl });
  return people;
}

/** "Ana Aumond" (ou so "Ana"); "Sem responsável" quando nao ha ninguem. */
export function peopleLabel(activity: Activity, firstNamesOnly = false) {
  const name = activity.assignedVolunteerName;
  if (!activity.assignedVolunteerId || !name) return 'Sem responsável';
  return firstNamesOnly ? name.split(' ')[0] : name;
}

/** Prazo da tarefa nas listas ("vence amanhã", "atrasada há 3 dias"). */
export function dueText(activity: Activity) {
  return dueDateLabel(activity.dueDate);
}

/**
 * Tarefas concluidas nesta visita a tela, guardadas como estavam antes (status e motivo do bloqueio): ficam riscadas
 * no mesmo lugar, com "Desfazer", ate a tela ser aberta de novo. Desfazer volta exatamente para o status de antes.
 * E o mesmo comportamento em Tarefas, no Inicio e na aba Tarefas do projeto.
 */
export function useJustDone() {
  const [before, setBefore] = useState<Map<string, Activity>>(() => new Map());
  const remember = useCallback((activity: Activity) => setBefore((current) => new Map(current).set(activity.id, activity)), []);
  const forget = useCallback(
    (id: string) =>
      setBefore((current) => {
        if (!current.has(id)) return current;
        const next = new Map(current);
        next.delete(id);
        return next;
      }),
    []
  );
  return { before, remember, forget };
}

/** Por quantos dias uma concluida continua em Tarefas (mesmo valor de ActivityService.BoardDoneDays). */
export const DONE_DAYS = 30;

const PRIORITY_WEIGHT: Record<ActivityPriority, number> = { Alta: 0, Media: 1, Baixa: 2 };

/** Em aberto: prazo mais proximo primeiro (atrasadas no topo, sem prazo no fim), depois maior prioridade. */
export function compareOpen(a: Activity, b: Activity) {
  const due = (a.dueDate ?? '9999-12-31').localeCompare(b.dueDate ?? '9999-12-31');
  return due || PRIORITY_WEIGHT[a.priority] - PRIORITY_WEIGHT[b.priority] || a.title.localeCompare(b.title);
}

/** Concluidas: as mais recentes primeiro. */
export function compareDone(a: Activity, b: Activity) {
  return (b.completedAt ?? '').localeCompare(a.completedAt ?? '');
}

/** Prazo vencido (concluidas e tarefas sem prazo nunca estao atrasadas). */
export function isOverdue(activity: Activity) {
  return activity.status !== 'Concluida' && Boolean(activity.dueDate) && daysFromToday(activity.dueDate!) < 0;
}

/** Copia local com o novo status, para a tela mudar antes da resposta do servidor. */
export function withStatus(activity: Activity, status: ActivityStatus, blockedReason: string | null): Activity {
  return {
    ...activity,
    status,
    blockedReason: status === 'Bloqueada' ? blockedReason : null,
    completedAt: status === 'Concluida' ? new Date().toISOString() : null,
    isLate: status !== 'Concluida' && Boolean(activity.dueDate) && daysFromToday(activity.dueDate!) < 0
  };
}

/** Busca sem diferenciar maiusculas nem acentos. */
export function normalize(value: string) {
  return value.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
}

/** O que o menu rapido e a Agenda trocam sem abrir a tarefa. */
export type QuickChanges = Pick<ActivityChanges, 'assignedVolunteerId' | 'priority' | 'dueDate'>;

/** Os valores de antes so dos campos trocados: o "Desfazer" devolve esses e nao mexe no resto da tarefa. */
export function undoOf(activity: Activity, changes: QuickChanges): QuickChanges {
  const undo: QuickChanges = {};
  if (changes.assignedVolunteerId !== undefined) undo.assignedVolunteerId = activity.assignedVolunteerId ?? null;
  if (changes.priority !== undefined) undo.priority = activity.priority;
  if (changes.dueDate !== undefined) undo.dueDate = activity.dueDate?.slice(0, 10) ?? null;
  return undo;
}

/**
 * Endereco da tela Tarefas filtrada por um projeto (aba Tarefas do projeto, faixa de situacao, Equipe): "de=todas"
 * para o voluntario ver as de todos, nao so as dele. `extra` acrescenta visao, recorte, responsavel ou a tarefa aberta.
 */
export function projectTasksPath(projectId: string, extra: Record<string, string> = {}) {
  const params = new URLSearchParams({ projeto: projectId, de: 'todas', ...extra });
  return `/tarefas?${params.toString()}`;
}

/** Endereco que abre a tarefa (aviso, busca, Inicio). */
export function taskPath(activityId: string, extra: Record<string, string> = {}) {
  const params = new URLSearchParams({ ...extra, tarefa: activityId });
  return `/tarefas?${params.toString()}`;
}
