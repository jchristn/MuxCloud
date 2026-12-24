/**
 * Mux Cloud REST DTOs (REST_API.md). Shared with the mobile app: types only, no runtime code.
 */

/** A page of results from a paged list route (REST_API.md "Conventions"). */
export interface Page<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

/**
 * The list convention every list route accepts (REST_API.md "Lists"): paging, a sort field from the route's
 * allow-list, a direction, and a creation-time range (fromUtc inclusive, toUtc exclusive).
 */
export interface PageQuery {
  pageNumber?: number;
  pageSize?: number;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
  fromUtc?: string;
  toUtc?: string;
}

/** One per-field validation error in an `ErrorResponse` (REST_API.md "Errors"). */
export interface FieldErrorBody {
  field: string;
  code: string;
  message: string;
  args?: Record<string, string>;
}

/** The error body every failed request returns (REST_API.md "Errors"). Members that do not apply are omitted. */
export interface ApiErrorBody {
  code: string;
  message?: string;
  requestId?: string;
  errors?: FieldErrorBody[];
  field?: string;
  detailCode?: string;
  args?: Record<string, string>;
  retryAfterSeconds?: number;
  requiredPermission?: string;
}

export interface HealthResponse {
  status: string;
  product: string;
  version: string;
  utc: string;
}

export interface User {
  id: string;
  email: string;
  firstName?: string;
  lastName?: string;
  emailVerified: boolean;
  isAdmin: boolean;
  active?: boolean;
  tenantId: string;
  accountId: string;
  createdUtc: string;
  lastLoginUtc?: string;
  /** Language of the user's email, one of the 12 supported locale codes. */
  locale?: string;
  /** IP address the user signed up from; absent when unknown. */
  signupIp?: string;
}

export interface EntitlementFeature {
  key: string;
  enabled: boolean;
  limit: number | null;
}

export interface Entitlements {
  accountId: string;
  planCode: string;
  features: EntitlementFeature[];
}

export interface SignupRequest {
  email: string;
  password: string;
  firstName?: string;
  lastName?: string;
  acceptTerms: boolean;
  /** From the CAPTCHA widget, when `SignupOptionsResponse.captchaSiteKey` is set. */
  captchaToken?: string;
}

export interface SignupOptionsResponse {
  /** Cloudflare Turnstile site key, or null when signup needs no CAPTCHA. */
  captchaSiteKey: string | null;
}

export interface SignupResponse {
  userId: string;
  email: string;
  status: string;
}

export type ClientKind = 'web' | 'mobile';

export interface LoginRequest {
  email: string;
  password: string;
  client?: ClientKind;
  deviceName?: string;
  /** Tenant to sign in to; without it a user with several tenants gets a selection step. */
  tenantId?: string;
}

/** A tenant the user belongs to, with their role there (REST_API.md "Tenants and permissions"). */
export interface TenantSummary {
  tenantId: string;
  name: string;
  role: string;
  isPersonal: boolean;
  joinedUtc: string;
}

/** `authenticated` issued a session; `tenant_selection_required` needs POST /auth/tenant first. */
export type LoginStatus = 'authenticated' | 'tenant_selection_required';

export interface LoginResponse {
  status?: LoginStatus;
  /** The session's tenant; absent while a tenant must be selected. */
  tenant?: TenantSummary;
  tenants?: TenantSummary[];
  tenantSelectionToken?: string;
  tenantSelectionExpiresUtc?: string;
  sessionId: string;
  user: User;
  accessToken?: string;
  accessTokenExpiresUtc?: string;
  refreshToken?: string;
  refreshTokenExpiresUtc?: string;
}

export interface MeResponse {
  user: User;
  sessionId: string;
  entitlements: Entitlements;
  /** The session's tenant with the caller's role. */
  tenant?: TenantSummary;
  /** Effective permissions in the session's tenant, sorted. */
  permissions?: string[];
}

/** 202 answer to sign in when the user has MFA on; finish with POST /auth/login/mfa. */
export interface MfaRequiredResponse {
  code: 'MfaRequired';
  message: string;
  mfaToken: string;
  expiresUtc: string;
}

export interface PermissionsResponse {
  tenantId: string;
  tenantName: string;
  userId: string;
  role: string;
  permissions: string[];
}

export interface VerifyResponse {
  verified: boolean;
  email: string;
}

export interface AcceptedResponse {
  accepted: boolean;
}

export interface ResetResponse {
  reset: boolean;
}

export interface AccountUpdateRequest {
  firstName?: string;
  lastName?: string;
}

export interface PasswordChangeRequest {
  currentPassword: string;
  newPassword: string;
}

export interface AuthSession {
  id: string;
  client: ClientKind | string;
  deviceName?: string;
  sourceIp?: string;
  userAgent?: string;
  createdUtc: string;
  lastUsedUtc?: string;
  expiresUtc?: string;
  current: boolean;
}

export interface Machine {
  id: string;
  name: string;
  hostname?: string;
  os?: string;
  muxVersion?: string;
  protocolVersion?: number;
  online: boolean;
  lastSeenUtc?: string;
  lastConnectedUtc?: string;
  lastDisconnectedUtc?: string;
  activeRuns: number;
  awaitingApproval: number;
  remoteToolApproval: boolean;
  secretLast4?: string;
  revoked: boolean;
  createdUtc: string;
  userId?: string;
}

export interface MachineQuery extends PageQuery {
  online?: boolean;
  name?: string;
  includeRevoked?: boolean;
}

/** Counts over all of the caller's machines, independent of paging (GET /v3.0/api/machines/summary). */
export interface MachineSummary {
  total: number;
  online: number;
  offline: number;
  revoked: number;
  activeRuns: number;
  awaitingApproval: number;
}

export interface MachineConnection {
  id: string;
  machineId: string;
  nodeId?: string;
  remoteIp?: string;
  protocolVersion?: number;
  muxVersion?: string;
  connectedUtc: string;
  disconnectedUtc?: string;
  closeCode?: number;
  closeReason?: string;
  bytesIn?: number;
  bytesOut?: number;
}

export interface PlanFeature {
  key: string;
  limit: number | null;
}

export interface Plan {
  id: string;
  code: string;
  name: string;
  priceCents: number;
  currency: string;
  interval: string;
  active?: boolean;
  public?: boolean;
  features: PlanFeature[];
}

export interface PlanRequest {
  code: string;
  name: string;
  priceCents: number;
  currency: string;
  interval: string;
  active: boolean;
  public: boolean;
  features: PlanFeature[];
}

export type SubscriptionStatus = 'Trialing' | 'Active' | 'PastDue' | 'Canceled' | 'Expired';

export interface Subscription {
  id: string;
  planId: string;
  planCode: string;
  status: SubscriptionStatus;
  provider: string;
  currentPeriodEndUtc: string | null;
  cancelAtPeriodEnd: boolean;
  createdUtc: string;
}

export interface UrlResponse {
  url: string;
}

export interface WsTicket {
  ticket: string;
  expiresUtc: string;
}

export interface AdminStats {
  users: number;
  machines: number;
  onlineMachines: number;
  liveConnections: number;
  relayStreams: number;
  eventSubscribers: number;
}

export interface AdminUserQuery extends PageQuery {
  email?: string;
}

export interface AdminUserUpdate {
  active?: boolean;
  isAdmin?: boolean;
  emailVerified?: boolean;
  firstName?: string;
  lastName?: string;
}

export interface AdminMachineQuery extends PageQuery {
  online?: boolean;
  name?: string;
  userId?: string;
}

export interface EntitlementOverride {
  id: string;
  accountId: string;
  featureKey: string;
  limit: number | null;
  reason?: string;
  expiresUtc: string | null;
  createdUtc?: string;
}

export interface EntitlementOverrideRequest {
  featureKey: string;
  limit: number | null;
  reason?: string;
  expiresUtc: string | null;
}

export interface AuditRecord {
  id: string;
  eventType: string;
  result?: string;
  reason?: string;
  userId?: string;
  tenantId?: string;
  accountId?: string;
  principal?: string;
  resourceType?: string;
  resourceId?: string;
  sourceIp?: string;
  requestId?: string;
  detail?: string;
  /** Operation name (REST_API.md "Operation scopes"), on denial and bypass records. */
  requestType?: string;
  /** DeniedImplicit, DeniedExplicit, NotFound, or Bypass. */
  authzResult?: string;
  requiredPermission?: string;
  message?: string;
  correlationId?: string;
  traceId?: string;
  authScheme?: string;
  /** User, Administrator, Credential, or Anonymous. */
  principalType?: string;
  sessionId?: string;
  method?: string;
  path?: string;
  /** Success, Invalid, or NotFound. */
  authnResult?: string;
  statusCode?: number;
  createdUtc: string;
}

export interface AuditQuery extends PageQuery {
  tenantId?: string;
  eventType?: string;
  result?: string;
  userId?: string;
  sourceIp?: string;
  fromUtc?: string;
  toUtc?: string;
}

/** Value type of a runtime setting (REST_API.md "Runtime settings"). */
export type SettingsFieldType = 'string' | 'integer' | 'boolean' | 'enum' | 'stringList' | 'syslogServerList';

/** Format a string setting must have. */
export type SettingsTextFormat = 'any' | 'notBlank' | 'url' | 'email' | 'hostname' | 'signingKey';

/** Metadata for one runtime setting. `path` is camelCase and matches the settings JSON. */
export interface SettingsFieldInfo {
  path: string;
  section: string;
  type: SettingsFieldType;
  /** `live` applies at once; `restart` is saved and applied at the next start. */
  applyMode: 'live' | 'restart';
  secret: boolean;
  minimum?: number | null;
  maximum?: number | null;
  default?: unknown;
  allowedValues?: string[];
  format?: SettingsTextFormat;
  environmentVariable?: string | null;
  /** Set by an environment variable: read only. */
  environmentOverridden?: boolean;
  /** A saved change waits for a restart. */
  pendingRestart?: boolean;
  description?: string;
}

/** One entry of the `errors` list in a 400 from PUT /v3.0/api/admin/settings. */
export interface SettingsFieldError {
  field: string;
  code: string;
  message: string;
}

/** GET and PUT /v3.0/api/admin/settings. Secrets in `settings` are "(set)" or "(not set)". */
export interface AdminSettings {
  settings?: Record<string, unknown>;
  environmentOverrides?: string[];
  fields?: SettingsFieldInfo[];
  pendingRestart?: string[];
  writable?: boolean;
  restartAvailable?: boolean;
  changed?: string[];
}

export interface RequestHistoryEntry {
  id: string;
  method: string;
  path: string;
  pathTemplate?: string;
  statusCode: number;
  durationMs: number;
  requestBytes?: number;
  responseBytes?: number;
  userId?: string;
  tenantId?: string;
  sourceIp?: string;
  isRelay?: boolean;
  createdUtc: string;
  completedUtc?: string;
}

export interface RequestHistoryDetail extends RequestHistoryEntry {
  /** Name to value. Older servers sent "Name: value" text lines; read these with headerEntries. */
  requestHeaders?: Record<string, string> | string;
  responseHeaders?: Record<string, string> | string;
  requestBody?: string;
  responseBody?: string;
  requestBodyTruncated?: boolean;
  responseBodyTruncated?: boolean;
}

export interface RequestHistoryQuery extends PageQuery {
  method?: string;
  statusCode?: number;
  statusMin?: number;
  statusMax?: number;
  failed?: boolean;
  minDurationMs?: number;
  maxDurationMs?: number;
  requestId?: string;
  pathContains?: string;
  userId?: string;
}

export interface RequestHistoryBucket {
  bucketStartUtc: string;
  bucketEndUtc: string;
  successCount: number;
  failureCount: number;
  averageDurationMs: number;
}

export interface RequestHistorySummary {
  totalCount: number;
  totalSuccess: number;
  totalFailure: number;
  averageDurationMs: number;
  buckets: RequestHistoryBucket[];
}

export interface DeletedCountResponse {
  deletedCount: number;
}
