import { test, expect } from '@playwright/test';

async function login(page, admin = false) {
  await page.goto(admin ? '/admin/login' : '/login');
  await page.locator('input[name=code]').fill('123456');
  await page.getByRole('button', { name: 'Belépés a mintafelületre' }).click();
  await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
}
async function reset(page) {
  await page.goto('/account');
  await expect(page.locator('.portal[data-ready=true]')).toBeVisible();
  await page.getByText('Világba lépés szimulálása', { exact: true }).click();
  await page.getByRole('button', { name: 'Saját dummy állapot visszaállítása' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'alaphelyzetbe' })).toBeVisible();
}

test('player identity, daily human proof and account-wide reward', async ({ page }) => {
  await login(page); await reset(page);
  await expect(page.getByRole('link', { name: 'Karakterkezelés', exact: true })).toHaveCount(0);
  const claim = page.getByRole('button', { name: '1 SHARD átvétele' });
  await expect(claim).toBeDisabled();
  await page.getByLabel('Mai aktivitási bizonyíték').selectOption('bot');
  await expect(claim).toBeDisabled();
  await page.getByLabel('Mai aktivitási bizonyíték').selectOption('human');
  await expect(claim).toBeEnabled(); await claim.click();
  await expect(page.locator('.amount')).toHaveText('25 SHARD');
  await expect(claim).toBeDisabled();
  await page.getByRole('combobox', { name: 'Realm', exact: true }).selectOption('test');
  await expect(page.locator('.amount')).toHaveText('25 SHARD');
  await expect(page.getByText('Aurielle', { exact: true })).toBeVisible();
  await page.goto('/admin/characters');
  await expect(page).toHaveURL(/\/admin\/login/);
  await expect(page.getByRole('combobox', { name: /Karakter keresése/ })).toHaveCount(0);
});

test('dummy top-up keeps integers beyond JavaScript precision', async ({ page }) => {
  await login(page); await reset(page); await page.getByRole('link', { name: 'Pénztárca', exact: true }).click();
  await page.getByLabel('SHARD mennyisége').fill('0');
  await page.getByRole('button', { name: 'SHARD hozzáadása' }).click();
  await expect(page.getByText('Pozitív egész számot adj meg.', { exact: true })).toBeVisible();
  await page.getByLabel('SHARD mennyisége').fill('9007199254740993');
  await page.getByRole('button', { name: 'SHARD hozzáadása' }).click();
  await expect(page.getByRole('button', { name: 'Jóváírva', exact: true })).toBeDisabled();
  await expect.poll(async () => (await page.locator('.summary-grid > div').last().innerText()).replace(/\D/g, '')).toBe('9007199254741017');
});

test('FastForward profile invalidates quote; unknown fulfillment retains its hold', async ({ page }) => {
  await login(page); await reset(page); await page.getByRole('link', { name: 'Szolgáltatások', exact: true }).first().click();
  await page.getByRole('combobox', { name: 'FastForward mód', exact: true }).selectOption('prepare');
  await page.getByRole('combobox',{name:'Class',exact:true}).selectOption('mage');await expect(page.getByRole('combobox',{name:'Spec',exact:true})).toHaveValue('Arcane');await page.getByRole('combobox',{name:'Class',exact:true}).selectOption('death-knight');await expect(page.getByRole('combobox',{name:'Spec',exact:true})).toHaveValue('Blood tank');await page.getByRole('combobox', { name: 'Class', exact: true }).selectOption('druid');await expect(page.getByRole('combobox',{name:'Spec',exact:true})).toHaveValue('Balance');
  await expect(page.getByRole('combobox', { name: 'Spec', exact: true }).locator('option')).toHaveText(['Balance', 'Feral Cat', 'Feral Bear', 'Restoration']);
  await page.getByRole('combobox', { name: 'Célszint', exact: true }).selectOption('60');
  await expect(page.getByRole('combobox', { name: 'Gearkészlet', exact: true }).locator('option[value=heroic]')).toBeDisabled();
  await page.getByRole('button', { name: 'Tételes ajánlat kérése' }).click();
  await expect(page.locator('#quote-panel')).toBeVisible();
  await page.getByRole('combobox', { name: 'Spec', exact: true }).selectOption('Restoration');
  await expect(page.locator('#quote-panel')).toHaveCount(0);
  await page.getByRole('button', { name: 'Tételes ajánlat kérése' }).click();
  await page.getByLabel('A célt, a csomagot és a teljes árat ellenőriztem.').check();
  await page.getByRole('button', { name: 'SHARD foglalása és indítás' }).click();
  await expect(page).toHaveURL(/\/orders$/);
  await expect(page.locator('.order')).toHaveCount(1);
  await page.getByRole('button', { name: 'Bizonytalan válasz szimulálása' }).click();
  await expect(page.locator('.order .tag')).toHaveText('Eredmény egyeztetésre vár');
  await page.getByRole('button', { name: 'Eredeti állapot frissítése' }).click();
  await expect(page.locator('.order .tag')).toHaveText('Eredmény egyeztetésre vár');
  await page.getByRole('link', { name: 'Pénztárca', exact: true }).click();
  await expect(page.locator('.summary-grid > div').nth(1)).toHaveText('Foglalt10 SHARD');
  await expect(page.locator('.summary-grid > div').last()).toHaveText('Összesen24 SHARD');
});

test('Store categories, Trade full character manifest and profession guard', async ({ page }) => {
  await login(page); await reset(page); await page.getByRole('link', { name: 'Store · tárgybolt', exact: true }).click();
  await page.getByRole('button', { name: 'Petek', exact: true }).click();
  await expect(page.locator('.auction-table tbody tr')).toHaveCount(2);
  await page.getByRole('link', { name: 'Trade · játékospiac', exact: true }).click();
  await page.getByRole('combobox', { name: 'Kategória', exact: true }).selectOption('character');
  await page.getByRole('button', { name: /Részletek|Előnézet/ }).first().click();
  await expect(page.locator('.trade-manifest li')).toHaveCount(6);
  await expect(page.locator('.trade-manifest')).toContainText('SHARD-wallet');
  await expect(page.locator('.trade-manifest')).toContainText('minden minőség, kötött tárgyakkal együtt');
  await page.getByRole('link', { name: 'Szolgáltatások', exact: true }).first().click();
  await page.getByRole('combobox', { name: 'Szolgáltatás', exact: true }).selectOption('profession');
  await page.getByRole('combobox', { name: 'Szakma', exact: true }).selectOption('blacksmith');
  await page.getByRole('button', { name: 'Tételes ajánlat kérése' }).click();
  await expect(page.getByRole('alert')).toContainText('Mindkét főszakmahely foglalt');
  await expect(page.locator('#quote-panel')).toHaveCount(0);
});

test('admin autocomplete exact target and preview invalidation', async ({ page }) => {
  await login(page, true);
  await page.getByRole('link', { name: 'Karakterkezelés', exact: true }).click();
  const search = page.getByRole('combobox', { name: /Karakter keresése/ });
  await search.fill('Test'); await expect(page.getByRole('option', { name: /Testpal/ })).toBeVisible();
  await search.press('ArrowDown'); await search.press('Enter');
  await page.getByLabel('Adminisztrátori indok').fill('UI skeleton ellenőrzés');
  await page.getByRole('combobox', { name: 'Művelet', exact: true }).selectOption('ff');
  await page.getByRole('button', { name: 'FastForward művelet ellenőrzése' }).click();
  await expect(page.getByRole('button', { name: 'Mintaművelet végrehajtása' })).toBeVisible();
  await search.fill('Frost');
  await expect(page.getByRole('button', { name: 'Mintaművelet végrehajtása' })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'FastForward művelet ellenőrzése' })).toBeDisabled();
  await search.fill('Test'); await page.getByRole('option', { name: /Testpal/ }).click();
  await page.getByRole('button', { name: 'FastForward művelet ellenőrzése' }).click();
  await page.getByRole('button', { name: 'Mintaművelet végrehajtása' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Dummy FF job rögzítve' })).toBeVisible();
});

test('all three templates fit five viewport widths', async ({ page }) => {
  await login(page); await page.getByRole('link', { name: 'Store · tárgybolt', exact: true }).click();
  for (const theme of ['dalaran', 'icecrown', 'chronicle']) {
    await page.getByText('Megjelenés és mintaadatok', { exact: true }).click();
    await page.getByRole('combobox', { name: 'Sablon', exact: true }).selectOption(theme);
    await page.getByText('Megjelenés és mintaadatok', { exact: true }).click();
    for (const width of [320, 390, 768, 1024, 1440]) {
      await page.setViewportSize({ width, height: 900 });
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
    }
    await page.screenshot({ path: `artifacts/${theme}-desktop.png`, fullPage: true });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: `artifacts/${theme}-mobile.png`, fullPage: true });
  }
});
