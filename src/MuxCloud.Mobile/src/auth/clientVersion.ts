import Constants from 'expo-constants';

/** The app's release version: app.config.ts `extra.releaseVersion` (for example 3.0.0), else the store version. */
export function appVersion(): string {
  return (Constants.expoConfig?.extra as { releaseVersion?: string } | undefined)?.releaseVersion ?? Constants.expoConfig?.version ?? '';
}

/**
 * The `X-Mux-Client` value the app sends on every Mux Cloud API call: `mobile/<version>`. The server answers an app
 * below its configured minimum with `426 ClientUpgradeRequired`.
 */
export function clientHeader(): string {
  return 'mobile/' + (appVersion() || '0.0.0');
}
