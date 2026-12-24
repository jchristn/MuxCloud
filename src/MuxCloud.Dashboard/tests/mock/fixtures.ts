/** Fixtures that stand in for a Mux Cloud server's data (REST_API.md). */
export const now = new Date('2026-11-17T18:00:00Z');
export const iso = (offsetMs: number) => new Date(now.getTime() + offsetMs).toISOString();

export const user = {
  id: 'usr_01JDUSER0000000000000000',
  email: 'ada@example.com',
  firstName: 'Ada',
  lastName: 'Lovelace',
  emailVerified: true,
  isAdmin: true,
  active: true,
  tenantId: 'ten_01JDTENANT00000000000000',
  accountId: 'acct_01JDACCOUNT0000000000000',
  createdUtc: iso(-90 * 86400_000),
};

export const entitlements = {
  accountId: user.accountId,
  planCode: 'free',
  features: [
    { key: 'web.access', enabled: true, limit: null },
    { key: 'mobile.access', enabled: true, limit: null },
    { key: 'machines.max', enabled: true, limit: null },
    { key: 'relay.concurrentStreams.max', enabled: true, limit: null },
  ],
};

export function machine(id: string, name: string, online: boolean, extra: Record<string, unknown> = {}) {
  return {
    id,
    name,
    hostname: name + '.local',
    os: 'macOS 26.0 arm64',
    muxVersion: '2.0.0',
    protocolVersion: 3,
    online,
    lastSeenUtc: online ? iso(0) : iso(-3 * 3600_000),
    lastConnectedUtc: iso(-86400_000),
    activeRuns: online ? 1 : 0,
    awaitingApproval: 0,
    remoteToolApproval: true,
    secretLast4: 'Xa9Q',
    revoked: false,
    createdUtc: iso(-30 * 86400_000),
    userId: user.id,
    ...extra,
  };
}

export const machines = [
  machine('mch_01JDSTUDIO00000000000000', 'studio-mac', true, { awaitingApproval: 1 }),
  machine('mch_01JDLAPTOP00000000000000', 'travel-laptop', false),
  machine('mch_01JDBUILD000000000000000', 'build-box-with-a-rather-long-name', true, {
    os: 'Ubuntu 24.04 x64',
    activeRuns: 3,
  }),
];

/**
 * A page of items honoring the list parameters (REST_API.md "Lists"): `sortBy` and `sortDir` on any field, then
 * `pageNumber` and `pageSize`.
 */
export function page<T>(items: T[], url?: URL) {
  const params = url?.searchParams;
  const pageSize = Math.min(1000, Math.max(1, Number(params?.get('pageSize')) || 25));
  const pageNumber = Math.max(1, Number(params?.get('pageNumber')) || 1);
  let sorted = items;
  const sortBy = params?.get('sortBy');
  if (sortBy) {
    const dir = params?.get('sortDir') === 'desc' ? -1 : 1;
    sorted = items.slice().sort((a, b) => {
      const x = (a as Record<string, unknown>)[sortBy];
      const y = (b as Record<string, unknown>)[sortBy];
      if (typeof x === 'number' && typeof y === 'number') return (x - y) * dir;
      return String(x ?? '').localeCompare(String(y ?? '')) * dir;
    });
  }
  return {
    items: sorted.slice((pageNumber - 1) * pageSize, pageNumber * pageSize),
    pageNumber,
    pageSize,
    totalCount: items.length,
    totalPages: Math.ceil(items.length / pageSize),
  };
}

export type Role = 'owner' | 'admin' | 'member' | 'viewer';

const VIEWER = ['tenant.read', 'members.read', 'machines.read', 'billing.read', 'credentials.own', 'devices.own'];
const MEMBER = [...VIEWER, 'machines.enroll', 'machines.relay.own', 'machines.manage.own'];
const ADMIN = [
  ...MEMBER,
  'machines.relay.any',
  'machines.manage',
  'members.manage',
  'invitations.manage',
  'tenant.manage',
  'audit.read',
  'requests.read',
];
const OWNER = [...ADMIN, 'tenant.delete', 'tenant.transfer', 'audit.delete', 'requests.delete', 'billing.manage'];

/** Effective permissions of a role (REST_API.md "Tenants and permissions"). */
export const ROLE_PERMISSIONS: Record<Role, string[]> = { viewer: VIEWER, member: MEMBER, admin: ADMIN, owner: OWNER };

export const personalTenant = {
  tenantId: user.tenantId,
  name: 'Ada Lovelace',
  role: 'owner',
  isPersonal: true,
  joinedUtc: iso(-90 * 86400_000),
};

export const teamTenant = {
  tenantId: 'ten_01JDSTUDIO0000000000000',
  name: 'Analytical Engines',
  role: 'owner',
  isPersonal: false,
  joinedUtc: iso(-20 * 86400_000),
};

export const members = [
  {
    userId: user.id,
    email: user.email,
    firstName: 'Ada',
    lastName: 'Lovelace',
    role: 'owner',
    joinedUtc: iso(-20 * 86400_000),
  },
  {
    userId: 'usr_01JDGRACE000000000000000',
    email: 'grace@example.com',
    firstName: 'Grace',
    lastName: 'Hopper',
    role: 'admin',
    joinedUtc: iso(-10 * 86400_000),
  },
  { userId: 'usr_01JDALAN0000000000000000', email: 'alan@example.com', role: 'viewer', joinedUtc: iso(-2 * 86400_000) },
];

export const invitations = [
  {
    id: 'inv_01JDINV00000000000000000',
    tenantId: teamTenant.tenantId,
    tenantName: teamTenant.name,
    email: 'charles@example.com',
    role: 'member',
    status: 'pending',
    invitedByUserId: user.id,
    invitedByEmail: user.email,
    expiresUtc: iso(5 * 86400_000),
    acceptedUtc: null,
    createdUtc: iso(-2 * 86400_000),
  },
];

export const inbox = [
  {
    id: 'inv_01JDINBOX0000000000000000',
    tenantId: 'ten_01JDOTHER000000000000000',
    tenantName: 'Difference Engines Ltd',
    email: user.email,
    role: 'viewer',
    status: 'pending',
    invitedByUserId: 'usr_x',
    expiresUtc: iso(6 * 86400_000),
    acceptedUtc: null,
    createdUtc: iso(-86400_000),
  },
];

export const roles = (['owner', 'admin', 'member', 'viewer'] as Role[]).map((name) => ({
  name,
  displayName: name,
  description: '',
  scope: 'tenant',
  permissions: ROLE_PERMISSIONS[name],
}));

export const credentials = [
  {
    id: 'crd_01JDCRED0000000000000000',
    tenantId: teamTenant.tenantId,
    userId: user.id,
    name: 'CI deploy',
    accessKey: 'mck_9Tq2X7aB',
    secretLast4: 'k3Zp',
    expiresUtc: iso(60 * 86400_000),
    lastUsedUtc: iso(-3600_000),
    revokedUtc: null,
    createdUtc: iso(-30 * 86400_000),
  },
  {
    id: 'crd_01JDCRED1000000000000000',
    tenantId: teamTenant.tenantId,
    userId: user.id,
    name: 'Old laptop script',
    accessKey: 'mck_1Lm0Q9pR',
    secretLast4: 'a8Ty',
    expiresUtc: null,
    lastUsedUtc: null,
    revokedUtc: iso(-86400_000),
    createdUtc: iso(-120 * 86400_000),
  },
];

export const auditRecords = [
  {
    id: 'aud_01JDAUD10000000000000000',
    eventType: 'auth.login',
    result: 'success',
    userId: user.id,
    tenantId: teamTenant.tenantId,
    principal: user.email,
    principalType: 'User',
    sourceIp: '203.0.113.7',
    createdUtc: iso(-120_000),
  },
  {
    id: 'aud_01JDAUD20000000000000000',
    eventType: 'authorization.denied',
    result: 'denied',
    reason: 'Forbidden',
    userId: 'usr_01JDALAN0000000000000000',
    tenantId: teamTenant.tenantId,
    principal: 'alan@example.com',
    principalType: 'User',
    sourceIp: '198.51.100.20',
    method: 'DELETE',
    path: '/v3.0/api/machines/mch_01JDSTUDIO00000000000000',
    requestType: 'MachineDelete',
    authzResult: 'DeniedImplicit',
    requiredPermission: 'machines.manage',
    statusCode: 403,
    requestId: 'req_01JDREQ00000000000000000',
    createdUtc: iso(-3600_000),
  },
  {
    id: 'aud_01JDAUD30000000000000000',
    eventType: 'credential.create',
    result: 'success',
    userId: user.id,
    tenantId: teamTenant.tenantId,
    principal: user.email,
    principalType: 'User',
    sourceIp: '203.0.113.7',
    createdUtc: iso(-2 * 86400_000),
  },
];

/** A small OpenAPI document in the server's shape: operation ids, parameters with enums, and `$ref` schemas. */
export const openapi = {
  openapi: '3.0.1',
  paths: {
    '/v3.0/api/health': { get: { tags: ['Health'], summary: 'Health check', operationId: 'Health' } },
    '/v3.0/api/machines': {
      get: {
        tags: ['Machines'],
        summary: 'List machines',
        operationId: 'MachineList',
        parameters: [
          { name: 'online', in: 'query', schema: { type: 'boolean' } },
          { name: 'sortBy', in: 'query', schema: { type: 'string', enum: ['online', 'name', 'lastSeenUtc'] } },
          { name: 'sortDir', in: 'query', schema: { type: 'string', enum: ['asc', 'desc'] } },
        ],
        responses: {
          '200': { content: { 'application/json': { schema: { $ref: '#/components/schemas/MachineDtoPage' } } } },
        },
      },
    },
    '/v3.0/api/machines/{id}': {
      get: { tags: ['Machines'], summary: 'Get machine', operationId: 'MachineRead' },
      delete: { tags: ['Machines'], summary: 'Delete machine', operationId: 'MachineDelete' },
    },
    '/v3.0/api/account/credentials': {
      post: {
        tags: ['Credentials'],
        summary: 'Create an API key',
        operationId: 'CredentialCreate',
        requestBody: {
          content: { 'application/json': { schema: { $ref: '#/components/schemas/CredentialRequest' } } },
        },
      },
    },
  },
  components: {
    schemas: {
      CredentialRequest: {
        type: 'object',
        properties: { name: { type: 'string' }, expiresUtc: { type: 'string', format: 'date-time', nullable: true } },
      },
      MachineDtoPage: { type: 'object', properties: { items: { type: 'array' } } },
    },
  },
};
