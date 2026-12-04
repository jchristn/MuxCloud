import { ApiClient } from './api';
import { CLIENT_HEADER } from './appVersion';
import { i18next } from './i18n/runtime';

/** The dashboard's single API client: same origin, session cookie, active locale as Accept-Language, and
 * `X-Mux-Client: web/<version>`. */
export const api = new ApiClient({
  baseUrl: '',
  authMode: 'cookie',
  getLocale: () => i18next.language || null,
  client: CLIENT_HEADER,
});
