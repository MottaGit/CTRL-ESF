import { expect, test, type Page } from '@playwright/test';
import { ACCOUNTS, uniqueName } from './contas';

test.use({ storageState: ACCOUNTS.coordinator.state });

/** Cria a tarefa pelo botao do topo e fecha a janela dela, que abre sozinha depois de criar. */
async function createTask(page: Page, title: string) {
  await page.goto('/tarefas?de=todas');
  await page.getByRole('button', { name: 'Nova tarefa' }).click();
  const form = page.getByRole('dialog', { name: 'Nova tarefa' });
  await form.getByLabel('Título').fill(title);
  await form.getByRole('button', { name: 'Criar tarefa' }).click();
  const task = page.getByRole('dialog', { name: title });
  await expect(task).toBeVisible();
  await task.getByRole('button', { name: 'Fechar' }).click();
  await expect(task).toBeHidden();
}

const findTask = async (page: Page, title: string) => {
  await page.getByRole('textbox', { name: 'Buscar tarefas' }).first().fill(title);
  return page.getByRole('region', { name: 'Tarefas' }).getByRole('listitem').filter({ hasText: title });
};

/**
 * Faz a acao e espera a API confirmar. A tela mostra o status novo antes de gravar: recarregar nesse intervalo cancela o
 * pedido, e o teste reprovaria de vez em quando.
 */
const savingStatus = (page: Page, action: () => Promise<void>) =>
  Promise.all([page.waitForResponse((response) => response.url().endsWith('/status') && response.ok()), action()]);

test('criar uma tarefa, concluir, desfazer e concluir de novo', async ({ page }) => {
  const title = uniqueName('Comprar tinta');
  await createTask(page, title);

  const row = await findTask(page, title);
  await savingStatus(page, () => row.getByRole('checkbox', { name: `Concluir "${title}"` }).check());
  await savingStatus(page, () => row.getByRole('button', { name: 'Desfazer' }).click());
  await expect(row.getByRole('checkbox', { name: `Concluir "${title}"` })).not.toBeChecked();

  await savingStatus(page, () => row.getByRole('checkbox', { name: `Concluir "${title}"` }).check());
  await expect(row.getByRole('button', { name: 'Desfazer' })).toBeVisible();

  // Ficou gravado: ao recarregar, sai das tarefas em aberto.
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'Tarefas' })).toBeVisible();
  await expect((await findTask(page, title))).toHaveCount(0);
});

test('duas pessoas na mesma tarefa: uma não desfaz o que a outra mudou', async ({ page, browser }) => {
  const title = uniqueName('Visitar a obra');
  await createTask(page, title);
  const row = await findTask(page, title);
  await expect(row).toBeVisible();

  // Outra pessoa, em outro navegador, conclui e muda o nome. A primeira tela continua com a copia antiga.
  const otherContext = await browser.newContext({ storageState: ACCOUNTS.volunteer.state });
  const other = await otherContext.newPage();
  await other.goto('/tarefas?de=todas');
  await (await findTask(other, title)).getByRole('button', { name: new RegExp(`^${title}`) }).click();
  const task = other.getByRole('dialog');
  await task.getByRole('button', { name: 'Título' }).click();
  await task.getByRole('textbox', { name: 'Título' }).fill(`${title} (feita)`);
  await task.getByRole('textbox', { name: 'Título' }).press('Enter');
  await expect(other.getByRole('dialog', { name: `${title} (feita)` })).toBeVisible();
  await savingStatus(other, () => task.getByRole('button', { name: 'Concluir', exact: true }).click());
  await expect(task.getByRole('button', { name: 'Concluir', exact: true })).toBeHidden();

  // Na tela antiga, a primeira pessoa marca como urgente pelo menu rapido.
  await row.hover();
  await row.getByRole('button', { name: /^Ações rápidas/ }).click();
  await page.getByRole('menu').getByLabel('Urgente').click();
  await expect(page.getByText('Marcada como urgente')).toBeVisible();

  // Continua concluida e com o nome novo, para as duas.
  await other.reload();
  const after = other.getByRole('dialog', { name: `${title} (feita)` });
  await expect(after).toBeVisible();
  await expect(after.getByLabel('Status da tarefa')).toContainText('Concluída');
  await otherContext.close();
});
