'use client';
import Link from 'next/link';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged, errorText } from '@/lib/hooks';
import { ago, jobMeta } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead, useToast } from '@/components/ui';

/** 1:310 — saved jobs; unavailable (closed/expired) advertisements stay listed but cannot be opened. */
export default function Saved() {
  const toast = useToast();
  const page = usePaged<Schemas['SavedJobItem'], Schemas['SavedJobCursor']>(c => req(() => api.GET('/api/v1/web/candidate/saved-jobs', { params: { query: {
    limit: 20, beforeSavedAt: c?.savedAt, beforeJobId: c?.jobId } } })) as never, []);
  async function remove(jobId: string) {
    try {
      await req(() => api.DELETE('/api/v1/web/candidate/saved-jobs/{id}', { params: { path: { id: jobId } } }));
      page.setItems(x => x.filter(i => i.jobId !== jobId)); toast('أزيلت الوظيفة من المحفوظات');
    } catch (e) { toast(errorText(e), 'error'); }
  }
  return (
    <>
      <PageHead title="الوظائف المحفوظة" subtitle="احفظ الوظائف للعودة إليها والتقديم لاحقاً." />
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} /> : page.items.length === 0 ? (
        <Empty icon="☆" title="لا توجد وظائف محفوظة" text="اضغط «حفظ» في صفحة أي وظيفة لتظهر هنا." action={<Link className="btn" href="/jobs">تصفح الوظائف</Link>} />
      ) : (
        <div className="stack">
          {page.items.map(s => (
            <div key={s.jobId} className="record">
              <div className="body">
                {s.job ? <h3><Link href={`/jobs/${s.jobId}`}>{s.job.title}</Link></h3> : <h3 className="muted">إعلان لم يعد متاحاً</h3>}
                <div className="meta">{s.job ? jobMeta(s.job) : 'أُغلق الإعلان أو انتهت صلاحيته'} · حُفظت {ago(s.savedAt)}</div>
              </div>
              <div className="row">
                {s.availability === 'Available' && <Link className="btn small" href={`/jobs/${s.jobId}/apply`}>قدّم الآن</Link>}
                <button className="btn ghost small" onClick={() => remove(s.jobId)} aria-label={`إزالة ${s.job?.title ?? 'الوظيفة'} من المحفوظات`}>إزالة</button>
              </div>
            </div>
          ))}
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="وظيفة" />
        </div>
      )}
    </>
  );
}
