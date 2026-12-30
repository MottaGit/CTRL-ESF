import { expect, test } from '@playwright/test';
import { ACCOUNTS, uniqueName } from './contas';

test.use({ storageState: ACCOUNTS.coordinator.state });

const PROJECT = 'Horta Comunitária Vila Farrapos';

test('registrar andamento no projeto, e outra pessoa do núcleo vê', async ({ page, browser }) => {
  const text = uniqueName('Mutirão de plantio com a comunidade');
  await page.goto('/projetos');
  await page.getByRole('link', { name: new RegExp(PROJECT) }).first().click();
  await expect(page.getByRole('heading', { level: 1 })).toContainText(PROJECT);

  await page.getByRole('button', { name: /Registrar andamento…/ }).click();
  await page.getByRole('textbox', { name: 'Registrar andamento' }).fill(text);
  await page.getByRole('button', { name: 'Publicar registro' }).click();
  // Primeiro o editor fecha: enquanto esta aberto, o texto que aparece na tela e o dele, nao o publicado.
  await expect(page.getByRole('button', { name: 'Publicar registro' })).toBeHidden();
  await expect(page.getByText(text)).toBeVisible();

  const otherContext = await browser.newContext({ storageState: ACCOUNTS.volunteer.state });
  const other = await otherContext.newPage();
  await other.goto(page.url());
  await expect(other.getByText(text)).toBeVisible();
  await otherContext.close();
});
