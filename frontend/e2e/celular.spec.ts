import { devices, expect, test } from '@playwright/test';
import { ACCOUNTS } from './contas';

const { defaultBrowserType: _browser, ...phone } = devices['Pixel 7'];
test.use({ ...phone, viewport: { width: 375, height: 812 }, storageState: ACCOUNTS.volunteer.state });

test('no celular: o "voltar" fecha a tarefa sem sair da lista, e nenhuma tela passa da largura', async ({ page }) => {
  await page.goto('/');
  const bar = page.getByRole('navigation', { name: 'Navegação principal' });
  await bar.getByRole('link', { name: 'Projetos' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Projetos' })).toBeVisible();
  await page.goto('/tarefas?de=todas');

  await page.getByRole('region', { name: 'Tarefas' }).getByRole('listitem').first().getByRole('button').first().click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page).toHaveURL(/tarefa=/);
  await page.goBack();
  await expect(page.getByRole('dialog')).toBeHidden();
  // A tela de antes era Projetos: se o "voltar" pulasse a lista, cairia la.
  await expect(page).toHaveURL(/\/tarefas\?de=todas$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Tarefas' })).toBeVisible();

  for (const path of ['/', '/projetos', '/tarefas?visao=quadro', '/agenda', '/voluntarios', '/relatorios', '/ajuda']) {
    await page.goto(path);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await page.waitForLoadState('networkidle');
    // clientWidth e a largura do aparelho; innerWidth cresce junto com a pagina que passa dela.
    const extra = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(extra, `${path} passa ${extra}px da largura da tela`).toBeLessThanOrEqual(0);
  }
});
