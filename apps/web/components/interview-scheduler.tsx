'use client';
import { useMemo, useState, type FormEvent } from 'react';
import { api, req, newId, type Schemas } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { zonedIso, zones } from '@/lib/admin';
import { staffInterviewStatus, inZone } from '@/lib/format';
import { Alert, Confirm, Select, StatusBadge, Submit, TextArea, TextInput, useToast } from './ui';

type Interview = Schemas['InterviewItem'];

const ended = (i: Interview) => +new Date(i.startsAt) + i.durationMinutes * 60000 <= Date.now();

/** A36 — schedule an interview and cancel / complete existing ones. */
export function InterviewScheduler({ applicationId, interviews, canSchedule, onChange }: { applicationId: string; interviews: Interview[]; canSchedule: boolean; onChange: () => void }) {
  const toast = useToast();
  const id = useMemo(() => newId(), [interviews.length]); // eslint-disable-line react-hooks/exhaustive-deps
  const tomorrow = new Date(Date.now() + 86400000).toISOString().slice(0, 10);
  const [f, setF] = useState({ date: tomorrow, time: '10:00', zone: 'Asia/Aden', duration: 30, mode: 'Remote' as 'Remote' | 'InPerson', instructions: '' });
  const [errors, setErrors] = useState<Record<string, string | undefined>>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const [open, setOpen] = useState(false);
  const [change, setChange] = useState<{ i: Interview; command: 'Cancel' | 'Complete' } | null>(null);

  async function schedule(e: FormEvent) {
    e.preventDefault();
    const startsAt = zonedIso(f.date, f.time, f.zone);
    const v = {
      date: new Date(startsAt) <= new Date() ? 'الموعد يجب أن يكون في المستقبل.' : new Date(startsAt).getTime() > Date.now() + 180 * 86400000 ? 'لا يتجاوز 180 يوماً.' : undefined,
      duration: f.duration < 15 || f.duration > 180 ? 'المدة بين 15 و180 دقيقة.' : undefined,
      instructions: f.instructions.trim().length < 5 ? 'اكتب تعليمات الحضور (رابط الاجتماع أو العنوان).' : undefined,
    };
    setErrors(v); if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/staff/web/applications/{id}/interviews', { params: { path: { id: applicationId } }, body: { id, startsAt, durationMinutes: f.duration, timeZone: f.zone, mode: f.mode, instructions: f.instructions.trim() } }));
      toast('أُرسلت دعوة المقابلة للمرشح'); setOpen(false); onChange();
    } catch (err) { setError(errorText(err, { 409: 'يجب أن يكون الطلب في مرحلة المقابلة، ولا توجد مقابلة نشطة أخرى.', 400: 'تحقق من الموعد والمنطقة الزمنية والمدة.' })); } finally { setPending(false); }
  }
  async function decide() {
    if (!change) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/staff/web/applications/{id}/interviews/{interview}/decision', { params: { path: { id: applicationId, interview: change.i.id } }, body: { revision: change.i.revision, command: change.command } }));
      toast(change.command === 'Cancel' ? 'أُلغيت المقابلة' : 'سُجّلت المقابلة كمكتملة'); setChange(null); onChange();
    } catch (err) { setError(errorText(err, { 409: change.command === 'Complete' ? 'يمكن إكمال المقابلة المؤكدة بعد انتهاء موعدها فقط.' : 'تغيرت حالة المقابلة. حدّث الصفحة.' })); } finally { setPending(false); }
  }
  const active = interviews.some(i => i.status === 'Invited' || i.status === 'Confirmed');

  return (
    <div className="stack">
      {interviews.length === 0 && <p className="muted">لا توجد مقابلات.</p>}
      {interviews.map(i => (
        <div key={i.id} className="card tight">
          <div className="row" style={{ justifyContent: 'space-between' }}><span className="bold">{i.mode === 'Remote' ? 'عن بُعد' : 'حضورية'} · {inZone(i.startsAt, i.timeZone)}</span><StatusBadge map={staffInterviewStatus} value={i.status} /></div>
          <div className="muted small">{i.durationMinutes} دقيقة · {i.timeZone}</div><p className="pre small">{i.instructions}</p>
          <div className="row">
            {(i.status === 'Invited' || i.status === 'Confirmed') && <button className="btn ghost small danger-text" onClick={() => setChange({ i, command: 'Cancel' })}>إلغاء</button>}
            {i.status === 'Confirmed' && (ended(i) ? <button className="btn ghost small" onClick={() => setChange({ i, command: 'Complete' })}>تسجيل كمكتملة</button> : <span className="muted small">تُسجَّل كمكتملة بعد انتهاء موعدها.</span>)}
          </div>
        </div>
      ))}
      {canSchedule && !active && !open && <button className="btn" onClick={() => setOpen(true)}>جدولة مقابلة</button>}
      {open && (
        <form className="card tight form" onSubmit={schedule} noValidate style={{ borderColor: 'var(--accent)' }}>
          <div className="grid-2">
            <TextInput id="iv-date" label="التاريخ" type="date" required min={new Date().toISOString().slice(0, 10)} value={f.date} onChange={e => setF({ ...f, date: e.target.value })} error={errors.date} />
            <TextInput id="iv-time" label="الوقت" type="time" required value={f.time} onChange={e => setF({ ...f, time: e.target.value })} />
            <Select id="iv-zone" label="المنطقة الزمنية" value={f.zone} options={zones.map(z => [z, z])} onChange={e => setF({ ...f, zone: e.target.value })} />
            <TextInput id="iv-dur" label="المدة (دقيقة)" type="number" min={15} max={180} step={15} value={f.duration} onChange={e => setF({ ...f, duration: e.target.valueAsNumber })} error={errors.duration} />
            <Select id="iv-mode" label="نوع المقابلة" value={f.mode} options={[['Remote', 'عن بُعد'], ['InPerson', 'حضورية']]} onChange={e => setF({ ...f, mode: e.target.value as never })} />
          </div>
          <TextArea id="iv-ins" label="تعليمات للمرشح" required value={f.instructions} maxLength={1000} rows={3} placeholder="رابط الاجتماع أو العنوان والمستندات المطلوبة" onChange={e => setF({ ...f, instructions: e.target.value })} error={errors.instructions} />
          {error && <Alert>{error}</Alert>}
          <div className="form-actions"><Submit pending={pending}>إرسال الدعوة</Submit><button type="button" className="btn ghost" onClick={() => setOpen(false)}>إلغاء</button></div>
        </form>
      )}
      {error && !open && !change && <Alert>{error}</Alert>}
      <Confirm open={!!change} title={change?.command === 'Cancel' ? 'إلغاء المقابلة؟' : 'تسجيل المقابلة كمكتملة؟'} danger={change?.command === 'Cancel'} confirmLabel="تأكيد"
        pending={pending} error={error} onCancel={() => { setChange(null); setError(undefined); }} onConfirm={decide} />
    </div>
  );
}
