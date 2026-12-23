import 'server-only';
import type { components } from './api/schema';

type S = components['schemas'];
const origin = process.env.ALRABEE_API_ORIGIN ?? 'https://127.0.0.1:8443';

/** Anonymous server-side read of public API data (jobs, companies). Returns null on 404. */
export async function publicGet<T>(path: string, query?: Record<string, string | string[] | undefined>): Promise<T | null> {
  const url = new URL(path, origin);
  for (const [k, v] of Object.entries(query ?? {})) {
    if (v == null || v === '') continue;
    for (const one of Array.isArray(v) ? v : [v]) if (one) url.searchParams.append(k, one);
  }
  const res = await fetch(url, { cache: 'no-store', headers: { Accept: 'application/json' } });
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`API ${res.status}`);
  return (await res.json()) as T;
}

export type PublicJobPage = S['PublicJobPage'];
export type PublicJobDetail = S['PublicJobDetailResponse'];
export type PublicOrganizationPage = S['PublicOrganizationPage'];
export type PublicOrganizationProfile = S['PublicOrganizationProfile'];
