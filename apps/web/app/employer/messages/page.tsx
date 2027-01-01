'use client';
import Link from 'next/link';
import { useSearchParams, useRouter } from 'next/navigation';
import { Suspense } from 'react';
import { useAsync } from '@/lib/hooks';
import { allStaffing } from '@/lib/staffing';
import { staffingStatus, ref } from '@/lib/format';
import { MessageThread } from '@/components/message-thread';
import { Empty, Failure, Loading, PageHead, StatusBadge } from '@/components/ui';

/** R07 — messages with AlRabee administration, grouped by staffing request. */
function Messages() {
  const params = useSearchParams();
  const router = useRouter();
  const list = useAsync(() => allStaffing(false), []);
  if (list.loading) return <Loading />;
  if (list.error) return <Failure error={list.error} retry={list.reload} />;
  const rows = list.data!;
  if (!rows.length) return <><PageHead title="التواصل مع إدارة الربيع" /><Empty icon="✉" title="لا توجد طلبات للمراسلة بشأنها" text="المراسلات مرتبطة بطلبات الاحتياج. أرسل طلباً أولاً." action={<Link className="btn" href="/employer/requests/new">طلب احتياج جديد</Link>} /></>;
  const active = rows.find(r => r.id === params.get('request')) ?? rows[0];
  return (
    <>
      <PageHead title="التواصل مع إدارة الربيع" subtitle="المراسلات المتعلقة بطلبات الاحتياج؛ أرسل استفسارك إلى الإدارة لا إلى المرشحين." />
      <div className="split">
        <nav className="stack" aria-label="الطلبات">
          {rows.map(r => (
            <button key={r.id} className={`record pick ${r.id === active.id ? 'active' : ''}`} aria-current={r.id === active.id || undefined}
              onClick={() => router.replace(`/employer/messages?request=${r.id}`, { scroll: false })}>
              <div className="body"><h3 style={{ fontSize: 15 }}>{ref('REQ', r.id)} · {r.title}</h3><div className="tag"><StatusBadge map={staffingStatus} value={r.status} /></div></div>
            </button>
          ))}
        </nav>
        <section className="card">
          <div className="section-head"><h2 className="card-title">{ref('REQ', active.id)} · {active.title}</h2><Link className="small" href={`/employer/requests/${active.id}`}>تفاصيل الطلب</Link></div>
          <MessageThread key={active.id} requestId={active.id} status={active.status} side="Employer" />
        </section>
      </div>
    </>
  );
}
export default function Page() { return <Suspense><Messages /></Suspense>; }
