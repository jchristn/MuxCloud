/** The App Store id of the Mux app (eas.json `submit.*.ios.ascAppId`). */
export const APP_STORE_ID = '6837555331';

/** The store page to update the app from: the App Store on iOS, Google Play on Android (by the app's package). */
export function storeUrl(os: string, androidPackage: string | null | undefined): string {
  if (os === 'android') return 'https://play.google.com/store/apps/details?id=' + encodeURIComponent(androidPackage || 'ai.usemux.app');
  return 'https://apps.apple.com/app/id' + APP_STORE_ID;
}
