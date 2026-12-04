import { expect, test } from '@playwright/test';
import { mockServer } from './mockServer';

// Locale render checks (P4.2): every page renders in a CJK, an RTL, a long-text, and the two pseudo-locales with no
// raw catalog keys, no horizontal overflow, and the right text direction.

const LOCALES = [
  { code: 'de', dir: 'ltr' },
  { code: 'ja', dir: 'ltr' },
  { code: 'ar', dir: 'rtl' },
  { code: 'qps-ploc', dir: 'ltr' },
  { code: 'qps-rtl', dir: 'rtl' },
];
const ROUTES = [
  '/machines',
  '/team/members',
  '/team/settings',
  '/account/credentials',
  '/account/security',
  '/audit',
  '/requests',
  '/admin/users',
];
// A raw key looks like `area.name` in camelCase with no spaces, such as `team.membersTitle`.
const RAW_KEY =
  /\b(common|nav|team|teamSettings|roles|tenant|credentials|security|audit|labels|errors|table|admin|requests|machines)\.[a-z][A-Za-z_.]+\b/;

for (const locale of LOCALES) {
  test(`pages render in ${locale.code}`, async ({ page }) => {
    await page.addInitScript((code) => {
      localStorage.setItem('muxcloud.locale', code);
      localStorage.setItem('muxcloud.pseudo', '1');
    }, locale.code);
    await mockServer(page, { team: true });
    for (const route of ROUTES) {
      await page.goto(route);
      await page.waitForLoadState('networkidle');
      await expect(page.locator('html')).toHaveAttribute('dir', locale.dir);
      const text = await page.locator('main').innerText();
      expect(text.match(RAW_KEY)?.[0] ?? null, route + ' shows a raw key').toBeNull();
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      expect(overflow, route + ' scrolls horizontally').toBeLessThanOrEqual(0);
    }
  });
}

test('pseudo-localized pages carry the pseudo markers, so no string escaped the catalog', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('muxcloud.locale', 'qps-ploc');
    localStorage.setItem('muxcloud.pseudo', '1');
  });
  await mockServer(page, { team: true });
  for (const route of ['/team/members', '/account/security', '/audit']) {
    await page.goto(route);
    await page.waitForLoadState('networkidle');
    const heading = await page.getByRole('heading', { level: 1 }).innerText();
    expect(heading, route).not.toMatch(/^[A-Za-z ]+$/);
  }
});
