'use client';
import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from './api/client';

export type Async<T> = { data: T | undefined; error: unknown; loading: boolean; reload: () => void; set: (v: T) => void };

/** Loads data on mount and whenever deps change; stale responses from earlier deps are ignored. */
export function useAsync<T>(load: () => Promise<T>, deps: unknown[] = [], enabled = true): Async<T> {
  const [data, setData] = useState<T>();
  const [error, setError] = useState<unknown>();
  const [loading, setLoading] = useState(enabled);
  const [tick, setTick] = useState(0);
  const seq = useRef(0);
  useEffect(() => {
    if (!enabled) { setLoading(false); return; }
    const id = ++seq.current;
    setLoading(true); setError(undefined);
    load().then(v => { if (id === seq.current) { setData(v); setLoading(false); } },
      e => { if (id === seq.current) { setError(e); setLoading(false); } });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick, enabled]);
  const reload = useCallback(() => setTick(t => t + 1), []);
  return { data, error, loading, reload, set: setData };
}

/** Wraps a mutation: tracks pending state and exposes a user-facing Arabic error message. */
export function useAction<A extends unknown[], R>(fn: (...a: A) => Promise<R>) {
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const run = useCallback(async (...a: A): Promise<R | undefined> => {
    setPending(true); setError(undefined);
    try { return await fn(...a); } catch (e) { setError(errorText(e)); return undefined; } finally { setPending(false); }
  }, [fn]);
  return { run, pending, error, setError };
}

export function errorText(e: unknown, overrides: Partial<Record<number, string>> = {}): string {
  const status = e instanceof ApiError ? e.status : -1;
  if (overrides[status]) return overrides[status]!;
  switch (status) {
    case 0: return 'تعذر الاتصال بالخادم. تحقق من اتصالك بالإنترنت ثم أعد المحاولة.';
    case 400: return 'تحقق من البيانات المدخلة؛ بعض الحقول غير صحيحة أو ناقصة.';
    case 401: return 'انتهت جلستك. سجّل الدخول من جديد للمتابعة.';
    case 403: return 'لا تملك صلاحية تنفيذ هذا الإجراء.';
    case 404: return 'العنصر المطلوب غير موجود أو لم يعد متاحاً.';
    case 409: return 'تغيرت البيانات منذ آخر تحميل أو لا تسمح حالتها الحالية بهذا الإجراء. حدّث الصفحة وحاول مجدداً.';
    case 413: return 'حجم الملف أكبر من الحد المسموح (5 ميجابايت).';
    case 415: return 'نوع الملف غير مدعوم. يُقبل ملف PDF فقط.';
    case 429: return 'محاولات كثيرة خلال وقت قصير. انتظر قليلاً ثم أعد المحاولة.';
    case 503: return 'الخدمة غير متاحة مؤقتاً. حاول بعد قليل.';
    default: return 'حدث خطأ غير متوقع. حاول مرة أخرى.';
  }
}

/** Keyset "load more" pagination: `fetchPage(cursor)` returns items plus the next cursor (or null). */
export function usePaged<T, C>(fetchPage: (cursor: C | null) => Promise<{ items: T[]; next?: C | null }>, deps: unknown[] = [], enabled = true) {
  const [items, setItems] = useState<T[]>([]);
  const [next, setNext] = useState<C | null>(null);
  const [loading, setLoading] = useState(enabled);
  const [more, setMore] = useState(false);
  const [error, setError] = useState<unknown>();
  const [tick, setTick] = useState(0);
  const seq = useRef(0);
  useEffect(() => {
    if (!enabled) { setLoading(false); return; }
    const id = ++seq.current;
    setLoading(true); setError(undefined);
    fetchPage(null).then(p => { if (id === seq.current) { setItems(p.items); setNext(p.next ?? null); setLoading(false); } },
      e => { if (id === seq.current) { setError(e); setLoading(false); } });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick, enabled]);
  const loadMore = useCallback(async () => {
    if (next == null) return;
    const id = seq.current;
    setMore(true);
    try { const p = await fetchPage(next); if (id === seq.current) { setItems(x => [...x, ...p.items]); setNext(p.next ?? null); } }
    catch (e) { setError(e); } finally { setMore(false); }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [next, ...deps]);
  return { items, setItems, hasMore: next != null, loadMore, loading, loadingMore: more, error, reload: () => setTick(t => t + 1) };
}
