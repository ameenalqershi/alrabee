'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useMemo, useState } from 'react';
import { useAsync } from '@/lib/hooks';
import { allStaffing } from '@/lib/staffing';
import { counted, staffingStatus, employmentTypes, ago, ref } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** R01 — employer's staffing requests with search and status filter. */
function Requests() {
  const params = useSearchParams();
  const router = useRouter();
  const status = params.get('status') ?? '';
  const [q, setQ] = useState('');
  const list = useAsync(() => allStaffing(false), []);
  const rows = useMemo(() => (list.data ?? []).filter(r => (!status || r.status === status || (status === 'UnderReview' && r.status === 'Submitted'))
    && (!q.trim() || `${r.title} ${r.city} ${ref('REQ', r.id)}`.toLowerCase().includes(q.trim().toLowerCase()))), [list.data, status, q]);
  return (
    <>
      <PageHead title="طلباتي" subtitle="أرسل احتياجك الوظيفي إلى إدارة الربيع وتابع مراجعته." actions={<Link className="btn" href="/employer/requests/new">طلب احتياج جديد</Link>} />
      <div className="card tight row" style={{ marginBottom: 16 }}>
        <input className="input" style={{ flex: 2, minWidth: 200 }} placeholder="ابحث في طلباتي" aria-label="ابحث في طلباتي" value={q} onChange={e => setQ(e.target.value)} />
        <select className="select" style={{ flex: 1, minWidth: 160 }} aria-label="الحالة" value={status} onChange={e => router.replace(`/employer/requests${e.target.value ? `?status=${e.target.value}` : ''}`)}>
          <option value="">كل الحالات</option>{Object.entries(staffingStatus).map(([k, v]) => <option key={k} value={k}>{v.text}</option>)}
        </select>
      </div>
      {list.loading ? <Loading /> : list.error ? <Failure error={list.error} retry={list.reload} /> : rows.length === 0 ? (
        <Empty icon="📝" title={list.data!.length ? 'لا توجد طلبات مطابقة' : 'لا توجد طلبات بعد'} action={!list.data!.length && <Link className="btn" href="/employer/requests/new">أرسل أول طلب</Link>} />
      ) : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الطلب</th><th>التفاصيل</th><th>الحالة</th><th>آخر تحديث</th></tr></thead>
          <tbody>{rows.map(r => (
            <tr key={r.id} className="clickable" onClick={() => router.push(`/employer/requests/${r.id}`)}>
              <td><Link href={`/employer/requests/${r.id}`} className="bold">{ref('REQ', r.id)} · {r.title}</Link></td>
              <td>{counted(r.headcount, 'employee')} · {r.city} · {employmentTypes[r.employmentType]}</td>
              <td><StatusBadge map={staffingStatus} value={r.status} /></td>
              <td className="muted">{ago(r.updatedAt)}</td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
      {!!rows.length && <p className="muted small">عدد الطلبات المعروضة: {rows.length} من {list.data!.length}</p>}
    </>
  );
}
export default function Page() { return <Suspense><Requests /></Suspense>; }
