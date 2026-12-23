'use client';
import Link from 'next/link';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged } from '@/lib/hooks';
import { ago, ref } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead } from '@/components/ui';

/** A37 — incoming employer messages across staffing requests. */
export default function Incoming() {
  const page = usePaged<Schemas['StaffingMessage'], string>(after => req(() => api.GET('/api/v1/staff/web/staffing-requests/incoming-messages', { params: { query: { after: after ?? undefined, limit: 30 } } })), []);
  return (
    <>
      <PageHead title="المراسلات الواردة" subtitle="رسائل أصحاب العمل بشأن طلبات الاحتياج." />
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} signInHref="/admin/login" /> : !page.items.length ? <Empty icon="✉" title="لا توجد رسائل واردة" /> : (
        <div className="stack">
          {page.items.map(m => (
            <Link key={m.id} href={`/admin/staffing/${m.requestId}`} className="record">
              <div className="body"><h3 style={{ fontSize: 16 }}>{ref('REQ', m.requestId)} · جهة العمل</h3><div className="pre">{m.body.length > 240 ? `${m.body.slice(0, 240)}…` : m.body}</div><div className="meta">{ago(m.createdAt)}</div></div>
              <span className="btn ghost small">الرد ←</span>
            </Link>
          ))}
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} noun="رسالة" />
        </div>
      )}
    </>
  );
}
