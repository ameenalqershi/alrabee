'use client';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { canSeeTotals, useStaffSession } from '@/lib/session';
import { dateTime, num } from '@/lib/format';
import { Bars, Breakdown } from '@/components/charts';
import { Empty, Failure, Loading, PageHead, Stat } from '@/components/ui';

/** A19 — statistics: full breakdowns of staffing, advertisements, applications and interviews. */
export default function Stats() {
  const { session } = useStaffSession();
  const allowed = canSeeTotals(session);
  const d = useAsync(() => req(() => api.GET('/api/v1/staff/web/dashboard')), [], allowed);
  if (!allowed) return <Empty icon="⛔" title="الإحصاءات غير متاحة لصلاحياتك" text="تتطلب صلاحيات مراجعة الاحتياج ونشر الإعلانات وإدارة طلبات التوظيف وتنسيق المقابلات معاً." />;
  if (d.loading) return <Loading rows={4} />;
  if (d.error) return <Failure error={d.error} retry={d.reload} signInHref="/admin/login" />;
  const { staffing: s, advertisements: a, applications: p, interviews: i, asOf } = d.data!;
  const acceptance = p.accepted + p.rejected ? Math.round((p.accepted / (p.accepted + p.rejected)) * 100) : 0;
  return (
    <>
      <PageHead title="الإحصاءات" subtitle={`بيانات حية · ${dateTime(asOf)}`} />
      <div className="grid-4" style={{ marginBottom: 20 }}>
        <Stat label="إجمالي طلبات الاحتياج" value={num(s.total)} />
        <Stat label="إجمالي الإعلانات" value={num(a.total)} />
        <Stat label="إجمالي طلبات التوظيف" value={num(p.total)} />
        <Stat label="نسبة القبول من القرارات" value={`${acceptance}%`} />
      </div>
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <section className="card"><h2 className="card-title">طلبات الاحتياج</h2>
          <Breakdown total={s.total} rows={[['مستلمة', s.submitted, 'accent'], ['قيد المراجعة', s.underReview], ['مطلوب استكمال', s.needsInformation], ['معتمدة', s.approved, 'ok'], ['مرفوضة', s.rejected, 'danger'], ['طلب إلغاء', s.cancellationRequested], ['ملغاة', s.cancelled]]} /></section>
        <section className="card"><h2 className="card-title">الإعلانات</h2>
          <Bars label="الإعلانات حسب الحالة" data={[['مسودة', a.draft], ['بانتظار النشر', a.pending], ['منشورة', a.published], ['مغلقة', a.closed], ['مرفوضة', a.rejected]]} />
          <p className="muted small">ظاهرة للزوار الآن: {num(a.publiclyVisible)}</p></section>
        <section className="card"><h2 className="card-title">طلبات التوظيف</h2>
          <Breakdown total={p.total} rows={[['مستلمة', p.submitted, 'accent'], ['قيد المراجعة', p.review], ['مقابلة', p.interview], ['مقبولة', p.accepted, 'ok'], ['غير مقبولة', p.rejected, 'danger'], ['مسحوبة', p.withdrawn]]} /></section>
        <section className="card"><h2 className="card-title">المقابلات</h2>
          <Breakdown total={i.total} rows={[['بانتظار الرد', i.invited, 'accent'], ['مؤكدة', i.confirmed, 'ok'], ['معتذر عنها', i.declined, 'danger'], ['ملغاة', i.cancelled], ['مكتملة', i.completed]]} /></section>
      </div>
    </>
  );
}
