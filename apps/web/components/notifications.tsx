'use client';
import Link from 'next/link';
import { useState, type ReactNode } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { usePaged, errorText } from '@/lib/hooks';
import { ago, notificationTitle } from '@/lib/format';
import { Empty, Failure, LoadMore, Loading, PageHead, useToast } from './ui';

function SectionHead({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return <div className="section-head row mt-24"><h2>{title}</h2>{subtitle && <span className="muted small">{subtitle}</span>}<span className="spacer" />{actions}</div>;
}

/** C22 / R09 — notification inbox shared by candidate and employer areas. */
export function NotificationsPage({ linkFor, section }: { linkFor: (n: Schemas['NotificationItem']) => string | null; section?: string }) {
  const toast = useToast();
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [unread, setUnread] = useState<number>();
  const page = usePaged<Schemas['NotificationItem'], Schemas['NotificationCursor']>(async c => {
    const p = await req(() => api.GET('/api/v1/web/notifications', { params: { query: { limit: 20, unreadOnly, before: c?.createdAt, beforeId: c?.id } } }));
    setUnread(p.unreadCount); return p as never;
  }, [unreadOnly]);

  async function mark(n: Schemas['NotificationItem'], read: boolean) {
    try {
      await req(() => api.PUT('/api/v1/web/notifications/{id}/read', { params: { path: { id: n.id } }, body: { read } }));
      page.setItems(x => unreadOnly && read ? x.filter(i => i.id !== n.id) : x.map(i => i.id === n.id ? { ...i, readAt: read ? new Date().toISOString() : null as never } : i));
      setUnread(u => Math.max(0, (u ?? 0) + (read ? -1 : 1)));
    } catch (e) { toast(errorText(e), 'error'); }
  }
  async function markAll() {
    const targets = page.items.filter(n => !n.readAt);
    await Promise.all(targets.map(n => mark(n, true)));
    toast('تم تعليم الكل كمقروء');
  }

  const Head = section ? SectionHead : PageHead;
  return (
    <>
      <Head title={section ?? 'الإشعارات'} subtitle={unread != null ? `غير المقروء: ${unread}` : undefined}
        actions={<>
          <label className="check small"><input type="checkbox" checked={unreadOnly} onChange={e => setUnreadOnly(e.target.checked)} /> غير المقروءة فقط</label>
          <button className="btn ghost small" onClick={markAll} disabled={!page.items.some(n => !n.readAt)}>تعليم الكل كمقروء</button>
        </>} />
      {page.loading ? <Loading /> : page.error ? <Failure error={page.error} retry={page.reload} /> : page.items.length === 0 ? (
        <Empty icon="🔔" title={unreadOnly ? 'لا توجد إشعارات غير مقروءة' : 'لا توجد إشعارات'} text="ستصلك الإشعارات عند أي تحديث على طلباتك." />
      ) : (
        <div className="stack">
          {page.items.map(n => {
            const href = linkFor(n);
            return (
              <div key={n.id} className={`record ${n.readAt ? '' : 'active'}`}>
                <div className="body">
                  <h3>{!n.readAt && <span className="dot" aria-label="غير مقروء" />}{notificationTitle(n.type)}</h3>
                  <div className="pre">{n.body}</div>
                  <div className="meta">{ago(n.createdAt)}</div>
                </div>
                <div className="row">
                  {href && <Link className="btn small" href={href} onClick={() => !n.readAt && mark(n, true)}>عرض</Link>}
                  <button className="btn ghost small" onClick={() => mark(n, !n.readAt)}>{n.readAt ? 'تعليم كغير مقروء' : 'تعليم كمقروء'}</button>
                </div>
              </div>
            );
          })}
          <LoadMore hasMore={page.hasMore} loading={page.loadingMore} onClick={page.loadMore} count={page.items.length} />
        </div>
      )}
    </>
  );
}
