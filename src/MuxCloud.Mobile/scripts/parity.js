#!/usr/bin/env node
// Keeps parity.json in step with the mux local dashboard: the React app in the Mux repository. Reads its views (one per
// route path in dashboard/src/pages/index.tsx and dashboard/src/pages/*/routes.tsx; "/" is home) and, with --write,
// adds a planned entry for any view parity.json does not cover yet. The mux repository is found at $MUX_REPO or
// ../../../Mux (next to MuxCloud). Without it the script only reports.
const fs = require('fs');
const path = require('path');

const manifestPath = path.join(__dirname, '..', 'parity.json');
const muxRepo = process.env.MUX_REPO || path.resolve(__dirname, '..', '..', '..', '..', 'Mux');
const pagesDir = path.join(muxRepo, 'dashboard', 'src', 'pages');

/** The view names of the React dashboard, sorted, or null when the Mux repository is not there. */
function dashboardViews() {
  if (!fs.existsSync(pagesDir)) return null;
  const files = [path.join(pagesDir, 'index.tsx')];
  for (const entry of fs.readdirSync(pagesDir, { withFileTypes: true })) {
    const routes = path.join(pagesDir, entry.name, 'routes.tsx');
    if (entry.isDirectory() && fs.existsSync(routes)) files.push(routes);
  }
  const views = new Set();
  for (const file of files) {
    for (const m of fs.readFileSync(file, 'utf8').matchAll(/path:\s*'(\/[a-z0-9-]*)'/g)) views.add(m[1] === '/' ? 'home' : m[1].slice(1));
  }
  return [...views].sort();
}

const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
const views = dashboardViews();
if (!views) {
  console.log('Mux repository not found at ' + muxRepo + '; set MUX_REPO to check against the live dashboard.');
  process.exit(0);
}
const covered = new Set(manifest.features.map((f) => f.view));
const missing = views.filter((v) => !covered.has(v));
if (missing.length === 0) {
  console.log('parity.json covers all ' + views.length + ' dashboard views.');
  process.exit(0);
}
if (!process.argv.includes('--write')) {
  console.error('Dashboard views missing from parity.json: ' + missing.join(', '));
  process.exit(1);
}
for (const view of missing) {
  manifest.features.push({ id: view + '.view', view, feature: 'Dashboard view "' + view + '"', status: 'planned' });
}
manifest.views = [...new Set([...manifest.views, ...missing])].sort();
// One feature per line keeps the manifest short enough to read (and under the source size limit).
const features = manifest.features.map((f) => '    ' + JSON.stringify(f));
const text = ['{', '  "comment": ' + JSON.stringify(manifest.comment) + ',', '  "views": ' + JSON.stringify(manifest.views) + ',', '  "features": [', features.join(',\n'), '  ]', '}'];
fs.writeFileSync(manifestPath, text.join('\n') + '\n');
console.log('Added planned entries for: ' + missing.join(', '));
