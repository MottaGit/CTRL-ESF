import { test as setup } from '@playwright/test';
import { ACCOUNTS, acceptTermsIfAsked, signIn } from './contas';

// Entra uma vez com cada conta e guarda a sessao: os outros testes ja comecam logados.
for (const account of Object.values(ACCOUNTS)) {
  setup(`entrar como ${account.name}`, async ({ page }) => {
    await page.goto('/entrar');
    await signIn(page, account.email);
    await acceptTermsIfAsked(page);
    await page.context().storageState({ path: account.state });
  });
}
