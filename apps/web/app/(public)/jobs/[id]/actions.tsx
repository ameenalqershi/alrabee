'use client';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { api, req } from '@/lib/api/client';
import { usePublicSession } from '@/lib/session';
import { useToast } from '@/components/ui';
import { errorText } from '@/lib/hooks';
import { applicationFor, type OwnApplication } from '@/lib/applications';

export default function JobActions({ jobId, title }: { jobId: string; title: string }) {
  const { session, ready } = usePublicSession();
  const toast = useToast();
  const [saved, setSaved] = useState<boolean | null>(null);
  const [busy, setBusy] = useState(false);
  const [applied, setApplied] = useState<OwnApplication | null>(null);
  const candidate = session?.accountKind === 'Candidate';

  useEffect(() => {
    if (!candidate) return;
    // Saved state: scan the candidate's own saved list (bounded keyset pages).
    (async () => {
      let cursor = null as { savedAt: string; jobId: string } | null;
      for (let i = 0; i < 10; i++) {
        const p = await req(() => api.GET('/api/v1/web/candidate/saved-jobs', { params: { query: { limit: 50, beforeSavedAt: cursor?.savedAt, beforeJobId: cursor?.jobId } } }));
        if (p.items.some(x => x.jobId === jobId)) { setSaved(true); return; }
        if (!p.next) break;
        cursor = p.next as typeof cursor;
      }
      setSaved(false);
    })().catch(() => setSaved(false));
  }, [candidate, jobId]);

  useEffect(() => {
    if (!candidate) return;
    applicationFor(jobId).then(setApplied).catch(() => {});
  }, [candidate, jobId]);

  async function toggle() {
    setBusy(true);
    try {
      if (saved) await req(() => api.DELETE('/api/v1/web/candidate/saved-jobs/{id}', { params: { path: { id: jobId } } }));
      else await req(() => api.PUT('/api/v1/web/candidate/saved-jobs/{id}', { params: { path: { id: jobId } } }));
      setSaved(!saved);
      toast(saved ? 'أزيلت الوظيفة من المحفوظات' : 'حُفظت الوظيفة');
    } catch (e) { toast(errorText(e), 'error'); } finally { setBusy(false); }
  }

  async function share() {
    const url = location.href;
    try {
      if (navigator.share) await navigator.share({ title, url });
      else { await navigator.clipboard.writeText(url); toast('نُسخ رابط الوظيفة'); }
    } catch { /* user cancelled */ }
  }

  const loginNext = (to: string) => `/login?next=${encodeURIComponent(to)}`;
  if (!ready) return <div className="skeleton" style={{ height: 150 }} />;
  if (session?.accountKind === 'Employer') {
    return <div className="alert info">التقديم متاح لحسابات الباحثين عن عمل. يمكنك متابعة احتياجاتك من <Link className="bold" href="/employer">لوحة جهتك</Link>.</div>;
  }
  return (
    <div className="stack">
      {applied ? <>
        <div className="alert info">{applied.status === 'Withdrawn' ? 'سحبت طلبك على هذه الوظيفة ولا يمكن التقديم عليها مرة أخرى.' : 'سبق أن قدّمت على هذه الوظيفة.'}</div>
        <Link className="btn block" href={`/candidate/applications/${applied.id}`}>متابعة طلبي</Link>
      </> : <Link className="btn block" href={candidate ? `/jobs/${jobId}/apply` : loginNext(`/jobs/${jobId}/apply`)}>قدّم الآن</Link>}
      {candidate
        ? <button className="btn ghost block" onClick={toggle} disabled={busy || saved === null} aria-pressed={!!saved}>{busy && <span className="spinner" />}{saved ? 'محفوظة ✓ — إزالة' : 'حفظ الوظيفة'}</button>
        : <Link className="btn ghost block" href={loginNext(`/jobs/${jobId}`)}>سجّل الدخول لحفظ الوظيفة</Link>}
      <button className="btn link small" onClick={share}>شارك هذه الوظيفة مع أصدقائك</button>
      {candidate && <Link className="small muted" href={`/jobs/${jobId}/report`}>الإبلاغ عن هذا الإعلان</Link>}
    </div>
  );
}
