'use client';
import { useState } from 'react';
import { api, req, type Schemas } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { interviewStatus, inZone } from '@/lib/format';
import { Alert, Confirm, StatusBadge, useToast } from './ui';

type Interview = Schemas['InterviewItem'];

/** C17 — interview invitation with confirm / decline (allowed only before the start time). */
export function InterviewCard({ applicationId, interview, onChange }: { applicationId: string; interview: Interview; onChange: (i: Interview) => void }) {
  const toast = useToast();
  const [ask, setAsk] = useState<'Confirm' | 'Decline' | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const upcoming = new Date(interview.startsAt) > new Date();
  const canConfirm = upcoming && interview.status === 'Invited';
  const canDecline = upcoming && (interview.status === 'Invited' || interview.status === 'Confirmed');

  async function respond(command: 'Confirm' | 'Decline') {
    setPending(true); setError(undefined);
    try {
      const updated = await req(() => api.POST('/api/v1/web/candidate/applications/{id}/interviews/{interview}/response', {
        params: { path: { id: applicationId, interview: interview.id } }, body: { revision: interview.revision, command } }));
      onChange(updated); setAsk(null);
      toast(command === 'Confirm' ? 'تم تأكيد حضور المقابلة' : 'تم إبلاغ الإدارة باعتذارك');
    } catch (e) { setError(errorText(e, { 409: 'تغيّرت المقابلة أو انتهى وقت الرد. حدّث الصفحة.' })); }
    finally { setPending(false); }
  }

  return (
    <div className="card tight">
      <div className="row" style={{ justifyContent: 'space-between' }}>
        <div className="bold">{interview.mode === 'Remote' ? 'مقابلة عن بُعد' : 'مقابلة حضورية'}</div>
        <StatusBadge map={interviewStatus} value={interview.status} />
      </div>
      <dl className="kv">
        <dt>الموعد</dt><dd>{inZone(interview.startsAt, interview.timeZone)} <span className="muted small">({interview.timeZone})</span></dd>
        <dt>المدة</dt><dd>{interview.durationMinutes} دقيقة</dd>
        {interview.instructions && <><dt>التعليمات</dt><dd className="pre">{interview.instructions}</dd></>}
      </dl>
      {(canConfirm || canDecline) && (
        <div className="row">
          {canConfirm && <button className="btn" onClick={() => setAsk('Confirm')}>تأكيد الحضور</button>}
          {canDecline && <button className="btn ghost" onClick={() => setAsk('Decline')}>الاعتذار</button>}
        </div>
      )}
      {error && !ask && <Alert>{error}</Alert>}
      <Confirm open={!!ask} title={ask === 'Confirm' ? 'تأكيد حضور المقابلة؟' : 'الاعتذار عن المقابلة؟'}
        text={ask === 'Decline' ? 'سيتم إبلاغ إدارة التوظيف باعتذارك، ولا يمكن التراجع عن ذلك من هنا.' : 'سيتم إبلاغ إدارة التوظيف بتأكيدك.'}
        confirmLabel={ask === 'Confirm' ? 'تأكيد الحضور' : 'تأكيد الاعتذار'} danger={ask === 'Decline'} pending={pending} error={error}
        onCancel={() => { setAsk(null); setError(undefined); }} onConfirm={() => ask && respond(ask)} />
    </div>
  );
}
