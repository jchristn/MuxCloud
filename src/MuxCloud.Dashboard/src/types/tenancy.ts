/**
 * Tenancy, roles, API key credentials, and MFA DTOs (REST_API.md "Tenants", "API key credentials",
 * "Multi-factor authentication"). Shared with the mobile app: types only, no runtime code.
 */

/** A built-in role name. */
export type RoleName = 'owner' | 'admin' | 'member' | 'viewer';

/** A member of the session's tenant. */
export interface Member {
  userId: string;
  email: string;
  firstName?: string;
  lastName?: string;
  role: RoleName | string;
  joinedUtc: string;
}

export type InvitationStatus = 'pending' | 'accepted' | 'declined' | 'revoked' | 'expired';

export interface Invitation {
  id: string;
  tenantId: string;
  tenantName?: string;
  email: string;
  role: RoleName | string;
  status: InvitationStatus | string;
  invitedByUserId?: string;
  /** Sender, for the inviting team only; null once that user is gone. */
  invitedByEmail?: string | null;
  expiresUtc: string;
  acceptedUtc?: string | null;
  createdUtc: string;
}

export interface InvitationRequest {
  email: string;
  role: RoleName;
}

/** A role with the permissions it allows (GET /v3.0/api/roles). */
export interface Role {
  name: string;
  displayName?: string;
  description?: string;
  scope: 'tenant' | 'system' | string;
  permissions: string[];
  /** Permissions the role denies; a deny on any role wins. */
  deniedPermissions?: string[];
}

/** An API key credential. The secret is never returned after creation; `secretLast4` identifies it. */
export interface Credential {
  id: string;
  tenantId: string;
  userId: string;
  name: string;
  accessKey: string;
  secretLast4: string;
  expiresUtc?: string | null;
  lastUsedUtc?: string | null;
  revokedUtc?: string | null;
  createdUtc: string;
}

export interface CredentialRequest {
  name: string;
  expiresUtc: string | null;
}

/** 201 answer to creating a credential: the secret key is shown only here. */
export interface CredentialCreated {
  credential: Credential;
  secretKey: string;
}

export interface AdminCredentialQuery {
  pageNumber?: number;
  pageSize?: number;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
  tenantId?: string;
  userId?: string;
  includeRevoked?: boolean;
}

export interface MfaStatus {
  enabled: boolean;
  pending: boolean;
  recoveryCodesRemaining: number;
}

/** The authenticator secret, shown once while enrolling. */
export interface MfaEnrollment {
  secret: string;
  otpauthUri: string;
}

export interface RecoveryCodes {
  recoveryCodes: string[];
}
