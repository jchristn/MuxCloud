/**
 * English source catalog, merged from one file per product area. Every other locale has the same keys (checked by
 * `npm test` and by the type system through `Translated`). Keys are stable identifiers; values use i18next
 * {{interpolation}} and plural suffixes (`_one`, `_other`, ...).
 */
import { account } from './account';
import { admin } from './admin';
import { auth } from './auth';
import { core } from './core';
import { machines } from './machines';
import { security } from './security';
import { settings } from './settings';
import { tenancy } from './tenancy';
import type { Strings, Translated } from './types';

export const en = { ...core, ...auth, ...machines, ...account, ...admin, ...settings, ...tenancy, ...security };

/** The shape of the English catalog. */
export type Catalog = Strings<typeof en>;

/** The shape every translated catalog must have. */
export type LocaleCatalog = Translated<Catalog>;

export type { PluralSuffix, Strings, Translated } from './types';
