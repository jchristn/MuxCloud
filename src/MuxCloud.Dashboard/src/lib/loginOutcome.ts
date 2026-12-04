import type { LoginResponse, MfaRequiredResponse, TenantSummary } from '../types';

/**
 * What a sign-in answer asks the client to do next (REST_API.md "POST /v3.0/api/auth/login"): finish with an MFA
 * code, pick a tenant, or nothing (signed in).
 */
export type LoginOutcome =
  | { kind: 'mfa'; mfaToken: string; expiresUtc: string }
  | { kind: 'tenant'; tenants: TenantSummary[]; selectionToken: string; expiresUtc?: string }
  | { kind: 'authenticated'; response: LoginResponse };

/** Classify a sign-in, MFA, or tenant-selection answer. */
export function loginOutcome(response: LoginResponse | MfaRequiredResponse): LoginOutcome {
  const mfa = response as MfaRequiredResponse;
  if (mfa.code === 'MfaRequired' && mfa.mfaToken) {
    return { kind: 'mfa', mfaToken: mfa.mfaToken, expiresUtc: mfa.expiresUtc };
  }
  const login = response as LoginResponse;
  if (login.status === 'tenant_selection_required' && login.tenantSelectionToken) {
    return {
      kind: 'tenant',
      tenants: login.tenants ?? [],
      selectionToken: login.tenantSelectionToken,
      expiresUtc: login.tenantSelectionExpiresUtc,
    };
  }
  return { kind: 'authenticated', response: login };
}
