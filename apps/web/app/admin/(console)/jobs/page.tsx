'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useMemo, useState } from 'react';
import { useAsync } from '@/lib/hooks';
import { allJobs, orgNames } from '@/lib/admin';
import { useStaffSession, can } from '@/lib/session';
import { jobStatus, jobMeta, ago } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** A09 / A29 — advertisements managed by staff. */
function Jobs() {
  const params = useSearchParams();
  const router = useRouter();
  const { session } = useStaffSession();
  const status = params.get('status') ?? '';
  const [q, setQ] = useState('');
  const data = useAsync(async () => { const [jobs, names] = await Promise.all([allJobs(), orgNames()]); return { jobs, names }; }, []);
  const rows = useMemo(() => (data.data?.jobs ?? []).filter(j => (!status || j.status === status) && (!q.trim() || `${j.title} ${j.city} ${data.data?.names.get(j.organizationId) ?? ''}`.toLowerCase().includes(q.trim().toLowerCase()))), [data.data, status, q]);
  return (
    <>
      <PageHead title="إدارة الإعلانات" subtitle="الإعلانات تُعد من طلبات احتياج معتمدة وتُنشر باسم الربيع."
        actions={can(session, 'PrepareJob') && <Link className="btn" href="/admin/staffing?status=Approved">إعلان من طلب معتمد</Link>} />
      <div className="card tight row" style={{ marginBottom: 16 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} placeholder="ابحث بالعنوان أو المدينة أو الجهة" aria-label="بحث" value={q} onChange={e => setQ(e.target.value)} />
        <div className="chips">{[['', 'الكل'], ...Object.entries(jobStatus).map(([k, v]) => [k, v.text])].map(([k, l]) => (
          <button key={k} className={`chip ${status === k ? 'on' : ''}`} onClick={() => router.replace(`/admin/jobs${k ? `?status=${k}` : ''}`)}>{l}</button>))}</div>
      </div>
      {data.loading ? <Loading /> : data.error ? <Failure error={data.error} retry={data.reload} signInHref="/admin/login" /> : rows.length === 0 ? <Empty icon="📢" title="لا توجد إعلانات مطابقة" /> : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الإعلان</th><th>جهة العمل (داخلي)</th><th>الحالة</th><th>أُنشئ</th><th><span className="sr-only">إجراءات</span></th></tr></thead>
          <tbody>{rows.map(j => (
            <tr key={j.id}>
              <td><Link className="bold" href={`/admin/jobs/${j.id}`}>{j.title}</Link><div className="muted small">{jobMeta(j)}</div></td>
              <td>{data.data!.names.get(j.organizationId) ?? '—'}</td>
              <td><StatusBadge map={jobStatus} value={j.status} /></td>
              <td className="muted">{ago(j.createdAt)}</td>
              <td className="row">{can(session, 'ManageApplications') && j.status !== 'Draft' && <Link className="btn ghost small" href={`/admin/jobs/${j.id}/candidates`}>المتقدمون</Link>}</td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
    </>
  );
}
export default function Page() { return <Suspense><Jobs /></Suspense>; }
