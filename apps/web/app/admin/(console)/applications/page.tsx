'use client';
import Link from 'next/link';
import { useAsync } from '@/lib/hooks';
import { allJobs } from '@/lib/admin';
import { jobStatus, jobMeta, date } from '@/lib/format';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** A33 entry — applications are reviewed per advertisement. */
export default function Applications() {
  const jobs = useAsync(() => allJobs().then(x => x.filter(j => j.status !== 'Draft')), []);
  return (
    <>
      <PageHead title="طلبات التوظيف" subtitle="اختر إعلاناً لمراجعة المتقدمين عليه." />
      {jobs.loading ? <Loading /> : jobs.error ? <Failure error={jobs.error} retry={jobs.reload} signInHref="/admin/login" /> : !jobs.data!.length ? <Empty icon="📢" title="لا توجد إعلانات منشورة بعد" /> : (
        <div className="grid-2">{jobs.data!.map(j => (
          <Link key={j.id} href={`/admin/jobs/${j.id}/candidates`} className="job-card">
            <div className="row" style={{ justifyContent: 'space-between' }}><h3 style={{ margin: 0 }}>{j.title}</h3><StatusBadge map={jobStatus} value={j.status} /></div>
            <span className="meta">{jobMeta(j)} · {j.publishedAt ? `نُشر ${date(j.publishedAt)}` : 'غير منشور'}</span>
            <span className="more">عرض المتقدمين ←</span>
          </Link>
        ))}</div>
      )}
    </>
  );
}
