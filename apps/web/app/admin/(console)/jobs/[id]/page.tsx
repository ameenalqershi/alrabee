'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { useStaffSession, can } from '@/lib/session';
import { orgNames, short } from '@/lib/admin';
import { jobStatus, jobMeta, date, ref } from '@/lib/format';
import { Back, Confirm, Failure, Loading, PageHead, StatusBadge, Timeline, useToast } from '@/components/ui';

type Cmd = 'SubmitForPublication' | 'Publish' | 'Reject' | 'Close';
const cmds: Record<Cmd, { label: string; title: string; perm: string; from: string[]; danger?: boolean }> = {
  SubmitForPublication: { label: 'إرسال للنشر', title: 'إرسال الإعلان لاعتماد النشر؟', perm: 'PrepareJob', from: ['Draft'] },
  Publish: { label: 'نشر الإعلان', title: 'نشر الإعلان للزوار؟', perm: 'PublishJob', from: ['Pending'] },
  Reject: { label: 'رفض النشر', title: 'رفض نشر الإعلان؟', perm: 'PublishJob', from: ['Pending'], danger: true },
  Close: { label: 'إغلاق الإعلان', title: 'إغلاق الإعلان؟ لن يستقبل طلبات جديدة.', perm: 'CloseJob', from: ['Draft', 'Pending', 'Published'], danger: true },
};

/** A11 / A30 / A32 — advertisement preview, publication workflow and revision history. */
export default function JobDetail() {
  const { id } = useParams<{ id: string }>();
  const { session } = useStaffSession();
  const toast = useToast();
  const data = useAsync(async () => {
    const [j, history, names] = await Promise.all([
      req(() => api.GET('/api/v1/staff/web/jobs/{id}', { params: { path: { id } } })),
      req(() => api.GET('/api/v1/staff/web/jobs/{id}/history', { params: { path: { id } } })),
      orgNames(),
    ]);
    return { j, history, org: names.get(j.organizationId) };
  }, [id]);
  const [cmd, setCmd] = useState<Cmd | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} signInHref="/admin/login" />;
  const { j, history, org } = data.data!;
  const actions = (Object.keys(cmds) as Cmd[]).filter(c => cmds[c].from.includes(j.status) && can(session, cmds[c].perm));
  const editable = ['Draft', 'Pending', 'Published'].includes(j.status) && can(session, 'EditJob');

  async function decide(reason: string) {
    if (!cmd) return;
    setPending(true); setError(undefined);
    try { await req(() => api.POST('/api/v1/staff/web/jobs/{id}/decisions', { params: { path: { id } }, body: { revision: j.revision, command: cmd, reason } })); toast('تم تحديث حالة الإعلان'); setCmd(null); data.reload(); }
    catch (e) { setError(errorText(e, { 409: 'تغيّر الإعلان منذ فتحه. حدّث الصفحة.' })); } finally { setPending(false); }
  }

  return (
    <>
      <Back href="/admin/jobs">الإعلانات</Back>
      <PageHead title={j.title} subtitle={`${jobMeta(j)} · ${org ?? 'جهة العمل'} (لا يظهر للزوار) · مراجعة ${j.revision}`}
        actions={<><StatusBadge map={jobStatus} value={j.status} />
          {editable && <Link className="btn ghost" href={`/admin/jobs/${id}/edit`}>تعديل</Link>}
          {j.status === 'Published' && <Link className="btn ghost" href={`/jobs/${id}`} target="_blank">عرض كما يراه الزائر ↗</Link>}
          {can(session, 'ManageApplications') && j.status !== 'Draft' && <Link className="btn ghost" href={`/admin/jobs/${id}/candidates`}>المتقدمون</Link>}
          {actions.map(c => <button key={c} className={`btn ${cmds[c].danger ? 'ghost danger-text' : ''}`} onClick={() => setCmd(c)}>{cmds[c].label}</button>)}
        </>} />
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <h2 className="card-title">معاينة الإعلان</h2>
          <dl className="kv">
            <dt>جهة العمل للزائر</dt><dd>سرية (الربيع)</dd><dt>التصنيف</dt><dd>{j.category ?? '—'}</dd>
            <dt>الخبرة</dt><dd>{j.minimumExperienceYears != null ? `${j.minimumExperienceYears} سنوات+` : '—'}</dd>
            <dt>النشر</dt><dd>{j.publishedAt ? date(j.publishedAt) : 'غير منشور'}</dd><dt>الانتهاء</dt><dd>{j.expiresAt ? date(j.expiresAt) : 'بدون'}</dd>
            <dt>طلب الاحتياج</dt><dd><Link href={`/admin/staffing/${j.staffingRequestId}`}>{ref('REQ', j.staffingRequestId)}</Link></dd>
          </dl>
          <p className="pre mt-16">{j.description}</p>
        </section>
        <section className="card"><h2 className="card-title">سجل المراجعات</h2>
          <Timeline items={history.map(h => ({ key: `${h.revision}-${h.action}`, title: `${h.fromStatus ? `${jobStatus[h.fromStatus]?.text} ← ` : ''}${jobStatus[h.toStatus]?.text} · ${h.action}`, at: h.occurredAt, note: `${h.reason}${h.actorUserId ? ` — ${short(h.actorUserId)}` : ''}`, tone: jobStatus[h.toStatus]?.tone }))} />
        </section>
      </div>
      <Confirm open={!!cmd} title={cmd ? cmds[cmd].title : ''} reason confirmLabel={cmd ? cmds[cmd].label : ''} danger={cmd ? cmds[cmd].danger : false}
        pending={pending} error={error} onCancel={() => { setCmd(null); setError(undefined); }} onConfirm={decide} />
    </>
  );
}
