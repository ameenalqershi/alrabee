'use client';
import Link from 'next/link';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { staffInterviewStatus, inZone, ref } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** Interview coordination queue across all applications. */
export default function InterviewQueue() {
  const [status, setStatus] = useState('Invited');
  const data = useAsync(async () => {
    const items = await req(() => api.GET('/api/v1/staff/web/applications/interview-queue', { params: { query: { status: status || undefined } } }));
    const apps = await Promise.all(items.map(i => req(() => api.GET('/api/v1/staff/web/applications/{id}', { params: { path: { id: i.applicationId } } })).catch(() => null)));
    return items.map((i, n) => ({ i, jobId: apps[n]?.jobId })).sort((a, b) => +new Date(a.i.startsAt) - +new Date(b.i.startsAt));
  }, [status]);
  return (
    <>
      <PageHead title="المقابلات" subtitle="تابع ردود المرشحين وأكمل المقابلات المنتهية." />
      <div className="chips" style={{ marginBottom: 16 }}>{[['Invited', 'بانتظار الرد'], ['Confirmed', 'مؤكدة'], ['Declined', 'معتذر عنها'], ['Completed', 'مكتملة'], ['Cancelled', 'ملغاة'], ['', 'الكل']].map(([k, l]) => (
        <button key={k} className={`chip ${status === k ? 'on' : ''}`} onClick={() => setStatus(k)}>{l}</button>))}</div>
      {data.loading ? <Loading /> : data.error ? <Failure error={data.error} retry={data.reload} signInHref="/admin/login" /> : !data.data!.length ? <Empty icon="📅" title="لا توجد مقابلات بهذه الحالة" /> : (
        <div className="table-wrap"><table className="table">
          <thead><tr><th>الموعد</th><th>الطلب</th><th>النوع</th><th>الحالة</th><th><span className="sr-only">فتح</span></th></tr></thead>
          <tbody>{data.data!.map(({ i, jobId }) => (
            <tr key={i.id}><td>{inZone(i.startsAt, i.timeZone)} <span className="muted small">{i.durationMinutes}د</span></td><td>{ref('APP', i.applicationId)}</td>
              <td>{i.mode === 'Remote' ? 'عن بُعد' : 'حضورية'}</td><td><StatusBadge map={staffInterviewStatus} value={i.status} /></td>
              <td>{jobId && <Link className="btn ghost small" href={`/admin/jobs/${jobId}/candidates/${i.applicationId}`}>ملف المرشح</Link>}</td></tr>
          ))}</tbody>
        </table></div>
      )}
    </>
  );
}
