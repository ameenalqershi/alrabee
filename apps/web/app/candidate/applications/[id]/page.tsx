'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { applicationStatus, date, ref } from '@/lib/format';
import { InterviewCard } from '@/components/interview-card';
import { Back, Confirm, Failure, Loading, PageHead, StatusBadge, Timeline, useToast } from '@/components/ui';

const steps = ['Submitted', 'Review', 'Interview', 'Accepted'] as const;

/** 1:290 — application detail: progress steps, status history, interviews and withdrawal. */
export default function ApplicationDetail() {
  const { id } = useParams<{ id: string }>();
  const toast = useToast();
  const data = useAsync(async () => {
    const [app, history, interviews] = await Promise.all([
      req(() => api.GET('/api/v1/web/candidate/applications/{id}', { params: { path: { id } } })),
      req(() => api.GET('/api/v1/web/candidate/applications/{id}/history', { params: { path: { id } } })),
      req(() => api.GET('/api/v1/web/candidate/applications/{id}/interviews', { params: { path: { id } } })),
    ]);
    const job = await req(() => api.GET('/api/v1/jobs/{id}', { params: { path: { id: app.jobId } } })).catch(() => null);
    return { app, history, interviews, job };
  }, [id]);
  const [ask, setAsk] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();

  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} />;
  const { app, history, interviews, job } = data.data!;
  const final = ['Accepted', 'Rejected', 'Withdrawn'].includes(app.status);
  const reached = app.status === 'Rejected' || app.status === 'Withdrawn'
    ? Math.max(0, ...history.map(h => steps.indexOf(h.fromStatus as typeof steps[number])))
    : steps.indexOf(app.status as typeof steps[number]);

  async function withdraw() {
    setPending(true); setError(undefined);
    try {
      const updated = await req(() => api.POST('/api/v1/web/candidate/applications/{id}/withdraw', { params: { path: { id } }, body: { revision: app.revision } }));
      data.set({ ...data.data!, app: updated }); setAsk(false); toast('تم سحب الطلب'); data.reload();
    } catch (e) { setError(errorText(e, { 409: 'تغيرت حالة الطلب ولم يعد السحب ممكناً. حدّث الصفحة.' })); }
    finally { setPending(false); }
  }

  return (
    <>
      <Back href="/candidate/applications">طلباتي</Back>
      <PageHead title={job?.title ?? 'طلب توظيف'} subtitle={`${ref('APP', app.id)} · قُدّم ${date(app.createdAt)}`}
        actions={<><StatusBadge map={applicationStatus} value={app.status} />{!final && <button className="btn ghost danger-text" onClick={() => setAsk(true)}>سحب الطلب</button>}</>} />
      <ol className="progress-steps" aria-label="مراحل الطلب">
        {steps.map((s, i) => (
          <li key={s} className={i <= reached ? (app.status === 'Rejected' && i === reached ? 'stop' : 'done') : ''} aria-current={s === app.status ? 'step' : undefined}>
            <span>{i + 1}</span>{applicationStatus[s].text}
          </li>
        ))}
      </ol>
      {app.status === 'Rejected' && <div className="alert info">نشكرك على اهتمامك. لم يتم اختيار طلبك لهذه الوظيفة؛ نتمنى لك التوفيق في فرص أخرى.</div>}
      {app.status === 'Accepted' && <div className="alert ok">تهانينا! تم قبول طلبك وسيتواصل معك فريق التوظيف بالخطوات التالية.</div>}
      <div className="grid-2" style={{ alignItems: 'start', marginTop: 16 }}>
        <section className="card">
          <h2 className="card-title">المقابلات</h2>
          {interviews.length === 0 ? <p className="muted">لا توجد مقابلات مجدولة لهذا الطلب.</p> : (
            <div className="stack">{interviews.map(i => (
              <InterviewCard key={i.id} applicationId={id} interview={i} onChange={u => data.set({ ...data.data!, interviews: interviews.map(x => x.id === u.id ? u : x) })} />
            ))}</div>
          )}
        </section>
        <section className="card">
          <h2 className="card-title">سجل الحالة</h2>
          <Timeline items={history.filter(h => h.fromStatus).map(h => ({ key: `${h.revision}`, title: applicationStatus[h.toStatus]?.text ?? h.toStatus, at: h.occurredAt, tone: applicationStatus[h.toStatus]?.tone }))
            .concat([{ key: 'created', title: 'تم إرسال الطلب', at: app.createdAt, tone: 'info' }])} />
        </section>
      </div>
      {job ? <p className="mt-16"><Link href={`/jobs/${app.jobId}`}>عرض إعلان الوظيفة ←</Link></p> : <p className="muted mt-16">الإعلان لم يعد منشوراً.</p>}
      <Confirm open={ask} title="سحب الطلب؟" text="لن تتمكن من التراجع عن السحب، ولن يُنظر في طلبك لهذه الوظيفة." confirmLabel="سحب الطلب" danger
        pending={pending} error={error} onCancel={() => { setAsk(false); setError(undefined); }} onConfirm={withdraw} />
    </>
  );
}
