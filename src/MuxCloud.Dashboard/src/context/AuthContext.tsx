import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { authApi } from '../api';
import { api } from '../apiClient';
import { loginOutcome, type LoginOutcome } from '../lib/loginOutcome';
import { can as canWith } from '../lib/permissions';
import type { Entitlements, MeResponse, TenantSummary, User } from '../types';

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous';

/** The next sign-in step: an MFA code, a tenant choice, or nothing (signed in). */
export type SignInStep = Exclude<LoginOutcome, { kind: 'authenticated' }> | { kind: 'done' };

interface AuthValue {
  status: AuthStatus;
  user: User | null;
  entitlements: Entitlements | null;
  sessionId: string | null;
  /** The session's tenant with the caller's role there. */
  tenant: TenantSummary | null;
  /** Effective permissions in the session's tenant (GET /v3.0/api/auth/permissions). */
  permissions: string[];
  /** True when the session ended on its own (expired or revoked) rather than by signing out. */
  expired: boolean;
  /** Start a sign in. Resolves with the next step; `done` means signed in. */
  login: (email: string, password: string) => Promise<SignInStep>;
  /** Finish a sign in that asked for an MFA code (an authenticator code or a recovery code). */
  completeMfa: (mfaToken: string, code: string) => Promise<SignInStep>;
  /** Pick the tenant after a sign in that listed several, or (without a token) switch the signed-in session. */
  selectTenant: (tenantId: string, selectionToken?: string) => Promise<void>;
  logout: () => Promise<void>;
  reload: () => Promise<void>;
  setUser: (user: User) => void;
  setEntitlements: (entitlements: Entitlements) => void;
  /** Whether the session's role grants a permission. */
  can: (permission: string) => boolean;
  /** Clear local state after the account was deleted. */
  clear: () => void;
}

const AuthContext = createContext<AuthValue | null>(null);

function deviceName(): string {
  const ua = navigator.userAgent;
  const browser = /Edg\//.test(ua)
    ? 'Edge'
    : /Firefox\//.test(ua)
      ? 'Firefox'
      : /Chrome\//.test(ua)
        ? 'Chrome'
        : /Safari\//.test(ua)
          ? 'Safari'
          : 'Browser';
  const os = /Windows/.test(ua)
    ? 'Windows'
    : /Mac OS X/.test(ua)
      ? 'macOS'
      : /Android/.test(ua)
        ? 'Android'
        : /iPhone|iPad/.test(ua)
          ? 'iOS'
          : /Linux/.test(ua)
            ? 'Linux'
            : '';
  // A device label for the session list, not UI text: the same in every language.
  return os ? browser + ' / ' + os : browser;
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading');
  const [me, setMe] = useState<MeResponse | null>(null);
  const [permissions, setPermissions] = useState<string[]>([]);
  const [expired, setExpired] = useState(false);

  const reload = useCallback(async () => {
    try {
      const result = await authApi.me(api);
      // Navigation follows the effective permissions route; /me carries the same list as a fallback.
      let granted = result.permissions ?? [];
      try {
        granted = (await authApi.permissions(api)).permissions;
      } catch {
        // Keep the /me list.
      }
      setMe(result);
      setPermissions(granted);
      setStatus('authenticated');
    } catch {
      // Unauthorized, or a network or server failure: signed out; the login page shows the next error.
      setMe(null);
      setPermissions([]);
      setStatus('anonymous');
    }
  }, []);

  useEffect(() => {
    api.configure({
      onUnauthorized: () => {
        setMe((current) => {
          if (current) setExpired(true);
          return null;
        });
        setStatus('anonymous');
      },
    });
    void reload();
  }, [reload]);

  const finish = useCallback(
    async (outcome: LoginOutcome): Promise<SignInStep> => {
      if (outcome.kind !== 'authenticated') return outcome;
      setExpired(false);
      await reload();
      return { kind: 'done' };
    },
    [reload],
  );

  const login = useCallback(
    async (email: string, password: string) =>
      finish(loginOutcome(await authApi.signIn(api, { email, password, client: 'web', deviceName: deviceName() }))),
    [finish],
  );

  const completeMfa = useCallback(
    async (mfaToken: string, code: string) =>
      finish(loginOutcome(await authApi.loginMfa(api, mfaToken, code.trim(), 'web', deviceName()))),
    [finish],
  );

  const selectTenant = useCallback(
    async (tenantId: string, selectionToken?: string) => {
      await authApi.selectTenant(api, tenantId, selectionToken, 'web', deviceName());
      setExpired(false);
      await reload();
    },
    [reload],
  );

  const logout = useCallback(async () => {
    try {
      await authApi.logout(api);
    } catch {
      // Signing out locally is what matters; the server session expires on its own.
    }
    setMe(null);
    setPermissions([]);
    setExpired(false);
    setStatus('anonymous');
  }, []);

  const setUser = useCallback((user: User) => setMe((current) => (current ? { ...current, user } : current)), []);
  const setEntitlements = useCallback(
    (entitlements: Entitlements) => setMe((current) => (current ? { ...current, entitlements } : current)),
    [],
  );
  const clear = useCallback(() => {
    setMe(null);
    setPermissions([]);
    setStatus('anonymous');
  }, []);
  const can = useCallback((permission: string) => canWith(permissions, permission), [permissions]);

  const value = useMemo<AuthValue>(
    () => ({
      status,
      user: me?.user ?? null,
      entitlements: me?.entitlements ?? null,
      sessionId: me?.sessionId ?? null,
      tenant: me?.tenant ?? null,
      permissions,
      expired,
      login,
      completeMfa,
      selectTenant,
      logout,
      reload,
      setUser,
      setEntitlements,
      can,
      clear,
    }),
    [
      status,
      me,
      permissions,
      expired,
      login,
      completeMfa,
      selectTenant,
      logout,
      reload,
      setUser,
      setEntitlements,
      can,
      clear,
    ],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth must be used inside AuthProvider');
  return value;
}
