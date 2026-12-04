/**
 * Display labels for wire enums (I18N.md "Dynamic Data"): the catalog key for a known value, so pages never show raw
 * codes as text. Unknown values return null and are shown as-is in monospace. Shared with the mobile app.
 */
const KNOWN: Record<string, readonly string[]> = {
  role: ['owner', 'admin', 'member', 'viewer', 'system'],
  invitationStatus: ['pending', 'accepted', 'declined', 'revoked', 'expired'],
  auditResult: ['success', 'failure', 'denied'],
  authzResult: ['DeniedImplicit', 'DeniedExplicit', 'NotFound', 'Bypass'],
  principalType: ['User', 'Administrator', 'Credential', 'Anonymous'],
  auditEvent: [
    'account.delete',
    'account.password.change',
    'admin.override.create',
    'admin.restart',
    'admin.settings.update',
    'admin.user.delete',
    'admin.user.mfa.reset',
    'admin.user.password.reset',
    'admin.user.password.set',
    'admin.user.update',
    'auth.login',
    'auth.login.mfa',
    'auth.password.forgot',
    'auth.password.reset',
    'auth.refresh',
    'auth.signup',
    'auth.verify',
    'authorization.denied',
    'authz.bypass',
    'credential.create',
    'credential.revoke',
    'invitation.accept',
    'invitation.create',
    'invitation.decline',
    'invitation.revoke',
    'machine.delete',
    'machine.enroll',
    'machine.revoke',
    'machine.signout',
    'member.remove',
    'member.update',
    'mfa.disable',
    'mfa.enable',
    'mfa.enroll.begin',
    'mfa.recovery.regenerate',
    'rate_limit.exceeded',
    'session.revoke',
    'tenant.create',
    'tenant.delete',
    'tenant.leave',
    'tenant.transfer',
    'tenant.update',
    'tunnel.handshake',
  ],
};

/** Every known value of a label group, for filter selects. */
export function labelValues(group: keyof typeof KNOWN | string): readonly string[] {
  return KNOWN[group] ?? [];
}

/** The catalog key for a wire value (`labels.<group>.<value>`), or null when the value is not known. */
export function labelKey(group: string, value: string | null | undefined): string | null {
  if (!value) return null;
  const known = KNOWN[group];
  const match = known?.find((v) => v.toLowerCase() === value.toLowerCase());
  return match ? 'labels.' + group + '.' + match.replace(/\./g, '_') : null;
}
