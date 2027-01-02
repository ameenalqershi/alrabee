'use client';
import createClient, { type Middleware } from 'openapi-fetch';
import type { paths, components } from './schema';

export type Schemas = components['schemas'];
export type Problem = Schemas['ApiProblem'];

/** Thrown for every non-2xx API answer. `status` drives the UI (401 → sign in, 403 → no access, 409 → reload). */
export class ApiError extends Error {
  constructor(public status: number, public problem?: Partial<Problem>) {
    super(problem?.title ?? `HTTP ${status}`);
  }
}

type Realm = 'public' | 'staff';
const csrfTokens: Partial<Record<Realm, string>> = {};
const csrfPath: Record<Realm, string> = {
  public: '/api/v1/web/sessions/csrf',
  staff: '/api/v1/staff/web/sessions/csrf',
};

const realmOf = (url: string): Realm => (new URL(url, location.origin).pathname.startsWith('/api/v1/staff/') ? 'staff' : 'public');

/** CSRF tokens are bound to the current identity; obtain a fresh one after login, logout or refresh. */
export function resetCsrf(realm?: Realm) {
  if (realm) delete csrfTokens[realm];
  else { delete csrfTokens.public; delete csrfTokens.staff; }
}

async function csrf(realm: Realm): Promise<string> {
  if (csrfTokens[realm]) return csrfTokens[realm]!;
  const res = await fetch(csrfPath[realm], { credentials: 'same-origin', cache: 'no-store' });
  if (!res.ok) throw new ApiError(res.status);
  const body = (await res.json()) as Schemas['CsrfResponse'];
  csrfTokens[realm] = body.requestToken;
  return body.requestToken;
}

const mutating = new Set(['POST', 'PUT', 'DELETE', 'PATCH']);

const csrfMiddleware: Middleware = {
  async onRequest({ request }) {
    if (!mutating.has(request.method)) return request;
    const path = new URL(request.url).pathname;
    // Anonymous account endpoints (registration, recovery) do not take antiforgery tokens.
    if (path.startsWith('/api/v1/accounts/') || path.startsWith('/api/v1/sessions/recovery/')) return request;
    request.headers.set('X-CSRF-TOKEN', await csrf(realmOf(request.url)));
    return request;
  },
};

// '1' after a session was seen, '0' once it ended. Visitors who never signed in do not spend refresh attempts on every page.
const hintKey = 'alrabee.session';
export function rememberSession(active: boolean) { try { localStorage.setItem(hintKey, active ? '1' : '0'); } catch { /* storage blocked */ } }
const knownSignedOut = () => { try { return localStorage.getItem(hintKey) === '0'; } catch { return false; } };

let refreshing: Promise<boolean> | null = null;
/** Rotate the public browser session once when the 15-minute access cookie expires. */
export function refreshPublicSession(): Promise<boolean> {
  if (!refreshing && knownSignedOut()) return Promise.resolve(false);
  refreshing ??= (async () => {
    try {
      const res = await fetch('/api/v1/web/sessions/refresh', {
        method: 'POST', credentials: 'same-origin', headers: { 'X-CSRF-TOKEN': await csrf('public') },
      });
      resetCsrf('public');
      if (res.status === 401) rememberSession(false);
      return res.ok;
    } catch { return false; } finally { setTimeout(() => { refreshing = null; }, 0); }
  })();
  return refreshing;
}

const base = createClient<paths>({ baseUrl: '', credentials: 'same-origin', cache: 'no-store' });
base.use(csrfMiddleware);
export const api = base;

type Result<T> = { data?: T; error?: unknown; response: Response };

/**
 * Unwraps an openapi-fetch call: returns data on success, retries once after a public session refresh on 401,
 * and throws ApiError otherwise. `call` must be re-invocable.
 */
export async function req<T>(call: () => Promise<Result<T>>, opts: { retry?: boolean } = {}): Promise<T> {
  let r: Result<T>;
  try { r = await call(); } catch (e) {
    if (e instanceof ApiError) throw e;
    throw new ApiError(0, { title: 'network' });
  }
  if (r.response.status === 401 && opts.retry !== false && !new URL(r.response.url).pathname.startsWith('/api/v1/staff/')) {
    if (await refreshPublicSession()) return req(call, { retry: false });
  }
  if (!r.response.ok) throw new ApiError(r.response.status, (r.error ?? undefined) as Partial<Problem> | undefined);
  return r.data as T;
}

/** Raw fetch helper for binary bodies (CV upload) and downloads, with the same CSRF handling. */
export async function raw(path: string, init: RequestInit = {}): Promise<Response> {
  const method = (init.method ?? 'GET').toUpperCase();
  const headers = new Headers(init.headers);
  if (mutating.has(method)) headers.set('X-CSRF-TOKEN', await csrf(realmOf(path)));
  const run = () => fetch(path, { ...init, method, headers, credentials: 'same-origin', cache: 'no-store' });
  let res = await run();
  if (res.status === 401 && realmOf(path) === 'public' && (await refreshPublicSession())) {
    if (mutating.has(method)) headers.set('X-CSRF-TOKEN', await csrf('public'));
    res = await run();
  }
  return res;
}

export const newId = () => crypto.randomUUID();
