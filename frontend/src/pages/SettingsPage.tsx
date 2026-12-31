import { Navigate, useSearchParams } from 'react-router-dom';
import { AiKeysSection } from '../components/settings/AiKeysSection';
import { AssistantSection } from '../components/settings/AssistantSection';
import { AuditSection } from '../components/settings/AuditSection';
import { DriveSection } from '../components/settings/DriveSection';
import { LabelsSection } from '../components/settings/LabelsSection';
import { SpreadsheetsSection } from '../components/settings/SpreadsheetsSection';
import { useAuth } from '../context/AuthContext';
import { AccountSection } from '../components/settings/AccountSection';
import { OrganizationSection } from '../components/settings/OrganizationSection';
import { UsersSection } from '../components/settings/UsersSection';

type TabKey = 'organization' | 'users' | 'sectors' | 'tags' | 'spreadsheets' | 'drive' | 'history' | 'account' | 'ai' | 'assistant';

interface SettingsTab {
  key: TabKey;
  label: string;
  slug: string;
  adminOnly?: boolean;
  manageOnly?: boolean;
  // Conta so da gestao nacional (sem nucleo) nao ve.
  nucleoOnly?: boolean;
}

// Menu da esquerda em grupos (regra N5): voce, o nucleo e as ligacoes com outros servicos.
// A secao aberta fica na URL (?aba=conta), para o menu da conta e links diretos cairem no lugar certo.
const groups: Array<{ label: string; tabs: SettingsTab[] }> = [
  { label: 'Você', tabs: [{ key: 'account', label: 'Minha conta', slug: 'conta' }] },
  {
    label: 'Núcleo',
    tabs: [
      { key: 'organization', label: 'Organização', slug: 'organizacao', manageOnly: true },
      { key: 'users', label: 'Acessos', slug: 'acessos', manageOnly: true },
      { key: 'sectors', label: 'Setores', slug: 'setores', manageOnly: true },
      { key: 'tags', label: 'Etiquetas', slug: 'etiquetas', manageOnly: true },
      { key: 'history', label: 'Histórico', slug: 'historico', adminOnly: true }
    ]
  },
  {
    label: 'Integrações',
    tabs: [
      { key: 'drive', label: 'Google Drive', slug: 'drive', adminOnly: true },
      { key: 'spreadsheets', label: 'Planilhas', slug: 'planilhas', adminOnly: true },
      { key: 'ai', label: 'Conectar uma IA', slug: 'ia', nucleoOnly: true },
      { key: 'assistant', label: 'Assistente', slug: 'assistente', adminOnly: true, nucleoOnly: true }
    ]
  }
];

const allTabs = groups.flatMap((group) => group.tabs);

export function SettingsPage() {
  const { isAdmin, canManage, hasNucleo } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  // Coordenacao ve tudo (o historico so a administracao); o voluntario comum, a propria conta e a IA.
  const canSee = (item: SettingsTab) =>
    (!item.adminOnly || isAdmin) && (!item.manageOnly || canManage) && (!item.nucleoOnly || hasNucleo);
  const visibleGroups = groups
    .map((group) => ({ ...group, tabs: group.tabs.filter(canSee) }))
    .filter((group) => group.tabs.length > 0);
  const visibleTabs = visibleGroups.flatMap((group) => group.tabs);
  // Sem ?aba: a coordenacao abre na Organizacao; quem nao coordena, na propria conta.
  const defaultKey: TabKey = canManage ? 'organization' : 'account';
  // "usuarios" e o nome antigo da aba Acessos, que links ja enviados ainda usam.
  const slug = searchParams.get('aba') === 'usuarios' ? 'acessos' : searchParams.get('aba');
  const tab = visibleTabs.find((item) => item.slug === slug)?.key ?? defaultKey;

  // Os programas sairam daqui e foram para Projetos › Programas; links antigos continuam funcionando.
  if (searchParams.get('aba') === 'programas') return <Navigate to="/programas" replace />;

  function setTab(key: TabKey) {
    setSearchParams(key === defaultKey ? {} : { aba: allTabs.find((item) => item.key === key)!.slug }, { replace: true });
  }

  const content = (
    <>
      {tab === 'organization' ? <OrganizationSection canEdit={isAdmin} /> : null}
      {tab === 'users' ? <UsersSection canEdit={isAdmin} canGrant={canManage} /> : null}
      {tab === 'sectors' ? <LabelsSection key="sectors" kind="sectors" /> : null}
      {tab === 'tags' ? <LabelsSection key="tags" kind="tags" /> : null}
      {tab === 'spreadsheets' ? <SpreadsheetsSection /> : null}
      {tab === 'drive' ? <DriveSection /> : null}
      {tab === 'history' ? <AuditSection /> : null}
      {tab === 'account' ? <AccountSection /> : null}
      {tab === 'ai' ? <AiKeysSection /> : null}
      {tab === 'assistant' ? <AssistantSection /> : null}
    </>
  );

  return (
    <>
      <div className="page-head">
        <div className="page-head__text">
          <h1>{canManage ? 'Configurações' : 'Minha conta'}</h1>
        </div>
      </div>

      {visibleTabs.length > 1 ? (
        <div className="settings-layout">
          <nav className="settings-nav" aria-label="Seções das configurações">
            {visibleGroups.map((group) => (
              <div key={group.label} className="settings-nav__group">
                <div className="settings-nav__label">{group.label}</div>
                {group.tabs.map((item) => (
                  <button
                    key={item.key}
                    type="button"
                    className={`settings-nav__item${tab === item.key ? ' settings-nav__item--active' : ''}`}
                    aria-current={tab === item.key ? 'page' : undefined}
                    onClick={() => setTab(item.key)}
                  >
                    {item.label}
                  </button>
                ))}
              </div>
            ))}
          </nav>
          <div className="settings-layout__content">{content}</div>
        </div>
      ) : (
        content
      )}
    </>
  );
}
