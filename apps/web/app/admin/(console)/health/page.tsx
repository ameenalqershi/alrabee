'use client';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { dateTime, num, ago } from '@/lib/format';
import { Failure, Loading, PageHead, Stat } from '@/components/ui';

const workerNames: Record<string, string> = { 'job-expiration': 'إغلاق الإعلانات المنتهية' };

/** A23 — system health: API service info and background worker leases. */
export default function Health() {
  const data = useAsync(async () => {
    const [service, ops] = await Promise.all([req(() => api.GET('/api/v1/service')), req(() => api.GET('/api/v1/staff/web/operations/status'))]);
    return { service, ops };
  }, []);
  if (data.loading) return <Loading rows={3} />;
  if (data.error) return <Failure error={data.error} retry={data.reload} signInHref="/admin/login" />;
  const { service, ops } = data.data!;
  const healthy = ops.failedNotifications === 0 && ops.workers.every(w => w.consecutiveFailures === 0);
  return (
    <>
      <PageHead title="صحة النظام" subtitle={`${service.name} ${service.version} · وقت الخادم ${dateTime(service.utcTime)}`} actions={<button className="btn ghost small" onClick={data.reload}>تحديث</button>} />
      <div className={`alert ${healthy ? 'ok' : 'warn'}`}>{healthy ? 'جميع الخدمات تعمل بشكل طبيعي.' : 'توجد أعطال تحتاج متابعة من فريق التشغيل.'}</div>
      <div className="grid-3" style={{ margin: '16px 0' }}>
        <Stat label="إشعارات بانتظار الإرسال" value={num(ops.pendingNotifications)} />
        <Stat label="إشعارات فشل إرسالها" value={num(ops.failedNotifications)} />
        <Stat label="إعلانات منتهية بانتظار الإغلاق" value={num(ops.expiredAdvertisements)} />
      </div>
      <section className="card"><h2 className="card-title">العمليات الخلفية</h2>
        {ops.workers.length === 0 ? <p className="muted">لم تُسجّل أي عملية خلفية بعد.</p> : (
          <div className="table-wrap"><table className="table"><thead><tr><th>العملية</th><th>آخر نجاح</th><th>القفل حتى</th><th>إخفاقات متتالية</th></tr></thead>
            <tbody>{ops.workers.map(w => (
              <tr key={w.name}><td className="bold">{workerNames[w.name] ?? w.name}</td><td>{w.lastSuccess ? ago(w.lastSuccess) : '—'}</td><td className="muted">{w.leaseUntil ? dateTime(w.leaseUntil) : '—'}</td>
                <td>{w.consecutiveFailures ? <span className="badge danger">{w.consecutiveFailures}</span> : <span className="badge ok">0</span>}</td></tr>
            ))}</tbody></table></div>
        )}
      </section>
    </>
  );
}
