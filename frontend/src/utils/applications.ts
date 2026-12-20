import type { ApplicationArea, ApplicationStage } from '../types/api';

/** Etapas na ordem do processo (as tres ultimas encerram a candidatura). */
export const APPLICATION_STAGES: ApplicationStage[] = ['Inscrita', 'Triagem', 'Entrevista', 'Aprovada', 'NaoAprovada', 'Desistiu'];

/** Etapas em andamento: a equipe ainda precisa agir. */
export const OPEN_STAGES: ApplicationStage[] = ['Inscrita', 'Triagem', 'Entrevista'];

const stageLabels: Record<ApplicationStage, string> = {
  Inscrita: 'Nova',
  Triagem: 'Triagem',
  Entrevista: 'Entrevista',
  Aprovada: 'Aprovada',
  NaoAprovada: 'Não aprovada',
  Desistiu: 'Desistiu'
};

export const applicationStageLabel = (stage: ApplicationStage) => stageLabels[stage] ?? stage;

/** Cor fixa por etapa: cinza nova, azul em analise, laranja quando ha conversa marcada, verde aprovada. */
export const applicationStageClass: Record<ApplicationStage, string> = {
  Inscrita: 'badge--plan',
  Triagem: 'badge--run',
  Entrevista: 'badge--pause',
  Aprovada: 'badge--done',
  NaoAprovada: 'badge--cancel',
  Desistiu: 'badge--cancel'
};

export const isClosedStage = (stage: ApplicationStage) => !OPEN_STAGES.includes(stage);

export const APPLICATION_AREAS: ApplicationArea[] = ['Projetos', 'Pessoas', 'Comunicacao', 'Administrativo'];

const areaLabels: Record<ApplicationArea, string> = {
  Projetos: 'Projetos',
  Pessoas: 'Pessoas',
  Comunicacao: 'Comunicação',
  Administrativo: 'Administrativo'
};

export const applicationAreaLabel = (area: ApplicationArea) => areaLabels[area] ?? area;

/** Nota por area guardada na lista (0 a 100). */
export function fitOf(
  item: { fitProjetos: number; fitPessoas: number; fitComunicacao: number; fitAdministrativo: number },
  area: ApplicationArea
) {
  switch (area) {
    case 'Projetos':
      return item.fitProjetos;
    case 'Pessoas':
      return item.fitPessoas;
    case 'Comunicacao':
      return item.fitComunicacao;
    default:
      return item.fitAdministrativo;
  }
}

/** Corpo SVG (Lucide, 24x24, traco) de cada causa, pela chave do catalogo. */
export const CAUSE_ICONS: Record<string, string> = {
  educacao: '<path d="M22 10 12 5 2 10l10 5 10-5Z"/><path d="M6 12v5c3 3 9 3 12 0v-5"/>',
  'meio-ambiente': '<path d="M11 20A7 7 0 0 1 9.8 6.1C15.5 5 17 4.5 19 2c1 2 2 4.2 2 8 0 5.5-4.8 10-10 10Z"/><path d="M2 21c0-3 1.9-5.4 5.1-6"/>',
  moradia: '<path d="M3 10.5 12 3l9 7.5"/><path d="M5 9.5V21h14V9.5"/><path d="M10 21v-6h4v6"/>',
  inclusao: '<circle cx="9" cy="7" r="4"/><path d="M3 21v-2a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4v2"/><path d="M16 3.1a4 4 0 0 1 0 7.8"/><path d="M21 21v-2a4 4 0 0 0-3-3.9"/>',
  saude: '<path d="M19 14c1.5-1.5 3-3.2 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.8 0-3 .5-4.5 2-1.5-1.5-2.7-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4 3 5.5l7 7Z"/>',
  trabalho: '<rect x="2" y="7" width="20" height="14" rx="2"/><path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16"/>',
  animal: '<circle cx="11" cy="4" r="2"/><circle cx="18" cy="8" r="2"/><circle cx="20" cy="16" r="2"/><path d="M9 10a5 5 0 0 1 5 5v3.5a3.5 3.5 0 0 1-6.8 1.2 3.6 3.6 0 0 0-2.4-2.4A3.5 3.5 0 0 1 6 10Z"/>',
  cultura: '<circle cx="13.5" cy="6.5" r=".5"/><circle cx="17.5" cy="10.5" r=".5"/><circle cx="8.5" cy="7.5" r=".5"/><circle cx="6.5" cy="12.5" r=".5"/><path d="M12 2a10 10 0 0 0 0 20c.9 0 1.7-.8 1.7-1.7 0-.4-.2-.8-.4-1.1-.3-.3-.4-.7-.4-1.1a1.6 1.6 0 0 1 1.6-1.7h2A5.6 5.6 0 0 0 22 11c0-5-4.5-9-10-9Z"/>'
};
