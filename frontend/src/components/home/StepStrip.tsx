import { useState } from 'react';
import type { ActivityStatus, HomeStep } from '../../types/api';
import { daysFromToday, longDay } from '../../utils/format';

/** Acima disso, um trecho por tarefa fica fino demais: a faixa junta as tarefas da mesma situacao. */
const MAX_SEGMENTS = 30;

type Tone = 'done' | 'run' | 'blocked' | 'late' | 'todo';

const TONES: Record<ActivityStatus, Tone> = { Concluida: 'done', EmAndamento: 'run', Bloqueada: 'blocked', AFazer: 'todo' };

const STATUS_WORDS: Record<ActivityStatus, string> = {
  Concluida: 'concluída',
  EmAndamento: 'em andamento',
  Bloqueada: 'bloqueada',
  AFazer: 'não iniciada'
};

/** [no singular, no plural], na ordem da faixa. */
const GROUP_WORDS: Record<Tone, [string, string]> = {
  done: ['concluída', 'concluídas'],
  late: ['atrasada', 'atrasadas'],
  blocked: ['bloqueada', 'bloqueadas'],
  run: ['em andamento', 'em andamento'],
  todo: ['não iniciada', 'não iniciadas']
};

interface Segment {
  key: string;
  tone: Tone;
  label: string;
  size: number;
}

/** Atraso em vermelho; a bloqueada continua roxa mesmo vencida (regra C4), e o texto diz as duas coisas. */
function toneOf(step: HomeStep): Tone {
  return step.isLate && step.status !== 'Bloqueada' ? 'late' : TONES[step.status];
}

function segmentsOf(steps: HomeStep[]): Segment[] {
  if (steps.length <= MAX_SEGMENTS) {
    return steps.map((step) => ({
      key: step.id,
      tone: toneOf(step),
      label: `${step.title}, ${STATUS_WORDS[step.status]}${step.isLate ? ', atrasada' : ''}`,
      size: 1
    }));
  }
  return (Object.keys(GROUP_WORDS) as Tone[]).flatMap((tone) => {
    const size = steps.filter((step) => toneOf(step) === tone).length;
    return size === 0 ? [] : [{ key: tone, tone, label: `${size} ${GROUP_WORDS[tone][size === 1 ? 0 : 1]}`, size }];
  });
}

/** "Bloqueada: Compra de material." / "Atrasadas: A e B." / "3 atrasadas." */
function named(steps: HomeStep[], one: string, many: string) {
  if (steps.length > 2) return `${steps.length} ${many.toLowerCase()}.`;
  return `${steps.length === 1 ? one : many}: ${steps.map((step) => step.title.replace(/\.$/, '')).join(' e ')}.`;
}

/**
 * Andamento do projeto sem porcentagem: um trecho por tarefa, na cor da situacao, e embaixo, em palavras, quantas estao
 * prontas, o que travou e quando deve terminar. Passar o mouse (ou tocar) num trecho mostra o nome da tarefa.
 */
export function StepStrip({ steps, endDate }: { steps: HomeStep[]; endDate: string | null }) {
  const [hovered, setHovered] = useState<string | null>(null);
  const segments = segmentsOf(steps);
  const done = steps.filter((step) => step.status === 'Concluida').length;
  const blocked = steps.filter((step) => step.status === 'Bloqueada');
  const late = steps.filter((step) => toneOf(step) === 'late');
  const overdue = endDate !== null && daysFromToday(endDate) < 0;

  return (
    <div className="step-strip">
      {steps.length > 0 ? (
        <ol className="step-strip__bar" aria-label="Tarefas do projeto" onMouseLeave={() => setHovered(null)}>
          {segments.map((segment) => (
            <li
              key={segment.key}
              className={`step-strip__item step-strip__item--${segment.tone}`}
              style={{ flexGrow: segment.size }}
              onMouseEnter={() => setHovered(segment.label)}
            >
              <span className="sr-only">{segment.label}</span>
            </li>
          ))}
        </ol>
      ) : null}
      <p className={`step-strip__text${hovered ? ' step-strip__text--hover' : ''}`}>
        <span>
          {steps.length === 0
            ? 'Nenhuma tarefa criada.'
            : `${done} de ${steps.length} ${steps.length === 1 ? 'tarefa concluída' : 'tarefas concluídas'}.`}
          {late.length > 0 ? (
            <>
              {' '}
              <span className="step-strip__late">{named(late, 'Atrasada', 'Atrasadas')}</span>
            </>
          ) : null}
          {blocked.length > 0 ? (
            <>
              {' '}
              <span className="step-strip__blocked">
                {named(blocked, blocked[0].isLate ? 'Bloqueada e atrasada' : 'Bloqueada', 'Bloqueadas')}
              </span>
            </>
          ) : null}
          {endDate ? (
            <>
              {' '}
              {overdue ? (
                <span className="step-strip__late">O término era previsto para {longDay(endDate)}.</span>
              ) : (
                <>Término previsto em {longDay(endDate)}.</>
              )}
            </>
          ) : null}
        </span>
        {hovered ? <span aria-hidden="true">{hovered}</span> : null}
      </p>
    </div>
  );
}
