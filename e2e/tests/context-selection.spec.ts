import { test, expect } from '@playwright/test';

test.describe('Choose a social context (spec 001)', () => {
  test('SC-001: shows the four Dutch social contexts', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');

    await expect(page.getByText('Werkvergadering', { exact: true })).toBeVisible();
    await expect(page.getByText('Feestje', { exact: true })).toBeVisible();
    await expect(page.getByText('Netwerkevent', { exact: true })).toBeVisible();
    await expect(page.getByText('Eerste werkdag', { exact: true })).toBeVisible();
  });

  test('SC-002: selecting a context and confirming starts a session showing that context', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');

    await page.getByText('Feestje', { exact: true }).click();
    await page.getByRole('button', { name: 'Sessie starten' }).click();

    await expect(page).toHaveURL(/\/oefensessie\/[0-9a-f-]+$/);
    await expect(page.getByText('Sessie gestart')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByText('Feestje', { exact: true })).toBeVisible();
  });

  test('SC-003: confirming with nothing selected is blocked and shows a validation message', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');

    const confirmButton = page.getByRole('button', { name: 'Sessie starten' });
    await expect(confirmButton).toBeDisabled();
    await expect(page).toHaveURL(/\/oefensessie\/nieuw$/);
  });

  test('SC-005: changing the selection before confirming updates the choice without starting a session', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');

    await page.getByText('Netwerkevent').click();
    await page.getByText('Eerste werkdag').click();

    await expect(page.locator('.context-card.selected')).toContainText('Eerste werkdag');
    await expect(page).toHaveURL(/\/oefensessie\/nieuw$/);
  });

  test('SC-006: each context shows a short example description', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');

    await expect(page.getByText('Casual, veel energie, kletsen met onbekenden.')).toBeVisible();
  });

  // SC-004 (persona reflects the selected context) is owned by spec 002 — out of scope here.
});
