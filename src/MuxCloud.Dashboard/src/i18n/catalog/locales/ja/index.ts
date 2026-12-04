import type { LocaleCatalog } from '../../en';
import { core } from './core';
import { auth } from './auth';
import { machines } from './machines';
import { account } from './account';
import { admin } from './admin';
import { settings } from './settings';
import { tenancy } from './tenancy';
import { security } from './security';

/** ja catalog, merged from its area files. */
export const ja: LocaleCatalog = {
  ...core,
  ...auth,
  ...machines,
  ...account,
  ...admin,
  ...settings,
  ...tenancy,
  ...security,
};
