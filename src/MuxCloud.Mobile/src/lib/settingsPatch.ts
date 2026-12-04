type Json = Record<string, unknown>;

const isObject = (v: unknown): v is Json => typeof v === 'object' && v !== null && !Array.isArray(v);

/**
 * The partial `settings.json` object that turns `before` into `after` (`PATCH /v3.0/api/settings`): nested objects are
 * compared field by field, and any other value (arrays included) is sent whole when it changed. Null when nothing did.
 */
export function settingsPatch(before: Json, after: Json): Json | null {
  const out: Json = {};
  for (const [key, value] of Object.entries(after)) {
    const old = before[key];
    if (isObject(value) && isObject(old)) {
      const nested = settingsPatch(old, value);
      if (nested) out[key] = nested;
    } else if (JSON.stringify(value) !== JSON.stringify(old)) {
      out[key] = value;
    }
  }
  return Object.keys(out).length > 0 ? out : null;
}
