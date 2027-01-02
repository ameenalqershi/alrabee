'use client';
import Link from 'next/link';
import { api, req } from '@/lib/api/client';
import { useAsync } from '@/lib/hooks';
import { InterviewCard } from '@/components/interview-card';
import { Empty, Failure, Loading, PageHead } from '@/components/ui';

/** C17 — all interviews across the candidate's applications that reached the interview stage. */
export default function Interviews() {
  const data = useAsync(async () => {
    const apps = await req(() => api.GET('/api/v1/web/candidate/applications', { params: { query: { limit: 50 } } }));
    const withInterviews = apps.items.filter(a => a.status !== 'Submitted');
    const lists = await Promise.all(withInterviews.map(a => req(() => api.GET('/api/v1/web/candidate/applications/{id}/interviews', { params: { path: { id: a.id } } }))
      .then(items => items.map(i => ({ app: a, i }))).catch(() => [])));
    // Upcoming active interviews first (nearest on top), then the past and closed ones (latest on top).
    const now = Date.now();
    const active = (x: { i: { status: string; startsAt: string } }) => ['Invited', 'Confirmed'].includes(x.i.status) && +new Date(x.i.startsAt) > now;
    const at = (x: { i: { startsAt: string } }) => +new Date(x.i.startsAt);
    return lists.flat().sort((x, y) => active(x) !== active(y) ? (active(x) ? -1 : 1) : active(x) ? at(x) - at(y) : at(y) - at(x));
  }, []);
  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} />;
  const items = data.data!;
  return (
    <>
      <PageHead title="المقابلات" subtitle="دعوات المقابلة ومواعيدها؛ أكّد حضورك أو اعتذر قبل الموعد." />
      {items.length === 0 ? <Empty icon="📅" title="لا توجد مقابلات حالياً" text="ستظهر هنا دعوات المقابلة عند وصول طلبك لهذه المرحلة." /> : (
        <div className="stack">{items.map(({ app, i }) => (
          <div key={i.id} className="stack" style={{ gap: 6 }}>
            <Link href={`/candidate/applications/${app.id}`} className="bold">{app.jobTitle ?? 'إعلان لم يعد منشوراً'}</Link>
            <InterviewCard applicationId={app.id} interview={i} onChange={u => data.set(items.map(x => x.i.id === u.id ? { app, i: u } : x))} />
          </div>
        ))}</div>
      )}
    </>
  );
}
