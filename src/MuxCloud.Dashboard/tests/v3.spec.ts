import { expect, test } from '@playwright/test';
import { machines, mockServer } from './mockServer';

// Mux 3.0.0 dashboard flows (P4.3): sign in with MFA and tenant selection, permission-driven navigation, the tenant
// switcher, the new tenancy and security pages, URL filter state, server sort, bulk actions, inline validation,
// per-panel retry, the polling fallback, and accessibility details.

test('sign in asks for an MFA code when the user has MFA on', async ({ page }) => {
  await mockServer(page, { authenticated: false });
  await page.goto('/login');
  await page.getByLabel('Email').fill('ada@example.com');
  await page.getByLabel('Password', { exact: true }).fill('with-mfa');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: 'Two-step sign-in' })).toBeVisible();
  await page.getByRole('button', { name: 'Verify' }).click();
  await expect(page.getByText('Enter a 6-digit code or a recovery code.')).toBeVisible();
  await page.getByLabel('Code').fill('000000');
  await page.getByRole('button', { name: 'Verify' }).click();
  await expect(page.getByRole('alert').filter({ hasText: 'That code is not right' })).toBeVisible();
  await page.getByLabel('Code').fill('123456');
  await page.getByRole('button', { name: 'Verify' }).click();
  await expect(page).toHaveURL(/\/machines$/);
});

test('sign in lets a user in several tenants choose one', async ({ page }) => {
  const server = await mockServer(page, { authenticated: false });
  await page.goto('/login');
  await page.getByLabel('Email').fill('teams@example.com');
  await page.getByLabel('Password', { exact: true }).fill('correct horse');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: 'Choose a team' })).toBeVisible();
  await page.getByRole('button', { name: /Analytical Engines/ }).click();
  await expect(page).toHaveURL(/\/machines$/);
  await expect(page.getByTestId('tenant-switcher')).toContainText('Analytical Engines');
  expect(server.requests).toContain('POST /v3.0/api/auth/tenant');
});

test('navigation follows GET /auth/permissions', async ({ page }) => {
  const server = await mockServer(page, { role: 'viewer', isAdmin: false, team: true });
  await page.goto('/machines');
  const nav = page.getByRole('navigation', { name: 'Main navigation' });
  await expect(nav.getByRole('link', { name: 'Members' })).toBeVisible();
  await expect(nav.getByRole('link', { name: 'Audit log' })).toHaveCount(0);
  await expect(nav.getByRole('link', { name: 'Request history' })).toHaveCount(0);
  await expect(nav.getByRole('link', { name: 'Users' })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Add a machine' })).toHaveCount(0);
  expect(server.requests).toContain('GET /v3.0/api/auth/permissions');
  await page.goto('/audit');
  await expect(page.getByRole('heading', { name: 'Not found' })).toBeVisible();
});

test('the tenant switcher lists tenants and switches the session', async ({ page }) => {
  const server = await mockServer(page);
  await page.goto('/machines');
  await page.getByRole('button', { name: 'Switch team' }).click();
  await page.getByRole('menuitemcheckbox', { name: /Analytical Engines/ }).click();
  await expect(page.getByTestId('tenant-switcher')).toContainText('Analytical Engines');
  await expect(page.getByText('Now working in Analytical Engines.')).toBeVisible();
  expect(server.requests).toContain('POST /v3.0/api/auth/tenant');
});

test('members: invite with inline validation, role change errors, and invitations', async ({ page }) => {
  await mockServer(page, { team: true });
  await page.goto('/team/members');
  await expect(page.getByRole('cell', { name: /Grace Hopper/ })).toBeVisible();
  await page.getByRole('button', { name: 'Invite someone' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Email').fill('not-an-email');
  await dialog.getByRole('button', { name: 'Send invitation' }).click();
  await expect(dialog.getByText('Enter an email address like name@example.com.')).toBeVisible();
  await dialog.getByLabel('Email').fill('taken@example.com');
  await dialog.getByRole('button', { name: 'Send invitation' }).click();
  await expect(dialog.getByRole('alert')).toContainText('That conflicts');
  await dialog.getByLabel('Email').fill('babbage@example.com');
  await dialog.getByLabel('Role').selectOption('viewer');
  await dialog.getByRole('button', { name: 'Send invitation' }).click();
  await expect(page.getByText('Invitation sent to babbage@example.com.')).toBeVisible();
  await expect(page.getByRole('cell', { name: 'charles@example.com' })).toBeVisible();
});

test('team settings: rename shows the server field error inline; create a team switches to it', async ({ page }) => {
  await mockServer(page, { team: true });
  await page.goto('/team/settings');
  const name = page.getByLabel('Name').first();
  await name.fill('');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('This field is required.').first()).toBeVisible();
  await page.goto('/team/settings?create=1');
  await expect(page.locator('#new-team-name')).toBeFocused();
  await page.locator('#new-team-name').fill('Lab');
  await page.getByRole('button', { name: 'Create team' }).click();
  await expect(page).toHaveURL(/\/team\/members$/);
});

test('credentials: create shows the secret once; bulk revoke', async ({ page }) => {
  await mockServer(page, { team: true });
  await page.goto('/account/credentials');
  await expect(page.getByRole('cell', { name: /CI deploy/ })).toBeVisible();
  await page.getByRole('button', { name: 'Create API key' }).first().click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Create API key' }).click();
  await expect(dialog.getByText('This field is required.')).toBeVisible();
  await dialog.getByLabel('Name').fill('Release bot');
  await dialog.getByRole('button', { name: 'Create API key' }).click();
  await expect(page.getByTestId('credential-secret')).toContainText('mcs_secret_value_shown_once_Wq7e');
  await page.getByRole('button', { name: 'I saved the secret key' }).click();
  await expect(page.getByRole('cell', { name: /Release bot/ })).toBeVisible();
  await page
    .getByRole('row', { name: /Release bot/ })
    .getByRole('checkbox')
    .check();
  await page
    .getByRole('region', { name: 'Actions for the selected rows' })
    .getByRole('button', { name: 'Revoke' })
    .click();
  await page.getByRole('dialog').getByRole('button', { name: 'Revoke' }).click();
  await expect(page.getByText('API key revoked.')).toBeVisible();
});

test('security: turn on MFA, with field errors, and see recovery codes once', async ({ page }) => {
  await mockServer(page);
  await page.goto('/account/security');
  await expect(page.getByTestId('mfa-panel')).toContainText('Off');
  await page.getByRole('button', { name: 'Turn on' }).click();
  let dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Continue' }).click();
  await expect(dialog.getByText('Enter your password.')).toBeVisible();
  await dialog.getByLabel('Password', { exact: true }).fill('wrong');
  await dialog.getByRole('button', { name: 'Continue' }).click();
  await expect(dialog.getByRole('alert')).toContainText('That email and password do not match.');
  await dialog.getByLabel('Password', { exact: true }).fill('correct horse');
  await dialog.getByRole('button', { name: 'Continue' }).click();
  dialog = page.getByRole('dialog');
  await expect(page.getByTestId('mfa-secret')).toContainText('JBSWY3DPEHPK3PXP');
  await dialog.getByLabel('Authenticator code').fill('000000');
  await dialog.getByRole('button', { name: 'Turn on' }).click();
  await expect(dialog.getByText('That code is not right')).toBeVisible();
  await dialog.getByLabel('Authenticator code').fill('123456');
  await dialog.getByRole('button', { name: 'Turn on' }).click();
  await expect(page.getByTestId('recovery-codes').locator('li')).toHaveCount(10);
  await page.getByRole('button', { name: 'I saved my codes' }).click();
  await expect(page.getByTestId('mfa-panel')).toContainText('On');
});

test('audit: filters live in the URL, rows open a detail view, and bulk delete', async ({ page }) => {
  const server = await mockServer(page, { team: true });
  await page.goto('/audit');
  await expect(page.getByRole('cell', { name: /Request denied/ })).toBeVisible();
  await page.getByLabel('Result').selectOption('denied');
  await expect(page).toHaveURL(/result=denied/);
  await expect(page.getByRole('cell', { name: /Sign in/ })).toHaveCount(0);
  await page.reload();
  await expect(page.getByLabel('Result')).toHaveValue('denied');
  expect(server.requests.some((r) => r.startsWith('GET /v3.0/api/audit?') && r.includes('result=denied'))).toBe(true);
  await page
    .getByRole('row', { name: /Request denied/ })
    .getByText('alan@example.com')
    .click();
  const detail = page.getByTestId('audit-detail');
  await expect(detail).toContainText('machines.manage');
  await expect(detail).toContainText('Denied: the role lacks the permission');
  await page.getByRole('button', { name: 'Close', exact: true }).click();
  await page
    .getByRole('row', { name: /Request denied/ })
    .getByRole('checkbox')
    .check();
  await page
    .getByRole('region', { name: 'Actions for the selected rows' })
    .getByRole('button', { name: 'Delete' })
    .click();
  await page.getByRole('dialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByText('Done for 1 item.')).toBeVisible();
});

test('machines: sorting goes to the server and filters persist in the URL', async ({ page }) => {
  const server = await mockServer(page);
  await page.goto('/machines');
  await page.getByRole('columnheader', { name: 'Name' }).getByRole('button').click();
  await expect(page).toHaveURL(/sort=name%3Aasc/);
  await expect
    .poll(() => server.requests.some((r) => r.includes('sortBy=name') && r.includes('sortDir=asc')))
    .toBe(true);
  await expect(page.getByRole('columnheader', { name: /Name/ })).toHaveAttribute('aria-sort', 'ascending');
  await page.getByLabel('Search').fill('studio');
  await expect(page).toHaveURL(/name=studio/);
  await page.reload();
  await expect(page.getByLabel('Search')).toHaveValue('studio');
  await expect(page.getByRole('row', { name: /travel-laptop/ })).toHaveCount(0);
});

test('every table header cell has a column scope', async ({ page }) => {
  await mockServer(page, { team: true });
  for (const route of ['/machines', '/team/members', '/audit', '/account/credentials']) {
    await page.goto(route);
    await page.waitForLoadState('networkidle');
    const unscoped = await page.locator('table.data thead th:not([scope="col"])').count();
    expect(unscoped, route).toBe(0);
  }
});

test('admin overview: a failed panel shows its own error and retries alone', async ({ page }) => {
  const server = await mockServer(page, { failPanels: ['stats'] });
  await page.goto('/admin');
  const banner = page.getByRole('alert').filter({ hasText: 'Could not load the service totals.' });
  await expect(banner).toBeVisible();
  await expect(banner).toContainText('Request ID: req_fail_1');
  await expect(page.getByText('Recent failures')).toBeVisible();
  const before = server.requests.filter((r) => r === 'GET /v3.0/api/admin/stats').length;
  await banner.getByRole('button', { name: 'Retry' }).click();
  await expect.poll(() => server.requests.filter((r) => r === 'GET /v3.0/api/admin/stats').length).toBe(before + 1);
});

test('lists poll while live updates are down', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-11-17T18:00:00Z') });
  const server = await mockServer(page, { dropEvents: true });
  await page.goto('/machines');
  await expect(page.getByRole('row', { name: /studio-mac/ })).toBeVisible();
  const lists = () => server.requests.filter((r) => r.startsWith('GET /v3.0/api/machines?')).length;
  const before = lists();
  await page.clock.fastForward(31_000);
  await expect.poll(lists).toBeGreaterThan(before);
});

test('reduced motion turns animations off', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await mockServer(page);
  await page.goto('/machines');
  const duration = await page.evaluate(() => {
    const el = document.createElement('span');
    el.className = 'spinner';
    document.body.appendChild(el);
    return getComputedStyle(el).animationDuration;
  });
  expect(parseFloat(duration)).toBeLessThan(0.001);
});

test('API Explorer offers enum parameters, builds bodies from schemas, and streams the response', async ({ page }) => {
  await mockServer(page);
  await page.goto('/admin/explorer');
  await page.getByLabel('Operation').selectOption('POST /v3.0/api/account/credentials');
  await expect(page.getByTestId('explorer-schemas')).toContainText('CredentialRequest');
  await expect(page.locator('#explorer-body')).toHaveValue(/"name": ""/);
  await page.getByLabel('Operation').selectOption('GET /v3.0/api/machines');
  await page.locator('#p-querysortBy').selectOption('name');
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.locator('.pill', { hasText: /^200$/ })).toBeVisible();
  await expect(page.locator('.code-block').first()).toContainText(machines[0].name);
});
