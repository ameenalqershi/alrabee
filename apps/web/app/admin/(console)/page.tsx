'use client';
import Link from 'next/link';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { useStaffSession, canAny } from '@/lib/session';
import { dateTime, num } from '@/lib/format';
import { Bars } from '@/components/charts';
import { Failure, Loading, PageHead, Stat } from '@/components/ui';

/** A01 — administration overview built from the live staff dashboard counters. */
export default function AdminHome() {
  const { session } = useStaffSession();
  const d = useAsync(() => req(() => api.GET('/api/v1/staff/web/dashboard')), []);
  if (d.loading) return <Loading rows={4} />;
  if (d.error) return <Failure error={d.error} retry={d.reload} signInHref="/admin/login" />;
  const { staffing: s, advertisements: a, applications: p, interviews: i, asOf } = d.data!;
  const queue = [
    canAny(session, 'ReviewStaffing') && [`${num(s.submitted)} طلب احتياج جديد`, '/admin/staffing?status=Submitted'],
    canAny(session, 'ReviewStaffing') && s.cancellationRequested > 0 && [`${num(s.cancellationRequested)} طلب إلغاء بانتظار القرار`, '/admin/staffing?status=CancellationRequested'],
    canAny(session, 'PublishJob') && a.pending > 0 && [`${num(a.pending)} إعلان بانتظار النشر`, '/admin/jobs?status=Pending'],
    canAny(session, 'ManageApplications') && [`${num(p.submitted)} طلب توظيف لم يُراجع`, '/admin/applications'],
    canAny(session, 'CoordinateInterviews') && i.invited > 0 && [`${num(i.invited)} مقابلة بانتظار رد المرشح`, '/admin/interviews'],
  ].filter(Boolean) as [string, string][];
  return (
    <>
      <PageHead title="نظرة عامة" subtitle={`آخر تحديث ${dateTime(asOf)}`} actions={<button className="btn ghost small" onClick={d.reload}>تحديث</button>} />
      <div className="grid-4" style={{ marginBottom: 20 }}>
        <Stat label="طلبات احتياج مفتوحة" value={num(s.submitted + s.underReview + s.needsInformation)} href="/admin/staffing" />
        <Stat label="إعلانات منشورة" value={num(a.publiclyVisible)} href="/admin/jobs?status=Published" />
        <Stat label="طلبات توظيف" value={num(p.total)} href="/admin/applications" />
        <Stat label="مقابلات مؤكدة" value={num(i.confirmed)} href="/admin/interviews" />
      </div>
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <h2 className="card-title">مسار طلبات التوظيف</h2>
          <Bars label="طلبات التوظيف حسب الحالة" data={[['مستلمة', p.submitted], ['مراجعة', p.review], ['مقابلة', p.interview], ['مقبولة', p.accepted], ['غير مقبولة', p.rejected], ['مسحوبة', p.withdrawn]]} />
        </section>
        <section className="card">
          <h2 className="card-title">يحتاج إجراءك</h2>
          {queue.length === 0 ? <p className="muted">لا توجد مهام معلقة ضمن صلاحياتك.</p> : (
            <ul className="stack" style={{ listStyle: 'none', padding: 0, margin: 0 }}>{queue.map(([t, h]) => <li key={h}><Link href={h} className="record" style={{ padding: '12px 16px' }}><span className="body bold">{t}</span><span>←</span></Link></li>)}</ul>
          )}
          <Link href="/admin/stats" className="btn ghost small mt-16">الإحصاءات التفصيلية</Link>
        </section>
      </div>
    </>
  );
}
