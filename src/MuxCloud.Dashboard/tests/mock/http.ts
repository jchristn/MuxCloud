import type { Route } from '@playwright/test';

export function json(route: Route, status: number, body: unknown, headers: Record<string, string> = {}) {
  return route.fulfill({
    status,
    contentType: 'application/json',
    body: body === null ? '' : JSON.stringify(body),
    headers,
  });
}

export const noContent = (route: Route) => route.fulfill({ status: 204 });
