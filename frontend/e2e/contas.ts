import { expect, type Page } from '@playwright/test';

/** Contas criadas pelo DbSeeder num banco vazio (as mesmas de components/access/DemoAccounts.tsx). */
export const ACCOUNTS = {
  coordinator: { name: 'Ana Aumond', email: 'ana.aumond@esf.org.br', state: 'e2e/.sessoes/coordenacao.json' },
  volunteer: { name: 'Fausto da Silva', email: 'fausto.silva@esf.org.br', state: 'e2e/.sessoes/voluntario.json' }
};

const PASSWORD = process.env.SEED_DEMO_PASSWORD || 'Esf@2026';

export async function signIn(page: Page, email: string, password = PASSWORD) {
  await page.getByLabel('E-mail').fill(email);
  await page.getByRole('textbox', { name: 'Senha' }).fill(password);
  await page.getByRole('button', { name: 'Entrar', exact: true }).click();
}

/** No primeiro acesso a plataforma pede o aceite da politica; depois de aceito, a janela nao aparece mais. */
export async function acceptTermsIfAsked(page: Page) {
  const home = page.getByRole('navigation').first();
  await expect(home).toBeVisible();
  const accept = page.getByRole('button', { name: 'Aceitar e continuar' });
  if (!(await accept.isVisible())) return;
  await page.getByLabel(/Li e aceito a política/).check();
  await accept.click();
  await expect(accept).toBeHidden();
}

/** Nome que nenhum outro teste (nem a rodada anterior, no mesmo banco) usa. */
export const uniqueName = (text: string) => `${text} ${Date.now().toString(36)}${Math.floor(Math.random() * 1000)}`;
