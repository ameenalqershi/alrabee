'use client';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { useStaffSession, can } from '@/lib/session';
import { actionLabel, short } from '@/lib/admin';
import { accountKinds, organizationStatus, date } from '@/lib/format';
import { Back, Confirm, Failure, Loading, PageHead, StatusBadge, Timeline, useToast } from '@/components/ui';

/** A03 / A04 — account detail with suspension / reinstatement (reason required) and decision history. */
export default function UserDetail() {
  const { id } = useParams<{ id: string }>();
  const { session } = useStaffSession();
  const toast = useToast();
  const data = useAsync(async () => {
    const [detail, moderation, history] = await Promise.all([
      req(() => api.GET('/api/v1/staff/web/accounts/{id}', { params: { path: { id } } })),
      req(() => api.GET('/api/v1/staff/web/accounts/{id}/moderation', { params: { path: { id } } })),
      can(session, 'ReadAudit') ? req(() => api.GET('/api/v1/staff/web/operations/accounts/{id}/history', { params: { path: { id } } })).catch(() => []) : Promise.resolve([]),
    ]);
    return { detail, moderation, history };
  }, [id]);
  const [ask, setAsk] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} signInHref="/admin/login" />;
  const { detail, moderation, history } = data.data!;
  const a = detail.account;
  const suspend = !moderation.suspended;

  async function confirm(reason: string) {
    setPending(true); setError(undefined);
    try { await req(() => api.PUT('/api/v1/staff/web/accounts/{id}/moderation', { params: { path: { id } }, body: { revision: moderation.revision, suspended: suspend, reason } })); toast(suspend ? 'تم إيقاف الحساب وإنهاء جلساته' : 'أُعيد تفعيل الحساب'); setAsk(false); data.reload(); }
    catch (e) { setError(errorText(e, { 409: 'تغيّرت حالة الحساب. حدّث الصفحة.' })); } finally { setPending(false); }
  }
  return (
    <>
      <Back href="/admin/users">المستخدمون</Back>
      <PageHead title={a.erased ? 'حساب محذوف' : a.displayName} subtitle={`${accountKinds[a.kind]} · سُجّل ${date(a.createdAt)}`}
        actions={<>{a.erased ? <span className="badge">محذوف</span> : moderation.suspended ? <span className="badge danger">موقوف</span> : <span className="badge ok">نشط</span>}
          {!a.erased && <button className={`btn ${suspend ? 'ghost danger-text' : ''}`} onClick={() => setAsk(true)}>{suspend ? 'إيقاف الحساب' : 'إعادة التفعيل'}</button>}</>} />
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card"><h2 className="card-title">بيانات الحساب</h2>
          <dl className="kv">
            <dt>البريد</dt><dd className="ltr">{a.email ?? '—'}</dd><dt>تأكيد البريد</dt><dd>{a.emailConfirmed ? 'مؤكد' : 'غير مؤكد'}</dd>
            <dt>الهاتف</dt><dd className="ltr">{detail.phoneNumber ?? '—'}</dd><dt>المعرّف</dt><dd className="ltr small">{a.userId}</dd>
            {a.kind === 'Candidate' ? <><dt>طلبات التوظيف</dt><dd>{detail.applications}</dd></> : <><dt>طلبات الاحتياج</dt><dd>{detail.staffingRequests}</dd></>}
          </dl>
          {detail.organizations.length > 0 && <><h3 className="mt-16">جهات العمل</h3>
            <div className="stack">{detail.organizations.map(o => <div key={o.id} className="row" style={{ justifyContent: 'space-between' }}><span>{o.name} <span className="muted small">({o.role === 'Owner' ? 'مالك' : o.role})</span></span><StatusBadge map={organizationStatus} value={o.status} /></div>)}</div></>}
        </section>
        <section className="card"><h2 className="card-title">سجل القرارات</h2>
          {can(session, 'ReadAudit') ? <Timeline items={history.map((h, i) => ({ key: `${i}`, title: actionLabel(h.action), at: h.occurredAt, note: `${h.reason} — ${short(h.actorId)}` }))} empty="لا توجد قرارات على هذا الحساب." />
            : <p className="muted">يتطلب عرض السجل صلاحية قراءة التدقيق.</p>}
        </section>
      </div>
      <Confirm open={ask} title={suspend ? 'إيقاف الحساب؟' : 'إعادة تفعيل الحساب؟'} text={suspend ? 'سيُمنع المستخدم من الدخول وتُنهى جلساته الحالية.' : 'سيتمكن المستخدم من الدخول مجدداً.'}
        reason confirmLabel={suspend ? 'إيقاف' : 'إعادة التفعيل'} danger={suspend} pending={pending} error={error} onCancel={() => { setAsk(false); setError(undefined); }} onConfirm={confirm} />
    </>
  );
}
