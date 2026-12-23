'use client';
import { useParams } from 'next/navigation';
import { useMemo, useState, type FormEvent } from 'react';
import { api, req, raw, newId, ApiError } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { useStaffSession, can } from '@/lib/session';
import { short } from '@/lib/admin';
import { applicationStatus, dateTime, date, ref } from '@/lib/format';
import { InterviewScheduler } from '@/components/interview-scheduler';
import { Alert, Back, Confirm, Failure, Loading, PageHead, StatusBadge, Submit, Timeline, useToast } from '@/components/ui';

type Cmd = 'BeginReview' | 'MarkInterview' | 'Accept' | 'Reject';
const cmds: Record<Cmd, { label: string; from: string[]; danger?: boolean }> = {
  BeginReview: { label: 'بدء المراجعة', from: ['Submitted'] },
  MarkInterview: { label: 'نقل لمرحلة المقابلة', from: ['Review'] },
  Accept: { label: 'قبول المرشح', from: ['Interview'] },
  Reject: { label: 'رفض', from: ['Review', 'Interview'], danger: true },
};

/** A34 / A35 / A36 — candidate file: cover letter, consented CV, evaluations, decisions, interviews and history. */
export default function CandidateFile() {
  const { id: job, app } = useParams<{ id: string; app: string }>();
  const { session } = useStaffSession();
  const toast = useToast();
  const data = useAsync(async () => {
    const [detail, history, evals, interviews] = await Promise.all([
      req(() => api.GET('/api/v1/staff/web/jobs/{job}/candidates/{application}', { params: { path: { job, application: app } } })),
      req(() => api.GET('/api/v1/staff/web/applications/{id}/history', { params: { path: { id: app } } })),
      req(() => api.GET('/api/v1/staff/web/jobs/{job}/candidates/{application}/evaluations', { params: { path: { job, application: app } } })).catch(() => []),
      can(session, 'CoordinateInterviews') ? req(() => api.GET('/api/v1/staff/web/applications/{id}/interviews', { params: { path: { id: app } } })) : Promise.resolve([]),
    ]);
    return { detail, history, evals, interviews };
  }, [job, app]);
  const [cmd, setCmd] = useState<Cmd | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const [note, setNote] = useState('');
  const [noteError, setNoteError] = useState<string>();
  const [cvBusy, setCvBusy] = useState(false);
  const evalId = useMemo(() => newId(), [data.data?.evals.length]); // eslint-disable-line react-hooks/exhaustive-deps

  if (data.loading) return <Loading />;
  if (data.error) return <Failure error={data.error} retry={data.reload} signInHref="/admin/login" />;
  const { detail, history, evals, interviews } = data.data!;
  const c = detail.candidate;
  const available = (Object.keys(cmds) as Cmd[]).filter(k => cmds[k].from.includes(c.status));

  async function decide(reason: string) {
    if (!cmd) return;
    setPending(true); setError(undefined);
    try { await req(() => api.POST('/api/v1/staff/web/applications/{id}/decisions', { params: { path: { id: app } }, body: { revision: c.revision, command: cmd, reason } })); toast('تم تحديث حالة الطلب وإشعار المرشح'); setCmd(null); data.reload(); }
    catch (e) { setError(errorText(e, { 409: 'تغيّر الطلب (ربما سحبه المرشح). حدّث الصفحة.' })); } finally { setPending(false); }
  }
  async function addNote(e: FormEvent) {
    e.preventDefault();
    if (note.trim().length < 3) { setNoteError('اكتب ملاحظة التقييم.'); return; }
    setNoteError(undefined); setPending(true);
    try { await req(() => api.POST('/api/v1/staff/web/jobs/{job}/candidates/{application}/evaluations', { params: { path: { job, application: app } }, body: { evaluationId: evalId, revision: c.revision, note: note.trim() } })); setNote(''); toast('أُضيف التقييم'); data.reload(); }
    catch (err) { setNoteError(errorText(err, { 409: 'تغيّرت حالة الطلب. حدّث الصفحة ثم أعد الإضافة.' })); } finally { setPending(false); }
  }
  async function openCv() {
    setCvBusy(true); setError(undefined);
    const w = window.open('', '_blank');
    try {
      const res = await raw(`/api/v1/staff/web/jobs/${job}/candidates/${app}/cv`);
      if (!res.ok) throw new ApiError(res.status);
      const url = URL.createObjectURL(await res.blob());
      if (w) w.location.href = url; else window.location.href = url;
      setTimeout(() => URL.revokeObjectURL(url), 60000);
    } catch (e) { w?.close(); setError(errorText(e, { 403: 'لا تملك صلاحية الاطلاع على السير الذاتية.', 404: 'السيرة غير متاحة (لم تُمنح الموافقة أو حُذفت).' })); }
    finally { setCvBusy(false); }
  }

  return (
    <>
      <Back href={`/admin/jobs/${job}/candidates`}>المتقدمون</Back>
      <PageHead title={c.displayName} subtitle={`${detail.headline || 'بدون مسمى مهني'} · ${c.city || '—'} · ${ref('APP', c.applicationId)} · قدّم ${date(c.submittedAt)}`}
        actions={<><StatusBadge map={applicationStatus} value={c.status} />
          {can(session, 'ManageApplications') && available.map(k => <button key={k} className={`btn ${cmds[k].danger ? 'ghost danger-text' : ''}`} onClick={() => setCmd(k)}>{cmds[k].label}</button>)}</>} />
      {error && !cmd && <Alert>{error}</Alert>}
      <div className="grid-2" style={{ alignItems: 'start' }}>
        <div className="stack">
          <section className="card">
            <div className="section-head"><h2 className="card-title">السيرة الذاتية</h2>
              {detail.hasConsentedCv && can(session, 'ReadCandidateDocuments') && <button className="btn ghost small" onClick={openCv} disabled={cvBusy}>{cvBusy && <span className="spinner" />}عرض PDF</button>}</div>
            <p className="muted small" style={{ margin: 0 }}>{detail.hasConsentedCv ? 'وافق المرشح على مشاركة السيرة مع موظفي التوظيف المخولين. كل اطلاع يُسجّل في سجل التدقيق.' : 'لا توجد سيرة متاحة لهذا الطلب.'}</p>
          </section>
          <section className="card"><h2 className="card-title">الرسالة التعريفية</h2><p className="pre" style={{ margin: 0 }}>{detail.coverLetter || <span className="muted">لم يرفق المرشح رسالة.</span>}</p></section>
          <section className="card">
            <h2 className="card-title">التقييمات الداخلية ({evals.length})</h2>
            <div className="stack">{evals.map(e => (
              <div key={e.id} className="bubble" style={{ maxWidth: '100%' }}><div className="pre">{e.note}</div><div className="muted small">{short(e.actorUserId)} · {dateTime(e.createdAt)} · مرحلة {e.applicationRevision}</div></div>
            ))}</div>
            {can(session, 'ManageApplications') && !['Review', 'Interview'].includes(c.status) && <p className="muted small mt-16">تُضاف التقييمات خلال مرحلتي المراجعة والمقابلة.</p>}
            {can(session, 'ManageApplications') && ['Review', 'Interview'].includes(c.status) && (
              <form className="form mt-16" onSubmit={addNote} noValidate>
                <label className="sr-only" htmlFor="eval">ملاحظة تقييم</label>
                <textarea id="eval" className="textarea" rows={3} maxLength={2000} placeholder="ملاحظة تقييم داخلية (لا تظهر للمرشح)" value={note} onChange={e => setNote(e.target.value)} />
                {noteError && <span className="small" style={{ color: 'var(--danger)' }}>{noteError}</span>}
                <div className="row"><Submit pending={pending}>إضافة تقييم</Submit></div>
              </form>
            )}
          </section>
        </div>
        <div className="stack">
          {can(session, 'CoordinateInterviews') && <section className="card"><h2 className="card-title">المقابلات</h2>
            <InterviewScheduler applicationId={app} interviews={interviews} canSchedule={c.status === 'Interview'} onChange={data.reload} />
            {c.status !== 'Interview' && !interviews.length && <p className="muted small">انقل الطلب لمرحلة المقابلة لتتمكن من الجدولة.</p>}</section>}
          <section className="card"><h2 className="card-title">سجل القرارات</h2>
            <Timeline items={history.map(h => ({ key: `${h.revision}`, title: h.fromStatus ? `${applicationStatus[h.fromStatus]?.text} ← ${applicationStatus[h.toStatus]?.text}` : 'تم إرسال الطلب', at: h.occurredAt, note: h.reason ? `${h.reason} — ${short(h.actorUserId)}` : undefined, tone: applicationStatus[h.toStatus]?.tone }))} empty="لا توجد قرارات بعد." />
          </section>
        </div>
      </div>
      <Confirm open={!!cmd} title={cmd ? `${cmds[cmd].label}؟` : ''} text="سيصل المرشح إشعار بتغيّر حالة طلبه. السبب داخلي ولا يظهر له." reason confirmLabel={cmd ? cmds[cmd].label : ''}
        danger={cmd ? cmds[cmd].danger : false} pending={pending} error={error} onCancel={() => { setCmd(null); setError(undefined); }} onConfirm={decide} />
    </>
  );
}
