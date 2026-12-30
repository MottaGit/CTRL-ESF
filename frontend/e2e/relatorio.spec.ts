import { readFile } from 'node:fs/promises';
import { expect, test } from '@playwright/test';
import { ACCOUNTS } from './contas';

test.use({ storageState: ACCOUNTS.coordinator.state });

test('gerar o relatório em PDF: fica pronto e baixa sozinho', async ({ page }) => {
  await page.goto('/relatorios?formato=completo');
  const panel = page.getByRole('complementary', { name: 'Seu relatório' });
  await expect(panel.getByText(/^\d+ projetos?$/)).toBeVisible();

  // Montado em segundo plano na API: a tela espera a fila e baixa.
  const downloading = page.waitForEvent('download', { timeout: 40_000 });
  await panel.getByRole('button', { name: 'Gerar PDF' }).click();
  const download = await downloading;

  expect(download.suggestedFilename()).toMatch(/\.pdf$/);
  const content = await readFile(await download.path());
  expect(content.subarray(0, 5).toString()).toBe('%PDF-');
  expect(content.length).toBeGreaterThan(20_000);
  await expect(page.getByText(/^Relatório gerado:/)).toBeVisible();
});
