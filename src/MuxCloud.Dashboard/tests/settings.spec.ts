import { expect, test, type Page } from '@playwright/test';
import { mockServer } from './mockServer';
import { settingsResponse } from './settingsFixture';

interface SettingsMock {
  puts: Record<string, unknown>[];
  restarts: number;
}

/** Settings routes on top of the shared mock. `answer` decides each PUT's status and body. */
async function mockSettings(
  page: Page,
  initial: Record<string, unknown>,
  answer: (patch: Record<string, unknown>) => { status: number; body: unknown },
): Promise<SettingsMock> {
  const state: SettingsMock = { puts: [], restarts: 0 };
  await mockServer(page);
  await page.route('**/v3.0/api/admin/settings', async (route) => {
    if (route.request().method() === 'PUT') {
      const patch = route.request().postDataJSON() as Record<string, unknown>;
      state.puts.push(patch);
      const { status, body } = answer(patch);
      return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(body) });
    }
    return route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(initial) });
  });
  await page.route('**/v3.0/api/admin/restart', async (route) => {
    state.restarts++;
    return route.fulfill({ status: 202, contentType: 'application/json', body: '{"accepted":true}' });
  });
  return state;
}

test('the settings form edits live fields, keeps secrets, and sends only what changed', async ({ page }) => {
  const saved = settingsResponse();
  (saved.settings.auth as Record<string, unknown>).accessTokenMinutes = 30;
  const mock = await mockSettings(page, settingsResponse(), () => ({ status: 200, body: saved }));
  await page.goto('/admin/settings');

  await expect(page.getByRole('group', { name: 'Authentication' })).toBeVisible();
  const minutes = page.getByLabel('Access token lifetime (minutes)');
  await expect(minutes).toHaveValue('60');
  await expect(page.getByLabel('Node ID')).toBeDisabled();
  await expect(page.locator('[data-setting="server.nodeId"]')).toContainText('Set by environment');
  await expect(page.locator('[data-setting="server.nodeId"]')).toContainText('Set by MUXCLOUD_NODE_ID');
  await expect(page.locator('[data-setting="auth.accessTokenMinutes"]')).toContainText('Applies at once');
  await expect(page.locator('[data-setting="rest.port"]')).toContainText('Needs restart');
  await expect(page.getByLabel('Signing key')).toHaveValue('');
  await expect(page.getByLabel('Signing key')).toHaveAttribute('placeholder', 'Set. Leave empty to keep it.');
  await expect(page.getByRole('button', { name: 'Save' })).toBeDisabled();

  await minutes.fill('2');
  await expect(page.locator('[data-setting="auth.accessTokenMinutes"] .field-error')).toHaveText(
    'Enter a number from 5 to 1440.',
  );
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('Some settings are not valid.')).toBeVisible();
  expect(mock.puts).toHaveLength(0);

  await minutes.fill('30');
  await page.getByLabel('Require email verification').uncheck();
  await page.getByLabel('Mailgun API key').fill('key-new-456');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('Settings saved.')).toBeVisible();
  expect(mock.puts).toEqual([
    {
      auth: { accessTokenMinutes: 30, requireEmailVerification: false },
      email: { mailgun: { apiKey: 'key-new-456' } },
    },
  ]);
  await expect(minutes).toHaveValue('30');
  await expect(page.getByLabel('Mailgun API key')).toHaveValue('');
});

test('server field errors show next to their fields', async ({ page }) => {
  await mockSettings(page, settingsResponse(), () => ({
    status: 400,
    body: {
      code: 'ValidationFailed',
      requestId: 'req_settings',
      message: '2 settings are invalid.',
      errors: [
        { field: 'server.publicUrl', code: 'InvalidValue', message: 'server.publicUrl must be an absolute URL.' },
        { field: 'requestHistory.retentionDays', code: 'OutOfRange', message: 'out of range' },
      ],
    },
  }));
  await page.goto('/admin/settings');
  await page.getByLabel('Keep history (days)').fill('90');
  await page.getByLabel('Public URL').fill('https://cloud.example.com');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.locator('[data-setting="server.publicUrl"] .field-error')).toHaveText('This value is not valid.');
  await expect(page.locator('[data-setting="requestHistory.retentionDays"] .field-error')).toHaveText(
    'Enter a number from 1 to 3650.',
  );
  await expect(page.getByLabel('Public URL')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByText('Some settings are not valid.')).toBeVisible();
});

test('restart-mode changes are marked pending and the server can be restarted', async ({ page }) => {
  const after = settingsResponse({ pendingRestart: ['rest.port'] });
  after.fields = after.fields.map((x) => (x.path === 'rest.port' ? { ...x, pendingRestart: true } : x));
  (after.settings.rest as Record<string, unknown>).port = 9000;
  const mock = await mockSettings(page, settingsResponse(), () => ({ status: 200, body: after }));
  await page.goto('/admin/settings');
  await page.getByLabel('Port').fill('9000');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('Settings saved. Some changes take effect after a restart.')).toBeVisible();
  await expect(page.locator('[data-setting="rest.port"]')).toContainText('Restart pending');
  await expect(page.getByText('Some saved changes take effect after a restart.')).toBeVisible();

  await page.getByRole('button', { name: 'Restart server' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toContainText('Restart the server?');
  await dialog.getByRole('button', { name: 'Restart server' }).click();
  await expect(page.getByText('The server is restarting.')).toBeVisible();
  expect(mock.restarts).toBe(1);
});

test('a read-only settings file disables the form', async ({ page }) => {
  await mockSettings(page, settingsResponse({ writable: false, restartAvailable: false }), () => ({
    status: 409,
    body: { code: 'SettingsNotWritable', message: 'read only', requestId: 'req_settings' },
  }));
  await page.goto('/admin/settings');
  await expect(page.getByText('The settings file is read only or missing')).toBeVisible();
  await expect(page.getByLabel('Access token lifetime (minutes)')).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Save' })).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Restart server' })).toHaveCount(0);
});
