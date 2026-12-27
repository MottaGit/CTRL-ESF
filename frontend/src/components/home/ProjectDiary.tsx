import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { HomeProject } from '../../types/api';
import { daysFromToday, longDay, nearDay } from '../../utils/format';
import { shortProjectName } from '../../utils/projectName';
import { StepStrip } from './StepStrip';

/** Quantos projetos aparecem antes do "Mostrar mais". */
const PROJECTS_VISIBLE = 5;

/** Registro mais recente primeiro; quem nunca teve registro fica no fim. */
function byLastUpdate(a: HomeProject, b: HomeProject) {
  return (b.lastUpdate?.day ?? '').localeCompare(a.lastUpdate?.day ?? '') || a.name.localeCompare(b.name);
}

/**
 * Diario dos projetos da pessoa (responsavel ou na equipe): o que aconteceu por ultimo em cada um, nas palavras de quem
 * registrou, e a situacao das tarefas.
 */
export function ProjectDiary({ projects }: { projects: HomeProject[] }) {
  const [showAll, setShowAll] = useState(false);
  const sorted = [...projects].sort(byLastUpdate);
  const shown = showAll ? sorted : sorted.slice(0, PROJECTS_VISIBLE);
  const hidden = sorted.length - shown.length;

  return (
    <section aria-labelledby="home-diary">
      <div className="home__head">
        <h2 id="home-diary">Diário dos seus projetos</h2>
        <Link to={projects.length > 0 ? '/projetos?meus=1' : '/projetos'}>Ver em Projetos</Link>
      </div>
      {projects.length === 0 ? (
        <p className="text-muted">Você ainda não está na equipe de nenhum projeto em andamento.</p>
      ) : (
        <div className="home-sheet">
          {shown.map((project) => (
            <DiaryEntry key={project.id} project={project} />
          ))}
          {hidden > 0 ? (
            <button type="button" className="home-sheet__more" onClick={() => setShowAll(true)}>
              Mostrar mais {hidden} {hidden === 1 ? 'projeto' : 'projetos'}
            </button>
          ) : null}
        </div>
      )}
    </section>
  );
}

function DiaryEntry({ project }: { project: HomeProject }) {
  const last = project.lastUpdate;
  const path = `/projetos/${project.id}`;
  const { title, program } = shortProjectName(project.name, project.programName);
  const place = [program, project.district ?? project.city].filter(Boolean).join(', ');

  return (
    <article className={`diary${last?.photoUrl ? ' diary--photo' : ''}`}>
      {last?.photoUrl ? (
        <Link className="diary__photo" to={path}>
          <img src={last.photoUrl} alt={`Foto do último registro de ${title}`} loading="lazy" />
        </Link>
      ) : null}
      <div className="diary__body">
        <div className="diary__head">
          <div className="diary__name">
            <h3>
              <Link className="row-link" to={path}>
                {title}
              </Link>
            </h3>
            {place ? <p className="diary__place">{place}</p> : null}
          </div>
          <Link className="btn btn--sm" to={`${path}?registrar=1`} aria-label={`Registrar andamento de ${title}`}>
            Registrar
          </Link>
        </div>
        {last ? (
          <>
            {last.text ? <p className="diary__text">{last.text}</p> : null}
            <p className="diary__by">
              {last.authorName ? `${last.authorName}, ` : ''}
              <time dateTime={last.day}>{dayWords(last.day)}</time>
            </p>
          </>
        ) : (
          <p className="diary__none">Ainda sem registro de andamento.</p>
        )}
        <StepStrip steps={project.steps} endDate={project.endDateForecast} />
      </div>
    </article>
  );
}

/** "hoje", "ontem" ou "16 de dezembro". */
function dayWords(day: string) {
  return Math.abs(daysFromToday(day)) <= 1 ? nearDay(day) : longDay(day);
}
