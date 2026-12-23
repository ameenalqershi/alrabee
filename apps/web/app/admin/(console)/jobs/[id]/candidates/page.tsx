'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { useAsync, usePaged } from '@/lib/hooks';
import { applicationStatus, date, ref } from '@/lib/format';
import { Back, Empty, Failure, LoadMore, Loading, PageHead, StatusBadge } from '@/components/ui';

type Status = Schemas['ApplicationState']['status'];

/** A33 — applicants for one advertisement with status filter. */
export default function Candidates() {
  const { id } = useParams<{ id: string }>();
  const [status, setStatus] = useState<Status | ''>('');
  const job = useAsync(() => req(() => api.GET('/api/v1/staff/web/jobs/{id}', { params: { path: { id } } })), [id]);
  const page = usePaged<Schemas['StaffCandidateItem'], Schemas['StaffCandidateCursor']>(c => req(() => api.GET('/api/v1/staff/web/jobs/{job}/candidates', { params: { path: { job: id }, query: {
    status: status || undefined, before: c?.submittedAt, beforeId: c?.applicationId, limit: 25 } } })) as never, [id, status]);
  return (
    <>
      <Back href={`/admin/jobs/${id}`}>الإعلان</Back>
      <PageHead title="المتقدمون" subtitle={job.data?.title} />
      <div className="chips" style={{ marginBottom: 16 }}>
        {([['', 'الكل'], ...Object.entries(applicationStatus).map(([k, v]) => [k, v.text])] as [Status | '', string][]).map(([k, l]) => (
          <button key={k} className={`chip ${status === k ? 'on' : ''}`} onClick={() => setStatus(k)}>{l}</button>))}
      </div>
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} signInHref="/admin/login" /> : page.items.length === 0 ? <Empty icon="👤" title="لا يوجد متقدمون بهذه الحالة" /> : (
        <>
          <div className="table-wrap"><table className="table">
            <thead><tr><th>المرشح</th><th>المدينة</th><th>تاريخ التقديم</th><th>الحالة</th><th><span className="sr-only">فتح</span></th></tr></thead>
            <tbody>{page.items.map(c => (
              <tr key={c.applicationId}>
                <td><span className="avatar" style={{ width: 32, height: 32, fontSize: 14, marginInlineEnd: 8 }} aria-hidden>{c.displayName.charAt(0)}</span><span className="bold">{c.displayName}</span> <span className="muted small">{ref('APP', c.applicationId)}</span></td>
                <td>{c.city || '—'}</td><td>{date(c.submittedAt)}</td><td><StatusBadge map={applicationStatus} value={c.status} /></td>
                <td><Link className="btn ghost small" href={`/admin/jobs/${id}/candidates/${c.applicationId}`}>فتح الملف</Link></td>
              </tr>
            ))}</tbody>
          </table></div>
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="متقدم" />
        </>
      )}
    </>
  );
}
