'use client';
import Link from 'next/link';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { allStaffing } from '@/lib/staffing';
import { counted, staffingStatus, organizationStatus, ago, num, ref } from '@/lib/format';
import { Alert, Empty, Failure, Loading, PageHead, RecordCard, Stat, StatusBadge } from '@/components/ui';

/** Employer home: request counters, organization status and latest updates. */
export default function EmployerHome() {
  const data = useAsync(async () => {
    const [dash, orgs, requests] = await Promise.all([
      req(() => api.GET('/api/v1/web/employer/dashboard')),
      req(() => api.GET('/api/v1/web/employer/organizations')),
      allStaffing(false, undefined, 2),
    ]);
    return { dash, orgs, requests };
  }, []);
  if (data.loading) return <Loading rows={4} />;
  if (data.error) return <Failure error={data.error} retry={data.reload} />;
  const { dash, orgs, requests } = data.data!;
  const s = dash.staffing;
  const action = requests.filter(r => r.status === 'NeedsInformation');
  return (
    <>
      <PageHead title="لوحة جهة العمل" subtitle="أرسل احتياجك الوظيفي إلى إدارة الربيع وتابع مراجعته." actions={orgs.length > 0 && <Link className="btn" href="/employer/requests/new">طلب احتياج جديد</Link>} />
      {orgs.length === 0 && <Alert tone="info">ابدأ بإضافة بيانات جهة العمل حتى تتمكن من إرسال طلبات الاحتياج. <Link href="/employer/organization" className="bold">إضافة جهة العمل ←</Link></Alert>}
      {orgs.some(o => o.status === 'Pending') && <Alert tone="warn">بيانات جهة العمل قيد التحقق من الإدارة؛ يمكنك إرسال الطلبات وستُراجع بعد التحقق.</Alert>}
      {orgs.some(o => o.status === 'Suspended') && <Alert>إحدى جهات العمل موقوفة ولا يمكن إرسال طلبات باسمها. تواصل مع الإدارة.</Alert>}
      {action.length > 0 && <Alert tone="warn">عدد الطلبات التي تحتاج استكمالاً: {num(action.length)}. <Link href={`/employer/requests/${action[0].id}/clarify`} className="bold">استكمل الآن ←</Link></Alert>}
      <div className="grid-4" style={{ margin: '16px 0 20px' }}>
        <Stat label="إجمالي الطلبات" value={num(s.total)} href="/employer/requests" />
        <Stat label="قيد المراجعة" value={num(s.submitted + s.underReview)} href="/employer/requests?status=UnderReview" />
        <Stat label="مطلوب استكمال" value={num(s.needsInformation)} href="/employer/requests?status=NeedsInformation" />
        <Stat label="معتمدة" value={num(s.approved)} href="/employer/requests?status=Approved" />
      </div>
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card">
          <div className="section-head"><h2 className="card-title">آخر التحديثات</h2><Link className="small" href="/employer/requests">كل الطلبات</Link></div>
          {requests.length === 0 ? <Empty icon="📝" title="لا توجد طلبات بعد" text="أرسل أول طلب احتياج وظيفي." /> : (
            <div className="stack">{requests.slice(0, 5).map(r => (
              <RecordCard key={r.id} href={`/employer/requests/${r.id}`} title={`${ref('REQ', r.id)} · ${r.title}`} meta={`${counted(r.headcount, 'employee')} · ${r.city} · ${ago(r.updatedAt)}`} tag={<StatusBadge map={staffingStatus} value={r.status} />} />
            ))}</div>
          )}
        </section>
        <section className="card">
          <div className="section-head"><h2 className="card-title">جهات العمل</h2><Link className="small" href="/employer/organization">إدارة</Link></div>
          {orgs.length === 0 ? <p className="muted">لا توجد جهة عمل مسجلة.</p> : (
            <div className="stack">{orgs.map(o => (
              <div key={o.id} className="row" style={{ justifyContent: 'space-between' }}><span className="bold">{o.name}</span><StatusBadge map={organizationStatus} value={o.status} /></div>
            ))}</div>
          )}
          <p className="muted small mt-16">لن يُنشر أي إعلان تلقائياً؛ إدارة الربيع تعد الإعلان وتنشره وتدير المتقدمين.</p>
        </section>
      </div>
    </>
  );
}
