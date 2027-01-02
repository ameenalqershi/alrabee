'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { staffingStatus, employmentTypes, workModes, date, dateTime, ref } from '@/lib/format';
import { MessageThread } from '@/components/message-thread';
import { Alert, Back, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

const next: Record<string, string> = {
  Submitted: 'استلمت الإدارة طلبك وستبدأ مراجعته قريباً.',
  UnderReview: 'تراجع الإدارة متطلبات الخبرة والمؤهلات.',
  NeedsInformation: 'طلبت الإدارة معلومات إضافية؛ استكمل الطلب لمتابعة المراجعة.',
  Approved: 'اعتُمد الاحتياج؛ تُعد الإدارة الإعلان وتنشره وتدير المتقدمين.',
  Rejected: 'لم يُعتمد الطلب. يمكنك مراسلة الإدارة لمعرفة التفاصيل أو إرسال طلب جديد.',
  CancellationRequested: 'طلب الإلغاء بانتظار مراجعة الإدارة.',
  Cancelled: 'أُلغي الطلب.',
};

/** R03 — staffing request detail with next step, admin note, actions and the message thread. */
export default function RequestDetail() {
  const { id } = useParams<{ id: string }>();
  const r = useAsync(() => req(() => api.GET('/api/v1/web/employer/staffing-requests/{id}', { params: { path: { id } } })), [id]);
  if (r.loading) return <Loading />;
  if (r.error) return <Failure error={r.error} retry={r.reload} />;
  const s = r.data!;
  const canCancel = ['Submitted', 'UnderReview', 'NeedsInformation', 'Approved'].includes(s.status);
  return (
    <>
      <Back href="/employer/requests">طلباتي</Back>
      <PageHead title={`${ref('REQ', s.id)} · ${s.title}`} subtitle={`أُرسل ${date(s.createdAt)} · آخر تحديث ${dateTime(s.updatedAt)}`}
        actions={<>
          <StatusBadge map={staffingStatus} value={s.status} />
          {s.status === 'NeedsInformation' && <Link className="btn" href={`/employer/requests/${id}/clarify`}>استكمال الطلب</Link>}
          {canCancel && <Link className="btn ghost danger-text" href={`/employer/requests/${id}/cancel`}>طلب إلغاء</Link>}
        </>} />
      {s.status === 'NeedsInformation' && s.clarificationMessage && <Alert tone="warn"><span className="bold">ملاحظات الإدارة: </span><span className="pre">{s.clarificationMessage}</span></Alert>}
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <h2 className="card-title">تفاصيل الاحتياج</h2>
          <dl className="kv">
            <dt>المسمى</dt><dd>{s.title}</dd>
            <dt>العدد</dt><dd>{s.headcount}</dd>
            <dt>المدينة</dt><dd>{s.city}</dd>
            <dt>نوع الدوام</dt><dd>{employmentTypes[s.employmentType]}</dd>
            <dt>نمط العمل</dt><dd>{s.workMode ? workModes[s.workMode] : 'غير محدد'}</dd>
          </dl>
          <h3 className="mt-16">المتطلبات والملاحظات</h3>
          <p className="pre">{s.requirements}</p>
        </section>
        <div className="stack">
          <section className="card"><h2 className="card-title">الخطوة التالية</h2><p style={{ margin: 0 }}>{next[s.status]}</p></section>
          <section className="card"><h2 className="card-title">التواصل بشأن الطلب</h2><MessageThread requestId={id} status={s.status} side="Employer" /></section>
        </div>
      </div>
    </>
  );
}
