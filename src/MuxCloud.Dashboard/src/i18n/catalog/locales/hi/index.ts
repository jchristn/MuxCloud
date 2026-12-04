import type { LocaleCatalog } from '../../en';
import { core } from './core';
import { auth } from './auth';
import { machines } from './machines';
import { account } from './account';
import { admin } from './admin';
import { settings } from './settings';

/** hi catalog, merged from its area files. */
export const hi: LocaleCatalog = { ...core, ...auth, ...machines, ...account, ...admin, ...settings };
