'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useMemo, useState } from 'react';
import { useAsync } from '@/lib/hooks';
import { allStaffing } from '@/lib/staffing';
import { orgNames } from '@/lib/admin';
import { staffingStatus, employmentTypes, ago, ref } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** A26 — staffing request queue. Defaults to open work (new, under review, cancellation requests). */
function Queue() {
  const params = useSearchParams();
  const router = useRouter();
  const status = params.get('status') ?? 'open';
  const [q, setQ] = useState('');
  const data = useAsync(async () => { const [rows, names] = await Promise.all([allStaffing(true), orgNames()]); return { rows, names }; }, []);
  const rows = useMemo(() => (data.data?.rows ?? []).filter(r =>
    (status === 'all' || (status === 'open' ? ['Submitted', 'UnderReview', 'CancellationRequested'].includes(r.status) : r.status === status)) &&
    (!q.trim() || `${r.title} ${r.city} ${ref('REQ', r.id)} ${data.data?.names.get(r.organizationId) ?? ''}`.toLowerCase().includes(q.trim().toLowerCase()))), [data.data, status, q]);
  return (
    <>
      <PageHead title="طلبات الاحتياج" subtitle="راجع احتياجات أصحاب العمل وحوّل المعتمد منها إلى إعلانات." />
      <div className="card tight row" style={{ marginBottom: 16 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} placeholder="ابحث بالمسمى أو الجهة أو الرقم" aria-label="بحث" value={q} onChange={e => setQ(e.target.value)} />
        <select className="select" style={{ flex: 1, minWidth: 180 }} aria-label="الحالة" value={status} onChange={e => router.replace(`/admin/staffing?status=${e.target.value}`)}>
          <option value="open">تحتاج إجراء</option><option value="all">كل الحالات</option>
          {Object.entries(staffingStatus).map(([k, v]) => <option key={k} value={k}>{v.text}</option>)}
        </select>
      </div>
      {data.loading ? <Loading /> : data.error ? <Failure error={data.error} retry={data.reload} signInHref="/admin/login" /> : rows.length === 0 ? (
        <Empty icon="✓" title="لا توجد طلبات مطابقة" text={status === 'open' ? 'لا توجد طلبات بانتظار إجراء.' : undefined} />
      ) : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الطلب</th><th>جهة العمل</th><th>التفاصيل</th><th>الحالة</th><th>آخر تحديث</th></tr></thead>
          <tbody>{rows.map(r => (
            <tr key={r.id} className="clickable" onClick={() => router.push(`/admin/staffing/${r.id}`)}>
              <td><Link href={`/admin/staffing/${r.id}`} className="bold">{ref('REQ', r.id)} · {r.title}</Link></td>
              <td>{data.data!.names.get(r.organizationId) ?? <span className="muted ltr">{r.organizationId.slice(0, 8)}</span>}</td>
              <td>{r.headcount} · {r.city} · {employmentTypes[r.employmentType]}</td>
              <td><StatusBadge map={staffingStatus} value={r.status} /></td>
              <td className="muted">{ago(r.updatedAt)}</td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
    </>
  );
}
export default function Page() { return <Suspense><Queue /></Suspense>; }
