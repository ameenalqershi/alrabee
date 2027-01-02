'use client';
import Link from 'next/link';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { applicationStatus, ago, date, ref } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead, RecordCard, StatusBadge } from '@/components/ui';

type Status = Schemas['ApplicationState']['status'];
const filters: [Status | '', string][] = [['', 'الكل'], ['Submitted', 'مستلمة'], ['Review', 'قيد المراجعة'], ['Interview', 'مقابلة'], ['Accepted', 'مقبولة'], ['Rejected', 'غير مقبولة'], ['Withdrawn', 'مسحوبة']];

/** C16 / 1:270 — candidate's applications with status filter and keyset paging. */
export default function Applications() {
  const [status, setStatus] = useState<Status | ''>('');
  const page = usePaged<Schemas['CandidateApplicationItem'], Schemas['CandidateApplicationCursor']>(c => req(() => api.GET('/api/v1/web/candidate/applications', { params: { query: {
    limit: 20, status: status || undefined, beforeCreatedAt: c?.createdAt, beforeId: c?.id } } })) as never, [status]);
  return (
    <>
      <PageHead title="طلباتي" subtitle="تابع حالة كل طلب قدّمته." />
      <div className="chips" role="tablist" style={{ marginBottom: 16 }}>
        {filters.map(([v, l]) => <button key={l} role="tab" aria-selected={status === v} className={`chip ${status === v ? 'on' : ''}`} onClick={() => setStatus(v)}>{l}</button>)}
      </div>
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} /> : page.items.length === 0 ? (
        <Empty icon="📄" title={status ? 'لا توجد طلبات بهذه الحالة' : 'لم تقدّم على أي وظيفة بعد'} action={<Link className="btn" href="/jobs">تصفح الوظائف</Link>} />
      ) : (
        <div className="stack">
          {page.items.map(a => (
            <RecordCard key={a.id} href={`/candidate/applications/${a.id}`} title={a.jobTitle ?? 'إعلان لم يعد منشوراً'}
              meta={<>{ref('APP', a.id)} · قُدّم {date(a.createdAt)} · آخر تحديث {ago(a.updatedAt)}{a.availability === 'Unavailable' && <span className="badge" style={{ marginInlineStart: 8 }}>الإعلان مغلق</span>}</>}
              tag={<StatusBadge map={applicationStatus} value={a.status} />} />
          ))}
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} />
        </div>
      )}
    </>
  );
}
