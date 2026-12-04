import type { Credential } from '@dashboard/types';

/** The expiry choices offered when creating an API key: never, or a number of days. */
export const EXPIRY_CHOICES = ['never', '30', '90', '365'] as const;
export type ExpiryChoice = (typeof EXPIRY_CHOICES)[number];

/** The `expiresUtc` a create request sends: null for never, else that many days from now (ISO 8601 UTC). */
export function expiryFor(choice: ExpiryChoice, now: number = Date.now()): string | null {
  return choice === 'never' ? null : new Date(now + Number(choice) * 86_400_000).toISOString();
}

/** Whether a key still works: revoked wins over expired. */
export function credentialState(credential: Pick<Credential, 'revokedUtc' | 'expiresUtc'>, now: number = Date.now()): 'active' | 'revoked' | 'expired' {
  if (credential.revokedUtc) return 'revoked';
  if (credential.expiresUtc && Date.parse(credential.expiresUtc) <= now) return 'expired';
  return 'active';
}
