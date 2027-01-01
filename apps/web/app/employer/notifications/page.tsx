'use client';
import Link from 'next/link';
import { useEffect, useState } from 'react';
import { useAsync } from '@/lib/hooks';
import { allStaffing, seenKey } from '@/lib/staffing';
import { usePublicSession } from '@/lib/session';
import { staffingStatus, ago, ref } from '@/lib/format';
import { NotificationsPage } from '@/components/notifications';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

const titles: Record<string, string> = {
  Submitted: 'استلام احتياجك', UnderReview: 'بدأت مراجعة الاحتياج', NeedsInformation: 'طلب استكمال', Approved: 'تم اعتماد الاحتياج',
  Rejected: 'لم يُعتمد الاحتياج', CancellationRequested: 'طلب الإلغاء قيد المراجعة', Cancelled: 'تم إلغاء الطلب',
};

/** R09 — alerts from AlRabee administration about the employer's requests (latest state change per request). */
export default function EmployerNotifications() {
  const userId = usePublicSession().session?.userId;
  const list = useAsync(() => allStaffing(false), []);
  const [seen, setSeen] = useState<number>(0);
  const [q, setQ] = useState('');
  useEffect(() => {
    if (!userId) return;
    const k = seenKey(userId);
    setSeen(Number(localStorage.getItem(k) ?? 0));
    localStorage.setItem(k, String(Date.now()));
  }, [userId]);
  if (list.loading) return <Loading />;
  if (list.error) return <Failure error={list.error} retry={list.reload} />;
  const rows = list.data!.filter(r => !q.trim() || `${titles[r.status]} ${r.title} ${ref('REQ', r.id)}`.includes(q.trim()));
  return (
    <>
      <PageHead title="إشعارات طلباتي" subtitle="تنبيهات من إدارة الربيع فقط." />
      <input className="input" style={{ marginBottom: 16 }} placeholder="ابحث في الإشعارات" aria-label="ابحث في الإشعارات" value={q} onChange={e => setQ(e.target.value)} />
      {rows.length === 0 ? <Empty icon="🔔" title="لا توجد إشعارات" /> : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الإشعار</th><th>الطلب</th><th>الحالة</th><th><span className="sr-only">إجراء</span></th></tr></thead>
          <tbody>{rows.map(r => { const fresh = +new Date(r.updatedAt) > seen; return (
            <tr key={r.id}>
              <td>{fresh && <span className="dot" aria-label="جديد" />}<span className="bold">{titles[r.status]}</span></td>
              <td>{ref('REQ', r.id)} · {r.title} · <span className="muted">{ago(r.updatedAt)}</span></td>
              <td>{fresh ? <span className="badge accent">جديد</span> : <span className="badge">مقروء</span>} <StatusBadge map={staffingStatus} value={r.status} /></td>
              <td><Link className="btn ghost small" href={`/employer/requests/${r.id}`}>عرض الإشعار</Link></td>
            </tr>); })}</tbody>
        </table></div>
      )}
      <NotificationsPage section="ردود الإدارة" linkFor={() => '/employer/messages'} />
    </>
  );
}
