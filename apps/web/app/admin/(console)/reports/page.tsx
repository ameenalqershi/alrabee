'use client';
import Link from 'next/link';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged, errorText } from '@/lib/hooks';
import { short, actionLabel } from '@/lib/admin';
import { reportStatus, reportCategories, dateTime, ago } from '@/lib/format';
import { Confirm, Empty, Failure, LoadMore, Loading, PageHead, StatusBadge, Timeline, useToast } from '@/components/ui';

type Report = Schemas['StaffReport'];
type Cmd = 'BeginReview' | 'Resolve' | 'Dismiss';
const cmds: Record<Cmd, { label: string; from: string[]; danger?: boolean }> = {
  BeginReview: { label: 'بدء المراجعة', from: ['Submitted'] }, Resolve: { label: 'تمت المعالجة', from: ['Review'] }, Dismiss: { label: 'رفض البلاغ', from: ['Submitted', 'Review'], danger: true },
};

/** A12–A14 — job reports queue, detail and decisions with history. */
export default function Reports() {
  const toast = useToast();
  const [status, setStatus] = useState('Submitted');
  const [open, setOpen] = useState<string | null>(null);
  const [history, setHistory] = useState<Record<string, Schemas['ModerationDecision'][]>>({});
  const [act, setAct] = useState<{ r: Report; cmd: Cmd } | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const page = usePaged<Report, string>(after => req(() => api.GET('/api/v1/staff/web/reports', { params: { query: { status: status || undefined, after: after ?? undefined, limit: 25 } } })), [status]);

  async function toggle(r: Report) {
    if (open === r.id) { setOpen(null); return; }
    setOpen(r.id);
    if (!history[r.id]) req(() => api.GET('/api/v1/staff/web/reports/{id}/history', { params: { path: { id: r.id } } })).then(h => setHistory(x => ({ ...x, [r.id]: h }))).catch(() => {});
  }
  async function decide(reason: string) {
    if (!act) return;
    setPending(true); setError(undefined);
    try {
      const u = await req(() => api.POST('/api/v1/staff/web/reports/{id}/decisions', { params: { path: { id: act.r.id } }, body: { revision: act.r.revision, command: act.cmd, reason } }));
      page.setItems(x => x.map(r => (r.id === act.r.id ? { ...r, status: u.status, revision: r.revision + 1 } : r)).filter(r => !status || r.status === status || r.id === open));
      setHistory(x => { const c = { ...x }; delete c[act.r.id]; return c; }); setAct(null); toast('تم تسجيل القرار');
    } catch (e) { setError(errorText(e, { 409: 'تغيّر البلاغ منذ فتحه. حدّث الصفحة.' })); } finally { setPending(false); }
  }
  return (
    <>
      <PageHead title="البلاغات" subtitle="بلاغات المستخدمين على الإعلانات." />
      <div className="chips" style={{ marginBottom: 16 }}>{[['Submitted', 'مفتوحة'], ['Review', 'قيد المراجعة'], ['Resolved', 'تمت معالجتها'], ['Dismissed', 'مرفوضة'], ['', 'الكل']].map(([k, l]) => (
        <button key={k} className={`chip ${status === k ? 'on' : ''}`} onClick={() => setStatus(k)}>{l}</button>))}</div>
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} signInHref="/admin/login" /> : !page.items.length ? <Empty icon="🚩" title="لا توجد بلاغات بهذه الحالة" /> : (
        <div className="stack">
          {page.items.map(r => (
            <div key={r.id} className={`record ${r.status === 'Submitted' ? 'active' : ''}`}>
              <div className="body">
                <h3>{reportCategories[r.category as keyof typeof reportCategories] ?? r.category}</h3>
                <div className="meta">على <Link href={`/admin/jobs/${r.jobId}`}>الإعلان</Link> · من {short(r.reporterId)} · {ago(r.createdAt)}</div>
                <p className="pre small" style={{ marginBottom: 6 }}>{r.description}</p>
                <div className="tag row"><StatusBadge map={reportStatus} value={r.status} /><button className="btn link small" onClick={() => toggle(r)} aria-expanded={open === r.id}>{open === r.id ? 'إخفاء السجل' : 'السجل'}</button></div>
                {open === r.id && <div className="mt-16"><Timeline items={(history[r.id] ?? []).map((h, i) => ({ key: `${i}`, title: actionLabel(h.action), at: h.occurredAt, note: `${h.reason} — ${short(h.actorId)}` }))} empty="لا توجد قرارات بعد." /></div>}
              </div>
              <div className="row">{(Object.keys(cmds) as Cmd[]).filter(c => cmds[c].from.includes(r.status)).map(c => (
                <button key={c} className={`btn small ${cmds[c].danger ? 'ghost danger-text' : c === 'BeginReview' ? 'ghost' : ''}`} onClick={() => setAct({ r, cmd: c })}>{cmds[c].label}</button>))}</div>
            </div>
          ))}
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="بلاغ" />
        </div>
      )}
      <Confirm open={!!act} title={act ? `${cmds[act.cmd].label}؟` : ''} text={act?.cmd === 'Resolve' ? 'لإغلاق الإعلان المخالف استخدم صفحة الإعلان؛ هذا القرار يغلق البلاغ.' : undefined} reason
        confirmLabel={act ? cmds[act.cmd].label : ''} danger={act ? cmds[act.cmd].danger : false} pending={pending} error={error} onCancel={() => { setAct(null); setError(undefined); }} onConfirm={decide} />
      <p className="muted small">آخر تحديث {dateTime(new Date().toISOString())}</p>
    </>
  );
}
