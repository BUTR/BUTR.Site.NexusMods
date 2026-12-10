import { test, expect } from '@playwright/test';

test('demo login to triage to mods', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();

  await expect(page).toHaveURL(/\/crash-reports$/);
  await expect(page.getByRole('heading', { name: 'Crash Reports' })).toBeVisible();
  await expect(page.getByText('Awaiting your triage')).toBeVisible();

  await page.getByRole('button', { name: 'List', exact: true }).click();
  await page.getByText('System.NullReferenceException').first().click();
  const peek = page.getByRole('complementary');
  await expect(peek).toBeVisible();
  await expect(peek.getByText('Involved modules')).toBeVisible();
  await page.getByRole('button', { name: 'Close' }).click();

  // href locator avoids matching "Exposed Mods" and "Involved Mods" in the sidebar.
  await page.locator('a[href="/mods"]').click();
  await expect(page).toHaveURL(/\/mods$/);
  await expect(page.getByText('Link a mod')).toBeVisible();
  await expect(page.getByText('No linked mods yet.')).toBeHidden();
  // The name cell also holds a rename control and the mod key, so match the name text itself.
  await expect(page.getByRole('rowheader').getByText('Harmony', { exact: true })).toBeVisible();
  await expect(page.getByRole('rowheader').getByText('ButterLib', { exact: true })).toBeVisible();
});

// A row opens on click or Enter, including a click on the exception name text.
test('crash reports: rows open on click and Enter', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();
  await expect(page).toHaveURL(/\/crash-reports$/);

  // Data must finish loading so the toolbar stops re-rendering before the view switch.
  await expect(page.getByText('System.NullReferenceException').first()).toBeVisible();
  await page.getByRole('button', { name: 'List', exact: true }).click();

  const peek = page.getByRole('complementary');
  await expect(peek).toBeHidden();

  await page.getByRole('row').nth(1).focus();
  await page.keyboard.press('Enter');
  await expect(peek).toBeVisible();

  // The filter affordances are separate controls and do not swallow the row click.
  await page.getByText('System.InvalidOperationException').first().click();
  await expect(peek).toBeVisible();
});

// The per-report list is the one view whose rows show the date being filtered on.
test('crash reports: a custom UTC date range filters the list', async ({ page }) => {
  const utcDay = (daysAgo: number) =>
    new Date(Date.now() - daysAgo * 86_400_000).toISOString().slice(0, 10);

  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();
  await expect(page.getByText('System.NullReferenceException').first()).toBeVisible();
  await page.getByRole('button', { name: 'List', exact: true }).click();

  // Date cells are found by format rather than column index.
  const dateCells = page.locator('tbody td').filter({ hasText: /^\d{4}-\d{2}-\d{2} \d{2}:\d{2}$/ });
  const before = await dateCells.count();
  expect(before).toBeGreaterThan(0);

  // Everything from 10 days ago up to and including 5 days ago.
  const from = utcDay(10);
  const to = utcDay(5);
  await page.getByRole('button', { name: /Date/ }).click();
  await page.getByLabel('From (UTC)').fill(from);
  await page.getByLabel('To (UTC)').fill(to);
  await expect(page.getByText(`${from} 00:00 → ${to} 23:59`)).toBeVisible();
  await page.getByRole('button', { name: 'Apply range' }).click();

  await expect(page.getByText(`${from} → ${to}`).first()).toBeVisible();
  await expect(page.getByRole('button', { name: 'Clear Date' })).toBeVisible();
  const days = await dateCells.allInnerTexts();
  expect(days.length).toBeGreaterThan(0);
  expect(days.length).toBeLessThan(before);
  for (const cell of days) {
    const day = cell.slice(0, 10);
    expect(day >= from && day <= to).toBe(true);
  }
});

// Demo mode is the offline path and must make no requests outside the app. The activity screen
// fetches Nexus Mods stats from staticstats.nexusmods.com directly, bypassing apiFetch.
test('demo mode makes no requests outside the app', async ({ page }) => {
  const external: string[] = [];
  page.on('request', (r) => {
    const url = r.url();
    if (
      !url.startsWith('http://localhost') &&
      !url.startsWith('data:') &&
      !url.startsWith('blob:')
    ) {
      external.push(url);
    }
  });

  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();
  await expect(page).toHaveURL(/\/crash-reports$/);

  for (const path of [
    '/crash-reports',
    '/mods',
    '/settings',
    '/profile',
    '/exposed-mods',
    '/distributed-by-others',
    '/statistics/exception-types',
    '/statistics/involved-mods',
  ]) {
    await page.goto(path);
    await page.waitForLoadState('networkidle');
  }

  // Selecting a mod triggers the one fetch that could reach the CDN.
  await page.goto('/statistics/nexusmods');
  await expect(page.locator('select').first().locator('option')).not.toHaveCount(1);
  await page.locator('select').first().selectOption({ index: 1 });
  await page.getByRole('button', { name: 'Monthly' }).click();
  await expect(page.getByText('Downloads').first()).toBeVisible();
  await page.waitForLoadState('networkidle');

  expect(external).toEqual([]);
});

test('theme toggle switches to dark', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();
  await expect(page).toHaveURL(/\/crash-reports$/);

  // The toggle cycles Light, Dark, System and names both the current and the next theme.
  await page.getByRole('button', { name: /switch to Dark/i }).click();
  await expect(page.locator('html')).toHaveClass(/butr-dark/);
});

test('anonymous is redirected from a protected route to login', async ({ page }) => {
  await page.goto('/mods');
  await expect(page).toHaveURL(/\/login/);
});

test('legacy crash-reports-viewer URL redirects', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Try the demo' }).click();
  await page.goto('/crash-reports-viewer');
  await expect(page).toHaveURL(/\/crash-reports$/);
});

// Staff screens are role-gated and reachable through the login screen's role buttons. Each must
// render rows, since Link Manager keys ManualLinkKind by exact casing.
test('demo can sign in as staff and the gated screens render', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));

  await page.goto('/login');
  await page.getByRole('button', { name: 'administrator', exact: true }).click();
  await expect(page).toHaveURL(/\/crash-reports$/);

  // Role-gated nav sections appear only for staff.
  await expect(page.getByRole('link', { name: /Link Manager/ })).toBeVisible();
  await expect(page.getByRole('link', { name: /Role Manager/ })).toBeVisible();

  await page.goto('/link-manager');
  await expect(page.getByText('3 active')).toBeVisible();
  await expect(page.getByText('User ↔ Mod').first()).toBeVisible();

  // The role must survive a full page reload or the staff nav disappears.
  await page.reload();
  await expect(page.getByRole('link', { name: /Link Manager/ })).toBeVisible();
  await expect(page.getByRole('link', { name: /Role Manager/ })).toBeVisible();
  await expect(page.getByText('3 active')).toBeVisible();

  await page.goto('/quartz-manager');
  await expect(page.getByText('CrashReportSearchReconciliationJob').first()).toBeVisible();

  await page.goto('/role-manager');
  await expect(page.getByText('Aragas').first()).toBeVisible();

  expect(errors).toEqual([]);
});
