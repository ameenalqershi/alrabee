'use client';
import Link from 'next/link';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { useStaffSession, canAny, canSeeTotals } from '@/lib/session';
import { dateTime, num } from '@/lib/format';
import { allOrganizations } from '@/lib/admin';
import { adminNav } from '@/components/chrome';
import { Bars } from '@/components/charts';
import { Failure, Loading, PageHead, Stat } from '@/components/ui';

function Queue({ rows }: { rows: [string, string][] }) {
  return <ul className="stack" style={{ listStyle: 'none', padding: 0, margin: 0 }}>{rows.map(([t, h]) => <li key={h}><Link href={h} className="record" style={{ padding: '12px 16px' }}><span className="body bold">{t}</span><span>←</span></Link></li>)}</ul>;
}

/** A01 — administration overview built from the live staff dashboard counters. */
export default function AdminHome() {
  const { session } = useStaffSession();
  const totals = canSeeTotals(session);
  const d = useAsync(async () => {
    const [dash, orgs, reports] = await Promise.all([
      totals ? req(() => api.GET('/api/v1/staff/web/dashboard')) : null,
      canAny(session, 'ReviewOrganizations') ? allOrganizations() : [],
      canAny(session, 'ReviewReports') ? req(() => api.GET('/api/v1/staff/web/reports', { params: { query: { status: 'Submitted', limit: 25 } } })) : null,
    ]);
    return { dash, pendingOrgs: orgs.filter(o => o.status === 'Pending').length, reports: reports ? `${reports.items.length}${reports.next ? '+' : ''}` : '0' };
  }, []);
  if (d.loading) return <Loading rows={4} />;
  if (d.error) return <Failure error={d.error} retry={d.reload} signInHref="/admin/login" />;
  const { dash, pendingOrgs, reports } = d.data!;
  const reviews = [
    pendingOrgs > 0 && [`جهات عمل بانتظار التحقق: ${num(pendingOrgs)}`, '/admin/verifications'],
    reports !== '0' && [`بلاغات مفتوحة: ${reports}`, '/admin/reports'],
  ].filter(Boolean) as [string, string][];
  if (!dash) return (
    <>
      <PageHead title="نظرة عامة" subtitle="الأقسام المتاحة ضمن صلاحياتك." actions={<button className="btn ghost small" onClick={d.reload}>تحديث</button>} />
      {reviews.length > 0 && <section className="card" style={{ marginBottom: 20 }}><h2 className="card-title">يحتاج إجراءك</h2><Queue rows={reviews} /></section>}
      <section className="card"><h2 className="card-title">أقسامك</h2><Queue rows={adminNav(session).filter(n => n.show !== false && !n.exact).map(n => [n.label, n.href])} /></section>
    </>
  );
  const { staffing: s, advertisements: a, applications: p, interviews: i, asOf } = dash;
  const queue = [
    s.submitted > 0 && [`طلبات احتياج جديدة: ${num(s.submitted)}`, '/admin/staffing?status=Submitted'],
    s.cancellationRequested > 0 && [`طلبات إلغاء بانتظار القرار: ${num(s.cancellationRequested)}`, '/admin/staffing?status=CancellationRequested'],
    a.pending > 0 && [`إعلانات بانتظار النشر: ${num(a.pending)}`, '/admin/jobs?status=Pending'],
    p.submitted > 0 && [`طلبات توظيف لم تُراجع: ${num(p.submitted)}`, '/admin/applications'],
    i.invited > 0 && [`مقابلات بانتظار رد المرشح: ${num(i.invited)}`, '/admin/interviews'],
    ...reviews,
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
          {queue.length === 0 ? <p className="muted">لا توجد مهام معلقة ضمن صلاحياتك.</p> : <Queue rows={queue} />}
          <Link href="/admin/stats" className="btn ghost small mt-16">الإحصاءات التفصيلية</Link>
        </section>
      </div>
    </>
  );
}
