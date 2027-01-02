'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { useStaffSession, can } from '@/lib/session';
import { orgNames } from '@/lib/admin';
import { staffingStatus, employmentTypes, workModes, date, ref } from '@/lib/format';
import { MessageThread } from '@/components/message-thread';
import { Back, Confirm, Failure, Loading, PageHead, StatusBadge, Timeline, useToast } from '@/components/ui';

type Command = 'BeginReview' | 'RequestInformation' | 'Approve' | 'Reject' | 'Cancel';
const commands: Record<Command, { label: string; title: string; danger?: boolean; reasonLabel: string; from: string[] }> = {
  BeginReview: { label: 'بدء المراجعة', title: 'بدء مراجعة الطلب؟', reasonLabel: 'ملاحظة', from: ['Submitted', 'CancellationRequested'] },
  RequestInformation: { label: 'طلب معلومات', title: 'طلب معلومات إضافية من جهة العمل', reasonLabel: 'المعلومات المطلوبة (تظهر لجهة العمل)', from: ['UnderReview'] },
  Approve: { label: 'اعتماد الاحتياج', title: 'اعتماد الاحتياج؟', reasonLabel: 'سبب الاعتماد', from: ['UnderReview'] },
  Reject: { label: 'رفض', title: 'رفض طلب الاحتياج؟', danger: true, reasonLabel: 'سبب الرفض', from: ['UnderReview'] },
  Cancel: { label: 'الموافقة على الإلغاء', title: 'إلغاء الطلب نهائياً؟', danger: true, reasonLabel: 'سبب القرار', from: ['CancellationRequested'] },
};

/** A27 / A28 / A38 / A39 — staffing request review: details, decisions with reasons, history and messages. */
export default function StaffingDetail() {
  const { id } = useParams<{ id: string }>();
  const { session } = useStaffSession();
  const toast = useToast();
  const data = useAsync(async () => {
    const [r, history, names] = await Promise.all([
      req(() => api.GET('/api/v1/staff/web/staffing-requests/{id}', { params: { path: { id } } })),
      req(() => api.GET('/api/v1/staff/web/staffing-requests/{id}/history', { params: { path: { id } } })),
      orgNames(),
    ]);
    return { r, history, org: names.get(r.organizationId) };
  }, [id]);
  const [cmd, setCmd] = useState<Command | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} signInHref="/admin/login" />;
  const { r, history, org } = data.data!;
  const available = (Object.keys(commands) as Command[]).filter(c => commands[c].from.includes(r.status));

  async function decide(reason: string) {
    if (!cmd) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/staff/web/staffing-requests/{id}/decisions', { params: { path: { id } }, body: { revision: r.revision, command: cmd, reason } }));
      toast('تم تسجيل القرار'); setCmd(null); data.reload();
    } catch (e) { setError(errorText(e, { 409: 'تغيّر الطلب منذ فتحه (ربما استكملته الجهة). حدّث الصفحة.' })); } finally { setPending(false); }
  }

  return (
    <>
      <Back href="/admin/staffing">طلبات الاحتياج</Back>
      <PageHead title={`${ref('REQ', r.id)} · ${r.title}`} subtitle={`${org ?? 'جهة العمل'} · أُرسل ${date(r.createdAt)}`}
        actions={<><StatusBadge map={staffingStatus} value={r.status} />
          {available.map(c => <button key={c} className={`btn ${commands[c].danger ? 'ghost danger-text' : c === 'Approve' || c === 'BeginReview' ? '' : 'ghost'}`} onClick={() => setCmd(c)}>{commands[c].label}</button>)}
          {r.status === 'Approved' && can(session, 'PrepareJob') && <Link className="btn" href={`/admin/jobs/new?staffing=${r.id}`}>إعداد إعلان</Link>}
        </>} />
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <div className="stack">
          <section className="card">
            <h2 className="card-title">تفاصيل الاحتياج</h2>
            <dl className="kv">
              <dt>جهة العمل</dt><dd>{org ?? <span className="ltr">{r.organizationId}</span>}</dd>
              <dt>العدد</dt><dd>{r.headcount}</dd><dt>المدينة</dt><dd>{r.city}</dd>
              <dt>نوع الدوام</dt><dd>{employmentTypes[r.employmentType]}</dd><dt>نمط العمل</dt><dd>{r.workMode ? workModes[r.workMode] : 'غير محدد'}</dd>
            </dl>
            <h3 className="mt-16">المتطلبات</h3><p className="pre">{r.requirements}</p>
          </section>
          <section className="card"><h2 className="card-title">سجل القرارات</h2>
            <Timeline items={[...history].map((h, i) => ({ key: `${i}`, title: `${h.actorKind === 'Staff' ? 'الإدارة' : 'جهة العمل'}: ${staffingStatus[h.fromStatus]?.text} ← ${staffingStatus[h.toStatus]?.text}`, at: h.occurredAt, note: h.reason, tone: staffingStatus[h.toStatus]?.tone }))} empty="لا توجد قرارات بعد." />
          </section>
        </div>
        <section className="card"><h2 className="card-title">المراسلات مع جهة العمل</h2><MessageThread requestId={id} status={r.status} side="Staff" /></section>
      </div>
      <Confirm open={!!cmd} title={cmd ? commands[cmd].title : ''} reason reasonLabel={cmd ? commands[cmd].reasonLabel : ''} confirmLabel={cmd ? commands[cmd].label : ''}
        danger={cmd ? commands[cmd].danger : false} pending={pending} error={error} onCancel={() => { setCmd(null); setError(undefined); }} onConfirm={decide} />
    </>
  );
}
