/** A GET /v3.0/api/admin/settings answer (REST_API.md "Runtime settings") covering every field type. */
const f = (path: string, type: string, applyMode: 'live' | 'restart', extra: Record<string, unknown> = {}) => ({
  path,
  section: path.split('.')[0],
  type,
  applyMode,
  secret: false,
  minimum: null,
  maximum: null,
  allowedValues: [],
  format: 'any',
  environmentVariable: null,
  environmentOverridden: false,
  pendingRestart: false,
  description: '',
  ...extra,
});

export function settingsFields() {
  return [
    f('server.publicUrl', 'string', 'restart', { format: 'url', environmentVariable: 'MUXCLOUD_PUBLIC_URL' }),
    f('server.nodeId', 'string', 'restart', {
      format: 'notBlank',
      environmentVariable: 'MUXCLOUD_NODE_ID',
      environmentOverridden: true,
    }),
    f('server.additionalOrigins', 'stringList', 'restart', { format: 'url' }),
    f('rest.port', 'integer', 'restart', { minimum: 1, maximum: 65535, default: 8800 }),
    f('database.type', 'enum', 'restart', { allowedValues: ['sqlite', 'mysql', 'postgresql', 'sqlServer'] }),
    f('database.password', 'string', 'restart', { secret: true, environmentOverridden: true }),
    f('logging.syslogServers', 'syslogServerList', 'restart'),
    f('auth.signingKey', 'string', 'restart', { secret: true, format: 'signingKey' }),
    f('auth.accessTokenMinutes', 'integer', 'live', { minimum: 5, maximum: 1440, default: 60 }),
    f('auth.requireEmailVerification', 'boolean', 'live', { default: true }),
    f('email.provider', 'enum', 'restart', { allowedValues: ['disabled', 'file', 'mailgun'] }),
    f('email.mailgun.apiKey', 'string', 'live', { secret: true }),
    f('requestHistory.retentionDays', 'integer', 'live', { minimum: 1, maximum: 3650, default: 30 }),
  ];
}

export function settingsResponse(extra: Record<string, unknown> = {}) {
  return {
    settings: {
      server: { publicUrl: 'https://app.example.com', nodeId: 'node-1', additionalOrigins: [] },
      rest: { hostname: '0.0.0.0', port: 8800, ssl: false },
      database: { type: 'postgresql', password: '(set)' },
      logging: { syslogServers: [] },
      auth: { signingKey: '(set)', accessTokenMinutes: 60, requireEmailVerification: true },
      email: { provider: 'mailgun', mailgun: { apiKey: '(not set)' } },
      requestHistory: { retentionDays: 30 },
    },
    environmentOverrides: ['Server.NodeId', 'Database.Password'],
    fields: settingsFields(),
    pendingRestart: [],
    writable: true,
    restartAvailable: true,
    changed: [],
    ...extra,
  };
}
