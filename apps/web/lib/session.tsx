'use client';
import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, req, resetCsrf, rememberSession, ApiError, type Schemas } from './api/client';

type PublicSession = Schemas['SessionResponse'];
type StaffSession = Schemas['StaffSessionResponse'];

type Ctx<T> = { session: T | null; ready: boolean; refresh: () => Promise<T | null>; signOut: () => Promise<void> };
const PublicCtx = createContext<Ctx<PublicSession>>({ session: null, ready: false, refresh: async () => null, signOut: async () => {} });
const StaffCtx = createContext<Ctx<StaffSession>>({ session: null, ready: false, refresh: async () => null, signOut: async () => {} });

async function currentPublic(): Promise<PublicSession | null> {
  try { const s = await req(() => api.GET('/api/v1/web/sessions/current')); rememberSession(true); return s; }
  catch (e) { if (e instanceof ApiError && (e.status === 401 || e.status === 503)) return null; throw e; }
}
async function currentStaff(): Promise<StaffSession | null> {
  try { return await req(() => api.GET('/api/v1/staff/web/sessions/current'), { retry: false }); }
  catch (e) { if (e instanceof ApiError && (e.status === 401 || e.status === 503 || e.status === 403)) return null; throw e; }
}

export function PublicSessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<PublicSession | null>(null);
  const [ready, setReady] = useState(false);
  const refresh = useCallback(async () => {
    const s = await currentPublic().catch(() => null);
    setSession(s); setReady(true); return s;
  }, []);
  useEffect(() => { void refresh(); }, [refresh]);
  const signOut = useCallback(async () => {
    try { await req(() => api.POST('/api/v1/web/sessions/logout'), { retry: false }); } catch { /* already signed out */ }
    resetCsrf('public'); rememberSession(false); setSession(null);
  }, []);
  return <PublicCtx.Provider value={{ session, ready, refresh, signOut }}>{children}</PublicCtx.Provider>;
}

export function StaffSessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<StaffSession | null>(null);
  const [ready, setReady] = useState(false);
  const refresh = useCallback(async () => {
    const s = await currentStaff().catch(() => null);
    setSession(s); setReady(true); return s;
  }, []);
  useEffect(() => { void refresh(); }, [refresh]);
  const signOut = useCallback(async () => {
    try { await req(() => api.POST('/api/v1/staff/web/sessions/logout'), { retry: false }); } catch { /* already signed out */ }
    resetCsrf('staff'); setSession(null);
  }, []);
  return <StaffCtx.Provider value={{ session, ready, refresh, signOut }}>{children}</StaffCtx.Provider>;
}

export const usePublicSession = () => useContext(PublicCtx);
export const useStaffSession = () => useContext(StaffCtx);
export const can = (s: StaffSession | null, ...perms: string[]) => !!s && perms.every(p => (s.permissions as string[] | undefined)?.includes(p));
/** The platform-wide counters cover every recruitment area, so the API shows them only to staff who hold all four grants. */
export const canSeeTotals = (s: StaffSession | null) => can(s, 'ReviewStaffing', 'PublishJob', 'ManageApplications', 'CoordinateInterviews');
export const canAny = (s: StaffSession | null, ...perms: string[]) => !!s && perms.some(p => (s.permissions as string[] | undefined)?.includes(p));
