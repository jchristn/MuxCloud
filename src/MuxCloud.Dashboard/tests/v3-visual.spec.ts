import { existsSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';
import { mockServer, now } from './mockServer';

// Screenshot baselines for the 3.0.0 pages at three widths in both themes (P4.3 visual QA). Baselines are per
// platform (`*-chromium-<platform>.png` beside this file); a platform without baselines skips the comparison until
// they are generated with `npx playwright test tests/v3-visual.spec.ts --update-snapshots`.

const VIEWPORTS = [
  { name: 'desktop', width: 1280, height: 860 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'mobile', width: 390, height: 844 },
];
const THEMES = ['light', 'dark'] as const;
const ROUTES = [
  '/team/members',
  '/team/roles',
  '/team/settings',
  '/invitations',
  '/account/credentials',
  '/account/security',
  '/audit',
  '/admin/credentials',
];

const name = (route: string, viewport: string, theme: string) =>
  'v3' + route.replace(/\//g, '-') + '-' + viewport + '-' + theme + '.png';

async function settle(page: Page) {
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
}

for (const viewport of VIEWPORTS) {
  for (const theme of THEMES) {
    test(`3.0.0 pages at ${viewport.name} in ${theme}`, async ({ page }, info) => {
      await page.clock.setFixedTime(now);
      await page.setViewportSize({ width: viewport.width, height: viewport.height });
      await page.addInitScript((t) => localStorage.setItem('muxcloud.theme', t), theme);
      await mockServer(page, { team: true });
      for (const route of ROUTES) {
        await page.goto(route);
        await settle(page);
        await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
        expect(overflow, route + ' scrolls horizontally').toBeLessThanOrEqual(0);
        const file = name(route, viewport.name, theme);
        if (!existsSync(info.snapshotPath(file)) && info.config.updateSnapshots === 'none') continue;
        if (!existsSync(info.snapshotPath(file)) && process.env.CI) continue;
        await expect(page).toHaveScreenshot(file, { fullPage: true, maxDiffPixelRatio: 0.01 });
      }
    });

    test(`sign-in steps at ${viewport.name} in ${theme}`, async ({ page }, info) => {
      await page.clock.setFixedTime(now);
      await page.setViewportSize({ width: viewport.width, height: viewport.height });
      await page.addInitScript((t) => localStorage.setItem('muxcloud.theme', t), theme);
      await mockServer(page, { authenticated: false });
      for (const [email, password, step] of [
        ['ada@example.com', 'with-mfa', 'mfa'],
        ['teams@example.com', 'correct horse', 'tenant'],
      ]) {
        await page.goto('/login');
        await page.getByLabel('Email').fill(email);
        await page.getByLabel('Password', { exact: true }).fill(password);
        await page.getByRole('button', { name: 'Sign in' }).click();
        await expect(page.getByTestId(step + '-step')).toBeVisible();
        await settle(page);
        const file = name('/login-' + step, viewport.name, theme);
        if (!existsSync(info.snapshotPath(file)) && (info.config.updateSnapshots === 'none' || process.env.CI))
          continue;
        await expect(page).toHaveScreenshot(file, { fullPage: true, maxDiffPixelRatio: 0.01 });
      }
    });
  }
}
