import '@/polyfills/intl';
import { useEffect, useState } from 'react';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { KeyboardProvider } from 'react-native-keyboard-controller';
import { I18nextProvider } from 'react-i18next';
import { LockGate } from '@/components/LockGate';
import { UpgradeRequired } from '@/components/auth/UpgradeRequired';
import { applyDirection, deviceLocale, initI18n } from '@/i18n/runtime';
import { PushRegistrar } from '@/push/PushRegistrar';
import { AccountProvider } from '@/state/AccountContext';
import { AuthProvider, useAuth, useUpgradeRequired } from '@/state/AuthContext';
import { PrefsProvider, usePrefs } from '@/state/PrefsContext';
import { ThemeProvider, useTheme } from '@/theme/ThemeContext';

void SplashScreen.preventAutoHideAsync().catch(() => undefined);

function Navigator() {
  const p = useTheme();
  const { state } = useAuth();
  const upgrade = useUpgradeRequired();
  useEffect(() => {
    if (state.status !== 'loading' || upgrade.required) void SplashScreen.hideAsync().catch(() => undefined);
  }, [state.status, upgrade.required]);
  // A 426 from Mux Cloud: this version is below the server's minimum, so the store update replaces the app until restart.
  if (upgrade.required) {
    return (
      <>
        <StatusBar style={p.dark ? 'light' : 'dark'} />
        <UpgradeRequired message={upgrade.message} />
      </>
    );
  }
  return (
    <>
      <StatusBar style={p.dark ? 'light' : 'dark'} />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: p.bg } }} />
    </>
  );
}

function Root() {
  const { prefs, loaded } = usePrefs();
  const locale = prefs.locale ?? deviceLocale();
  const [i18n] = useState(() => initI18n(locale));
  useEffect(() => {
    // Wait for the saved preference: applying the device default first would undo a saved right-to-left choice.
    if (!loaded) return;
    initI18n(locale);
    applyDirection(locale);
  }, [locale, loaded]);
  if (!loaded) return null;
  return (
    <I18nextProvider i18n={i18n}>
      <ThemeProvider preference={prefs.theme}>
        <AuthProvider>
          <AccountProvider>
            <PushRegistrar />
            <LockGate enabled={prefs.biometricLock}>
              <Navigator />
            </LockGate>
          </AccountProvider>
        </AuthProvider>
      </ThemeProvider>
    </I18nextProvider>
  );
}

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      {/* Keyboard frames on both platforms, including edge-to-edge Android where the window no longer resizes. */}
      <KeyboardProvider>
        <PrefsProvider>
          <Root />
        </PrefsProvider>
      </KeyboardProvider>
    </SafeAreaProvider>
  );
}
