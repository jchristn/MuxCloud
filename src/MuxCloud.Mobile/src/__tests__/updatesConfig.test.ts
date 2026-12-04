import fs from 'fs';
import path from 'path';
import type { ConfigContext, ExpoConfig } from 'expo/config';

const root = path.join(__dirname, '..', '..');

// app.config.ts runs as a plain module here; withEntitlementsPlist is only applied for local-team builds.
// eslint-disable-next-line @typescript-eslint/no-require-imports
const buildConfig = require('../../app.config').default as (context: ConfigContext) => ExpoConfig;

describe('EAS Update configuration (README.md "Over-the-air updates")', () => {
  const config = buildConfig({ config: {}, projectRoot: root, staticConfigPath: null, packageJsonPath: null } as unknown as ConfigContext);
  const projectId = (config.extra as { eas?: { projectId?: string } }).eas?.projectId;

  it('points updates at the project and uses the fingerprint runtime policy', () => {
    expect(projectId).toBeTruthy();
    expect(config.updates?.url).toBe('https://u.expo.dev/' + projectId);
    expect(config.runtimeVersion).toEqual({ policy: 'fingerprint' });
    expect(config.plugins).toContain('expo-updates');
  });

  it('accepts only code-signed updates, with the committed certificate', () => {
    expect(config.updates?.codeSigningMetadata).toEqual({ keyid: 'main', alg: 'rsa-v1_5-sha256' });
    const certificate = config.updates?.codeSigningCertificate ?? '';
    expect(certificate).toBe('./certs/certificate.pem');
    expect(fs.readFileSync(path.join(root, certificate), 'utf8')).toContain('-----BEGIN CERTIFICATE-----');
  });

  it('gives every build profile its own update channel', () => {
    const eas = JSON.parse(fs.readFileSync(path.join(root, 'eas.json'), 'utf8')) as { build: Record<string, { channel?: string }> };
    const profiles = Object.keys(eas.build);
    expect(profiles.sort()).toEqual(['development', 'preview', 'production']);
    for (const name of profiles) expect([name, eas.build[name].channel]).toEqual([name, name]);
  });
});
