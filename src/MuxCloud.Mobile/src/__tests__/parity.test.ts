import fs from 'fs';
import path from 'path';

interface Feature {
  id: string;
  view: string;
  feature: string;
  status: 'implemented' | 'planned' | 'not-applicable';
  screen?: string;
  reason?: string;
  api?: string[];
}

const root = path.join(__dirname, '..', '..');
const manifest = JSON.parse(fs.readFileSync(path.join(root, 'parity.json'), 'utf8')) as { views: string[]; features: Feature[] };
const pagesDir = path.join(process.env.MUX_REPO ?? path.resolve(root, '..', '..', '..', 'Mux'), 'dashboard', 'src', 'pages');
const operations = new Set(
  (JSON.parse(fs.readFileSync(path.join(root, '..', 'vendor', 'mux-sdk', 'src', 'rest', 'generated', 'operations.json'), 'utf8')) as { operationId: string }[]).map((o) => o.operationId),
);

/** The React dashboard's views: one per route path in pages/index.tsx and pages/<area>/routes.tsx ("/" is home). */
function dashboardViews(): string[] {
  const files = [path.join(pagesDir, 'index.tsx'), ...fs.readdirSync(pagesDir).map((d) => path.join(pagesDir, d, 'routes.tsx'))].filter((f) => fs.existsSync(f));
  const views = new Set<string>();
  for (const file of files) for (const m of fs.readFileSync(file, 'utf8').matchAll(/path:\s*'(\/[a-z0-9-]*)'/g)) views.add(m[1] === '/' ? 'home' : m[1].slice(1));
  return [...views].sort();
}

describe('parity with the mux local dashboard', () => {
  it('has unique feature ids and only known statuses', () => {
    const ids = manifest.features.map((f) => f.id);
    expect(new Set(ids).size).toBe(ids.length);
    for (const f of manifest.features) expect(['implemented', 'planned', 'not-applicable']).toContain(f.status);
  });

  it('has nothing planned: every feature is implemented or justified (parity rule)', () => {
    expect(manifest.features.filter((f) => f.status === 'planned').map((f) => f.id)).toEqual([]);
  });

  it('points every implemented feature at a screen that exists', () => {
    const broken = manifest.features.filter((f) => f.status === 'implemented' && (!f.screen || !fs.existsSync(path.join(root, 'src', f.screen))));
    expect(broken.map((f) => f.id + ' -> ' + f.screen)).toEqual([]);
  });

  it('gives every not-applicable feature a reason', () => {
    expect(manifest.features.filter((f) => f.status === 'not-applicable' && !(f.reason && f.reason.length > 20)).map((f) => f.id)).toEqual([]);
  });

  it('names only @mux/sdk operations or WS frames in api', () => {
    const unknown = manifest.features.flatMap((f) => (f.api ?? []).filter((a) => !a.startsWith('WS ') && !operations.has(a)).map((a) => f.id + ': ' + a));
    expect(unknown).toEqual([]);
  });

  (fs.existsSync(pagesDir) ? it : it.skip)('covers every view of the live mux dashboard (needs the mux repository beside MuxCloud, or MUX_REPO)', () => {
    const views = dashboardViews();
    expect(views.length).toBeGreaterThan(10);
    const covered = new Set(manifest.features.map((f) => f.view));
    expect(views.filter((v) => !covered.has(v))).toEqual([]);
    expect(manifest.views).toEqual(views);
  });
});
