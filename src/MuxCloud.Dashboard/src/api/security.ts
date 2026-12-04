import type { ApiClient } from './client';
import type {
  AdminCredentialQuery,
  Credential,
  CredentialCreated,
  CredentialRequest,
  MfaEnrollment,
  MfaStatus,
  Page,
  PageQuery,
  RecoveryCodes,
} from '../types';

const credentials = '/v3.0/api/account/credentials';
const mfa = '/v3.0/api/account/mfa';
const enc = encodeURIComponent;

/** API key credentials (REST_API.md "API key credentials"): the caller's own, in the session's tenant. */
export const credentialsApi = {
  list: (c: ApiClient, query?: PageQuery) => c.get<Page<Credential>>(credentials, { query }),
  get: (c: ApiClient, id: string) => c.get<Credential>(credentials + '/' + enc(id)),
  /** The answer carries the secret key, shown only once. */
  create: (c: ApiClient, request: CredentialRequest) => c.post<CredentialCreated>(credentials, request),
  revoke: (c: ApiClient, id: string) => c.delete<null>(credentials + '/' + enc(id)),
  /** System administrators: every tenant's credentials. */
  adminList: (c: ApiClient, query?: AdminCredentialQuery) =>
    c.get<Page<Credential>>('/v3.0/api/admin/credentials', { query }),
  adminRevoke: (c: ApiClient, id: string) => c.delete<null>('/v3.0/api/admin/credentials/' + enc(id)),
};

/** Multi-factor authentication (REST_API.md "Multi-factor authentication"). Sessions only. */
export const mfaApi = {
  status: (c: ApiClient) => c.get<MfaStatus>(mfa),
  /** Password confirmed; returns the secret and otpauth URI, shown once. */
  enroll: (c: ApiClient, password: string) => c.post<MfaEnrollment>(mfa + '/enroll', { password }),
  /** A current code turns MFA on and returns ten recovery codes, shown once. */
  confirm: (c: ApiClient, code: string) => c.post<RecoveryCodes>(mfa + '/confirm', { code }),
  recoveryCodes: (c: ApiClient, code: string) => c.post<RecoveryCodes>(mfa + '/recovery-codes', { code }),
  disable: (c: ApiClient, password: string, code: string) => c.post<null>(mfa + '/disable', { password, code }),
  /** System administrators: turn a user's MFA off (a lost authenticator). */
  adminReset: (c: ApiClient, userId: string) => c.delete<null>('/v3.0/api/admin/users/' + enc(userId) + '/mfa'),
};
