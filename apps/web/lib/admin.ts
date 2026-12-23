import { api, req, type Schemas } from './api/client';

/** Pages through an id-ordered staff list endpoint that takes `after` and returns up to `size` rows. */
export async function pageAll<T extends { id: string }>(fetch: (after?: string) => Promise<T[]>, size = 50, maxPages = 20): Promise<T[]> {
  const out: T[] = []; let after: string | undefined;
  for (let i = 0; i < maxPages; i++) {
    const page = await fetch(after); out.push(...page);
    if (page.length < size) break; after = page[page.length - 1].id;
  }
  return out;
}

export const allJobs = () => pageAll<Schemas['JobSnapshot']>(after => req(() => api.GET('/api/v1/staff/web/jobs', { params: { query: { after } } })))
  .then(x => x.sort((a, b) => +new Date(b.createdAt) - +new Date(a.createdAt)));
export const allOrganizations = () => pageAll<Schemas['OrganizationSnapshot']>(after => req(() => api.GET('/api/v1/staff/web/organizations', { params: { query: { after } } })));

/** Organization names for staff screens; empty map when the member lacks ReviewOrganizations. */
export async function orgNames(): Promise<Map<string, string>> {
  try { return new Map((await allOrganizations()).map(o => [o.id, o.name])); } catch { return new Map(); }
}

export const auditActions: Record<string, string> = {
  'Audit.Read': 'قراءة سجل التدقيق', 'Audit.AccountHistoryRead': 'قراءة سجل حساب',
};
export const actionLabel = (a: string) => auditActions[a] ?? a.replace(/\./g, ' · ');
export const short = (id?: string | null) => (id ? id.slice(0, 8) : '—');

function offsetOf(zone: string, at: Date): string {
  const part = new Intl.DateTimeFormat('en-US', { timeZone: zone, timeZoneName: 'longOffset' }).formatToParts(at).find(p => p.type === 'timeZoneName')?.value ?? 'GMT';
  const m = /GMT([+-]\d{2}):?(\d{2})?/.exec(part);
  return m ? `${m[1]}:${m[2] ?? '00'}` : '+00:00';
}
/**
 * Builds an ISO timestamp for a wall-clock date/time in `zone`, with that zone's own UTC offset.
 * The API rejects appointments whose offset does not match the named time zone.
 */
export function zonedIso(date: string, time: string, zone: string): string {
  const naive = new Date(`${date}T${time}:00Z`);
  let off = offsetOf(zone, naive);
  const sign = off.startsWith('-') ? -1 : 1;
  const [h, m] = off.slice(1).split(':').map(Number);
  const instant = new Date(naive.getTime() - sign * (h * 60 + m) * 60000);
  off = offsetOf(zone, instant); // re-evaluate across DST boundaries
  return `${date}T${time}:00${off}`;
}
export const zones = ['Asia/Aden', 'Asia/Riyadh', 'Asia/Dubai', 'Africa/Cairo', 'Europe/Istanbul', 'Europe/London'];
