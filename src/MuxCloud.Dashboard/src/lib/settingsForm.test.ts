import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/ApiError';
import { en } from '../i18n/catalog';
import type { SettingsFieldInfo } from '../types';
import {
  buildPatch,
  groupBySection,
  initialDraft,
  labelKey,
  parseDraft,
  readPath,
  serverProblems,
  toDraft,
} from './settingsForm';

const field = (path: string, extra: Partial<SettingsFieldInfo> = {}): SettingsFieldInfo => ({
  path,
  section: path.split('.')[0],
  type: 'string',
  applyMode: 'restart',
  secret: false,
  format: 'any',
  ...extra,
});

const fields: SettingsFieldInfo[] = [
  field('server.publicUrl', { format: 'url' }),
  field('server.additionalOrigins', { type: 'stringList', format: 'url' }),
  field('auth.accessTokenMinutes', { type: 'integer', applyMode: 'live', minimum: 5, maximum: 1440 }),
  field('auth.signingKey', { secret: true, format: 'signingKey' }),
  field('auth.requireEmailVerification', { type: 'boolean', applyMode: 'live' }),
  field('email.provider', { type: 'enum', allowedValues: ['disabled', 'file', 'mailgun'] }),
  field('email.mailgun.apiKey', { secret: true, applyMode: 'live' }),
  field('logging.syslogServers', { type: 'syslogServerList' }),
  field('server.nodeId', { format: 'notBlank', environmentOverridden: true }),
];

const settings = {
  server: { publicUrl: 'https://app.example.com', additionalOrigins: ['http://127.0.0.1:5173'], nodeId: 'node-env' },
  auth: { accessTokenMinutes: 60, signingKey: '(set)', requireEmailVerification: true },
  email: { provider: 'file', mailgun: { apiKey: '(not set)' } },
  logging: { syslogServers: [{ hostname: '127.0.0.1', port: 514 }] },
};

describe('settingsForm', () => {
  it('reads paths ignoring case and builds label keys that exist in the catalog', () => {
    expect(readPath(settings, 'email.mailgun.apiKey')).toBe('(not set)');
    expect(readPath({ Auth: { AccessTokenMinutes: 5 } }, 'auth.accessTokenMinutes')).toBe(5);
    expect(readPath(settings, 'missing.path')).toBeUndefined();
    expect(labelKey('email.mailgun.apiKey')).toBe('serverSettings.fields.email_mailgun_apiKey');
    for (const path of ['auth.accessTokenMinutes', 'email.mailgun.apiKey', 'logging.syslogServers']) {
      const key = labelKey(path).split('.').pop() as keyof typeof en.serverSettings.fields;
      expect(en.serverSettings.fields[key]).toBeTruthy();
    }
  });

  it('turns values into drafts, with secrets empty', () => {
    const draft = initialDraft(fields, settings);
    expect(draft['auth.accessTokenMinutes']).toBe('60');
    expect(draft['auth.signingKey']).toBe('');
    expect(draft['auth.requireEmailVerification']).toBe(true);
    expect(draft['server.additionalOrigins']).toBe('http://127.0.0.1:5173');
    expect(draft['logging.syslogServers']).toBe('127.0.0.1:514');
    expect(toDraft(fields[5], 'mailgun')).toBe('mailgun');
  });

  it('validates drafts the way the server does', () => {
    const minutes = fields[2];
    expect(parseDraft(minutes, '30')).toEqual({ value: 30 });
    expect(parseDraft(minutes, '2').problem).toEqual({ key: 'OutOfRange', values: { min: 5, max: 1440 } });
    expect(parseDraft(minutes, '1.5').problem?.key).toBe('Integer');
    expect(parseDraft(fields[0], 'ftp://x').problem?.key).toBe('Url');
    expect(parseDraft(fields[0], '').problem?.key).toBe('Required');
    expect(parseDraft(fields[1], 'https://a.example\n\nnot a url').problem?.key).toBe('Url');
    expect(parseDraft(fields[3], 'short').problem?.key).toBe('SigningKey');
    expect(parseDraft(fields[5], 'pigeon').problem?.key).toBe('InvalidValue');
    expect(parseDraft(fields[7], 'syslog.local:5514\n10.0.0.1:514')).toEqual({
      value: [
        { hostname: 'syslog.local', port: 5514 },
        { hostname: '10.0.0.1', port: 514 },
      ],
    });
    expect(parseDraft(fields[7], 'syslog.local:99999').problem?.key).toBe('Syslog');
  });

  it('sends only changed fields, never untouched secrets or environment-overridden fields', () => {
    const initial = initialDraft(fields, settings);
    expect(buildPatch(fields, initial, initial)).toEqual({ patch: {}, problems: {}, changed: [] });
    const draft = {
      ...initial,
      'auth.accessTokenMinutes': '30',
      'auth.requireEmailVerification': false,
      'email.mailgun.apiKey': 'key-new',
      'server.nodeId': 'node-2',
    };
    const result = buildPatch(fields, initial, draft);
    expect(result.patch).toEqual({
      auth: { accessTokenMinutes: 30, requireEmailVerification: false },
      email: { mailgun: { apiKey: 'key-new' } },
    });
    expect(result.changed).toEqual([
      'auth.accessTokenMinutes',
      'auth.requireEmailVerification',
      'email.mailgun.apiKey',
    ]);
    const invalid = buildPatch(fields, initial, { ...initial, 'auth.accessTokenMinutes': '9000' });
    expect(invalid.problems['auth.accessTokenMinutes'].key).toBe('OutOfRange');
    expect(invalid.patch).toEqual({});
  });

  it('maps server field errors to catalog keys', () => {
    const error = new ApiError(400, 'ValidationFailed', '2 settings are invalid.', null, {
      code: 'ValidationFailed',
      requestId: 'req_settings',
      errors: [
        { field: 'Auth.AccessTokenMinutes', code: 'OutOfRange', message: 'x' },
        { field: 'email.provider', code: 'SomethingNew', message: 'y' },
      ],
    });
    expect(serverProblems(error, fields)).toEqual({
      'auth.accessTokenMinutes': { key: 'OutOfRange', values: { min: 5, max: 1440 } },
      'email.provider': { key: 'InvalidValue', values: undefined },
    });
    expect(serverProblems(new ApiError(409, 'SettingsNotWritable', 'x'), fields)).toEqual({});
    for (const key of ['OutOfRange', 'InvalidValue', 'EnvironmentOverridden', 'UnknownSetting', 'InvalidType'])
      expect(en.serverSettings.fieldErrors[key as keyof typeof en.serverSettings.fieldErrors]).toBeTruthy();
  });

  it('groups fields by section in server order', () => {
    expect(groupBySection(fields).map((g) => g.section)).toEqual(['server', 'auth', 'email', 'logging']);
    expect(groupBySection(fields)[0].fields.map((f) => f.path)).toEqual([
      'server.publicUrl',
      'server.additionalOrigins',
      'server.nodeId',
    ]);
  });
});
