import { expect, test } from '@playwright/test';
import { ACCOUNTS, acceptTermsIfAsked, signIn } from './contas';

test('entrar: senha errada avisa, senha certa abre a tela pedida e sair pede o login de novo', async ({ page }) => {
  // Link direto sem estar logado: pede o login e depois abre a tela pedida.
  await page.goto('/tarefas');
  await expect(page.getByRole('heading', { name: 'Entrar na plataforma' })).toBeVisible();

  await signIn(page, ACCOUNTS.volunteer.email, 'senha-errada');
  // "alert": o leitor de tela le a mensagem em voz alta assim que ela aparece.
  await expect(page.getByRole('alert')).toHaveText('E-mail ou senha incorretos.');
  await expect(page.getByRole('heading', { name: 'Entrar na plataforma' })).toBeVisible();

  await signIn(page, ACCOUNTS.volunteer.email);
  await acceptTermsIfAsked(page);
  await expect(page.getByRole('heading', { level: 1, name: 'Tarefas' })).toBeVisible();

  await page.getByRole('button', { name: 'Menu da conta' }).click();
  await page.getByRole('menuitem', { name: 'Sair' }).click();
  await expect(page.getByRole('heading', { name: 'Entrar na plataforma' })).toBeVisible();
  await page.goto('/projetos');
  await expect(page.getByRole('heading', { name: 'Entrar na plataforma' })).toBeVisible();
});
