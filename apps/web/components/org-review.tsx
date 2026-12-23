'use client';
import { useMemo, useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { allOrganizations } from '@/lib/admin';
import { organizationStatus, date } from '@/lib/format';
import { Confirm, Empty, Failure, Loading, PageHead, StatusBadge, useToast } from './ui';

type Org = Schemas['OrganizationSnapshot'];
type Target = 'Verified' | 'Suspended' | 'Pending';
const labels: Record<Target, string> = { Verified: 'توثيق', Suspended: 'إيقاف', Pending: 'إعادة للتحقق' };

/** A05–A08 — organization directory (all) and verification queue (pending only). */
export function OrganizationReview({ pendingOnly }: { pendingOnly?: boolean }) {
  const toast = useToast();
  const list = useAsync(() => allOrganizations(), []);
  const [q, setQ] = useState('');
  const [status, setStatus] = useState(pendingOnly ? 'Pending' : '');
  const [act, setAct] = useState<{ o: Org; to: Target } | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const rows = useMemo(() => (list.data ?? []).filter(o => (!status || o.status === status) && (!q.trim() || `${o.name} ${o.city ?? ''} ${o.contactEmail ?? ''} ${o.sector ?? ''}`.toLowerCase().includes(q.trim().toLowerCase())))
    .sort((a, b) => +new Date(b.createdAt) - +new Date(a.createdAt)), [list.data, q, status]);

  async function review(reason: string) {
    if (!act) return;
    setPending(true); setError(undefined);
    try {
      const u = await req(() => api.POST('/api/v1/staff/web/organizations/{id}/review', { params: { path: { id: act.o.id } }, body: { version: act.o.version, status: act.to, reason } }));
      list.set((list.data ?? []).map(o => (o.id === u.id ? u : o))); setAct(null); toast(`تم: ${labels[act.to]} ${u.name}`);
    } catch (e) { setError(errorText(e, { 409: 'عدّلت الجهة بياناتها منذ فتح الصفحة. حدّث وراجع من جديد.' })); } finally { setPending(false); }
  }

  return (
    <>
      <PageHead title={pendingOnly ? 'طلبات التحقق' : 'الشركات'} subtitle={pendingOnly ? 'تحقق من بيانات جهات العمل قبل توثيقها.' : 'جهات العمل المسجلة وحالة توثيقها.'} />
      <div className="card tight row" style={{ marginBottom: 16 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} placeholder="ابحث بالاسم أو المدينة أو البريد" aria-label="بحث" value={q} onChange={e => setQ(e.target.value)} />
        {!pendingOnly && <select className="select" aria-label="الحالة" value={status} onChange={e => setStatus(e.target.value)}><option value="">كل الحالات</option>{Object.entries(organizationStatus).map(([k, v]) => <option key={k} value={k}>{v.text}</option>)}</select>}
      </div>
      {list.loading ? <Loading /> : list.error ? <Failure error={list.error} retry={list.reload} signInHref="/admin/login" /> : !rows.length ? <Empty icon="🏢" title={pendingOnly ? 'لا توجد طلبات تحقق معلقة' : 'لا توجد جهات مطابقة'} /> : (
        <div className="stack">{rows.map(o => (
          <div key={o.id} className="record">
            <div className="body">
              <h3>{o.name} {o.publicListing && <span className="badge info small">طلبت الظهور في الدليل</span>}</h3>
              <div className="meta">{[o.sector, o.city].filter(Boolean).join(' · ')} · <span className="ltr">{o.contactEmail}</span> · <span className="ltr">{o.contactPhone}</span>{o.website && <> · <a href={o.website} target="_blank" rel="noopener noreferrer nofollow" className="ltr">{o.website}</a></>}</div>
              {o.summary && <p className="small pre muted">{o.summary}</p>}
              <div className="tag row"><StatusBadge map={organizationStatus} value={o.status} /><span className="muted small">سُجّلت {date(o.createdAt)}</span></div>
            </div>
            <div className="row">
              {/* Allowed reviews: Pending → Verified | Suspended, Verified → Suspended, Suspended → Pending. */}
              {o.status === 'Pending' && <button className="btn small" onClick={() => setAct({ o, to: 'Verified' })}>توثيق</button>}
              {o.status !== 'Suspended' && <button className="btn ghost small danger-text" onClick={() => setAct({ o, to: 'Suspended' })}>إيقاف</button>}
              {o.status === 'Suspended' && <button className="btn ghost small" onClick={() => setAct({ o, to: 'Pending' })}>إعادة للتحقق</button>}
            </div>
          </div>
        ))}</div>
      )}
      <Confirm open={!!act} title={act ? `${labels[act.to]} «${act.o.name}»؟` : ''} text={act?.to === 'Suspended' ? 'لن تتمكن الجهة من إرسال طلبات احتياج جديدة وستُخفى من الدليل.' : act?.to === 'Verified' ? 'ستتمكن الجهة من الظهور في دليل الشركات إن طلبت ذلك.' : undefined}
        reason confirmLabel={act ? labels[act.to] : ''} danger={act?.to === 'Suspended'} pending={pending} error={error} onCancel={() => { setAct(null); setError(undefined); }} onConfirm={review} />
    </>
  );
}
