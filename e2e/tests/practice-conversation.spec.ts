import { test, expect } from '@playwright/test';

async function startSession(page: import('@playwright/test').Page, contextLabel: string) {
  await page.goto('/oefensessie/nieuw');
  await page.getByText(contextLabel, { exact: true }).click();
  await page.getByRole('button', { name: 'Sessie starten' }).click();
  await expect(page).toHaveURL(/\/oefensessie\/[0-9a-f-]+$/);
  await expect(page.getByRole('button', { name: 'Vraag een hint' })).toBeVisible({ timeout: 20_000 });
}

test.describe('Have a practice conversation (spec 005)', () => {
  test('SC-001/SC-003: sending a message shows the user message and a persona reply in order', async ({ page }) => {
    await startSession(page, 'Werkvergadering');

    await page.getByPlaceholder('Typ je bericht...').fill('Hoi, hoe gaat het?');
    await page.getByRole('button', { name: 'Versturen' }).click();

    await expect(page.locator('.message--user').last()).toHaveText('Hoi, hoe gaat het?', { timeout: 20_000 });
    await expect(page.locator('.message--persona')).toHaveCount(1, { timeout: 20_000 });
  });

  test('SC-004: ending the session hides the composer and shows the ended notice', async ({ page }) => {
    await startSession(page, 'Netwerkevent');

    await page.getByRole('button', { name: 'Sessie beëindigen' }).click();

    await expect(page.getByText('De sessie is beëindigd.', { exact: false })).toBeVisible({ timeout: 20_000 });
    await expect(page.getByPlaceholder('Typ je bericht...')).toHaveCount(0);
  });

  test('SC-005/EC-4: a goodbye message ends the conversation naturally', async ({ page }) => {
    await startSession(page, 'Feestje');

    await page.getByPlaceholder('Typ je bericht...').fill('Oke, tot ziens!');
    await page.getByRole('button', { name: 'Versturen' }).click();

    await expect(page.locator('.message--persona')).toHaveCount(1, { timeout: 20_000 });
    await expect(page.getByText('De sessie is beëindigd.', { exact: false })).toBeVisible({ timeout: 20_000 });
  });

  test('SC-007: after ending, no composer or send affordance exists', async ({ page }) => {
    await startSession(page, 'Eerste werkdag');

    await page.getByRole('button', { name: 'Sessie beëindigen' }).click();
    await expect(page.getByText('De sessie is beëindigd.', { exact: false })).toBeVisible({ timeout: 20_000 });

    await expect(page.getByRole('button', { name: 'Versturen' })).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Sessie beëindigen' })).toHaveCount(0);
  });
});
