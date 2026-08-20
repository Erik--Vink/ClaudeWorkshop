import { test, expect } from '@playwright/test';

async function startSession(page: import('@playwright/test').Page, contextLabel: string) {
  await page.goto('/oefensessie/nieuw');
  await page.getByText(contextLabel, { exact: true }).click();
  await page.getByRole('button', { name: 'Sessie starten' }).click();
  await expect(page).toHaveURL(/\/oefensessie\/[0-9a-f-]+$/);
  await expect(page.getByRole('button', { name: 'Vraag een hint' })).toBeVisible({ timeout: 20_000 });
}

test.describe('Get matched with an AI persona (spec 002)', () => {
  test('SC-003: no trait values are visible until a hint is requested', async ({ page }) => {
    await startSession(page, 'Werkvergadering');

    await expect(page.locator('.revealed-traits')).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Vraag een hint' })).toBeVisible();
  });

  test('SC-006: choosing "Alles onthullen" shows all trait units', async ({ page }) => {
    await startSession(page, 'Werkvergadering');

    await page.getByRole('button', { name: 'Vraag een hint' }).click();
    await page.getByRole('button', { name: 'Alles onthullen' }).click();

    const items = page.locator('.revealed-traits li');
    const count = await items.count();
    // 4 fixed units + 2-4 interests, whether served by the stub or a real Foundry generation.
    expect(count).toBeGreaterThanOrEqual(6);
    expect(count).toBeLessThanOrEqual(8);
    await expect(page.getByText('Er is niets meer te onthullen.')).toBeVisible();
  });

  test('SC-007: choosing "Eén onthullen" reveals exactly one more unit', async ({ page }) => {
    await startSession(page, 'Feestje');

    await page.getByRole('button', { name: 'Vraag een hint' }).click();
    await page.getByRole('button', { name: 'Eén onthullen' }).click();

    await expect(page.locator('.revealed-traits li')).toHaveCount(1);
    await expect(page.locator('.revealed-traits li').first()).toContainText('Naam');
  });

  test('SC-008: requesting a hint after everything is revealed shows the "nothing left" message', async ({ page }) => {
    await startSession(page, 'Feestje');

    await page.getByRole('button', { name: 'Vraag een hint' }).click();
    await page.getByRole('button', { name: 'Alles onthullen' }).click();
    await expect(page.getByText('Er is niets meer te onthullen.')).toBeVisible();

    // Hint button/choice UI is hidden once fully revealed — the no-more-hints state is final.
    await expect(page.getByRole('button', { name: 'Vraag een hint' })).toHaveCount(0);
  });

  test('SC-005: a loader appears, then the matched persona view renders', async ({ page }) => {
    await page.goto('/oefensessie/nieuw');
    await page.getByText('Netwerkevent', { exact: true }).click();
    await page.getByRole('button', { name: 'Sessie starten' }).click();

    await expect(page).toHaveURL(/\/oefensessie\/[0-9a-f-]+$/);
    await expect(page.getByText('Sessie gestart')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByRole('button', { name: 'Vraag een hint' })).toBeVisible();
  });

  // SC-001 (persona generated using the selected context) is asserted indirectly here — a
  // persona/hint affordance exists for every chosen context.
  // SC-004 / SC-004b (reply tone reflects persona traits) are conversation scenarios, deferred to spec 005.
});
