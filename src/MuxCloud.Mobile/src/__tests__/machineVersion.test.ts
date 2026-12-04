import { majorVersion, needsMuxUpdate } from '@/lib/machineVersion';
import { credentialState, expiryFor } from '@/lib/credentials';

describe('machine version (D9)', () => {
  it('reads the major version of mux version strings', () => {
    expect(majorVersion('3.0.0')).toBe(3);
    expect(majorVersion('v2.1.4')).toBe(2);
    expect(majorVersion('3.0.0-alpha.2')).toBe(3);
    expect(majorVersion('10')).toBe(10);
    expect(majorVersion('')).toBeNull();
    expect(majorVersion(undefined)).toBeNull();
    expect(majorVersion('dev')).toBeNull();
  });

  it('flags a machine on mux 2.x or tunnel protocol below 3, and nothing it cannot tell', () => {
    expect(needsMuxUpdate({ muxVersion: '2.1.0' })).toBe(true);
    expect(needsMuxUpdate({ muxVersion: undefined, protocolVersion: 1 })).toBe(true);
    expect(needsMuxUpdate({ muxVersion: '3.0.0', protocolVersion: 3 })).toBe(false);
    expect(needsMuxUpdate({ muxVersion: '3.1.0-beta' })).toBe(false);
    expect(needsMuxUpdate({})).toBe(false);
    expect(needsMuxUpdate({ muxVersion: 'dev', protocolVersion: 0 })).toBe(false);
  });
});

describe('API key helpers', () => {
  it('sends no expiry for never and a whole number of days otherwise', () => {
    const now = Date.parse('2026-12-04T00:00:00Z');
    expect(expiryFor('never', now)).toBeNull();
    expect(expiryFor('30', now)).toBe('2027-01-03T00:00:00.000Z');
  });

  it('reports revoked before expired', () => {
    const now = Date.parse('2026-12-04T00:00:00Z');
    expect(credentialState({ revokedUtc: null, expiresUtc: null }, now)).toBe('active');
    expect(credentialState({ revokedUtc: null, expiresUtc: '2026-12-01T00:00:00Z' }, now)).toBe('expired');
    expect(credentialState({ revokedUtc: '2026-11-01T00:00:00Z', expiresUtc: '2026-12-01T00:00:00Z' }, now)).toBe('revoked');
  });
});
