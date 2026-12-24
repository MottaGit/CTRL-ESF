/** Contas criadas pelo DbSeeder num banco vazio: mudou la, mude aqui. */
const ACCOUNTS = [
  { email: 'leonardo.motta@esf.org.br', role: 'Administrador' },
  { email: 'ana.aumond@esf.org.br', role: 'Coordenador' },
  { email: 'fausto.silva@esf.org.br', role: 'Usuário' },
  { email: 'marina.costa@esf.org.br', role: 'Administradora (Curitiba)' },
  { email: 'nacional@esf.org.br', role: 'Gestão nacional' }
];

const PASSWORD = 'Esf@2026';

/**
 * Atalho para entrar com as contas de demonstracao, so no `npm run dev`: a tela de login publicada nunca mostra conta
 * nem senha (o build de producao nem leva este arquivo).
 */
export function DemoAccounts({ onPick }: { onPick: (email: string, password: string) => void }) {
  return (
    <div className="login__demo">
      <strong>Contas de demonstração (só no desenvolvimento)</strong>
      {ACCOUNTS.map((account) => (
        <div key={account.email} className="login__demo-row">
          <button type="button" className="link-button" onClick={() => onPick(account.email, PASSWORD)}>
            {account.email}
          </button>
          <span>{account.role}</span>
        </div>
      ))}
    </div>
  );
}
