import { expect, test } from '@playwright/test';
import { ACCOUNTS } from './contas';

// Sem o service worker, que responderia pela rede e deixaria a demora de baixo sem efeito.
test.use({ storageState: ACCOUNTS.coordinator.state, serviceWorkers: 'block' });

test('com a rede lenta, clicar em outra tela logo depois de abrir a primeira não perde o clique', async ({ page }) => {
  await page.route(/TasksPage[^/]*\.(js|tsx)/, async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 1500));
    await route.continue();
  });
  await page.goto('/');
  const menu = page.getByRole('navigation', { name: 'Seções' });

  // Digitar na busca grava o endereco 300 ms depois: com a pessoa ja a caminho de Tarefas, isso a trazia de volta.
  await menu.getByRole('link', { name: 'Projetos' }).click();
  await page.getByRole('textbox', { name: /^Buscar projeto/ }).first().fill('horta');
  await menu.getByRole('link', { name: 'Tarefas' }).click();

  await expect(page.getByRole('heading', { level: 1, name: 'Tarefas' })).toBeVisible();
  await expect(page).toHaveURL(/\/tarefas/);
});
