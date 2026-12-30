import { defineConfig, devices } from '@playwright/test';

/**
 * Testes de tela: abrem o navegador e percorrem os fluxos principais com as contas de demonstracao (e2e/). Precisam da
 * plataforma no ar em http://localhost:5173, pelo `docker compose up` ou pelo `npm run dev` com a API rodando.
 */
const baseURL = process.env.E2E_URL ?? 'http://localhost:5173';

// Os testes criam tarefas e registros: nunca no site publicado.
if (!['localhost', '127.0.0.1'].includes(new URL(baseURL).hostname))
  throw new Error(`Os testes de tela gravam dados e só rodam em localhost, não em ${baseURL}.`);

const inCi = Boolean(process.env.CI);

export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e/.resultados',
  fullyParallel: true,
  workers: 2,
  // Com folga para o `npm run dev`, que compila cada tela na primeira vez que ela abre.
  timeout: 60_000,
  expect: { timeout: 10_000 },
  // No CI, o teste que falha roda de novo uma vez, gravando tudo (tela, rede, console) para olhar depois.
  retries: inCi ? 1 : 0,
  forbidOnly: inCi,
  reporter: inCi ? [['github'], ['list'], ['html', { open: 'never', outputFolder: './e2e/.relatorio' }]] : 'list',
  use: {
    ...devices['Desktop Chrome'],
    // O navegador que ja existe na maquina: nada para baixar (o runner do GitHub tem o Chrome).
    channel: process.env.E2E_CHANNEL ?? (process.platform === 'win32' ? 'msedge' : 'chrome'),
    baseURL,
    locale: 'pt-BR',
    timezoneId: 'America/Sao_Paulo',
    trace: inCi ? 'on-first-retry' : 'retain-on-failure'
  },
  projects: [
    { name: 'login', testMatch: /.*\.setup\.ts/ },
    { name: 'telas', testMatch: /.*\.spec\.ts/, dependencies: ['login'] }
  ]
});
