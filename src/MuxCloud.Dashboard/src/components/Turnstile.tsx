import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../context/ThemeContext';

interface TurnstileApi {
  render: (element: HTMLElement, options: Record<string, unknown>) => string;
  remove: (widgetId: string) => void;
}

declare global {
  interface Window {
    turnstile?: TurnstileApi;
  }
}

const SCRIPT = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';
let loading: Promise<TurnstileApi> | null = null;

function load(): Promise<TurnstileApi> {
  loading ??= new Promise<TurnstileApi>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = SCRIPT;
    script.async = true;
    const fail = () => {
      loading = null;
      script.remove();
      reject(new Error('Turnstile did not load.'));
    };
    script.onload = () => (window.turnstile ? resolve(window.turnstile) : fail());
    script.onerror = fail;
    document.head.append(script);
  });
  return loading;
}

/** Cloudflare Turnstile widget. Calls `onToken` with a token when the check passes, and with null when it expires. */
export function Turnstile({
  siteKey,
  action,
  missing,
  onToken,
}: {
  siteKey: string;
  action: string;
  /** The form was submitted without a token. */
  missing: boolean;
  onToken: (token: string | null) => void;
}) {
  const { t, i18n } = useTranslation();
  const { theme } = useTheme();
  const container = useRef<HTMLDivElement>(null);
  const [failed, setFailed] = useState(false);
  const language = i18n.language;

  useEffect(() => {
    let active = true;
    let remove: (() => void) | null = null;
    load()
      .then((turnstile) => {
        if (!active || !container.current) return;
        const id = turnstile.render(container.current, {
          sitekey: siteKey,
          action,
          theme,
          language,
          size: 'flexible',
          callback: (token: string) => {
            setFailed(false);
            onToken(token);
          },
          'expired-callback': () => onToken(null),
          'error-callback': () => {
            onToken(null);
            setFailed(true);
          },
        });
        remove = () => turnstile.remove(id);
      })
      .catch(() => active && setFailed(true));
    return () => {
      active = false;
      remove?.();
      onToken(null);
    };
  }, [siteKey, action, theme, language, onToken]);

  const message = failed ? 'auth.captchaUnavailable' : missing ? 'errors.detail.CaptchaRequired' : null;
  return (
    <div className="field">
      <div ref={container} />
      {message ? (
        <span className="field-error" role="alert">
          {t(message)}
        </span>
      ) : null}
    </div>
  );
}
