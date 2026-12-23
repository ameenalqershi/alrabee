'use client';
import { useParams, useRouter } from 'next/navigation';
import { useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { ref } from '@/lib/format';
import { Alert, Back, Empty, Failure, Loading, PageHead, Select, Submit, TextArea, useToast } from '@/components/ui';

const reasons = ['تم شغل الوظيفة داخلياً', 'تغيّر الاحتياج أو الميزانية', 'تأجيل التوظيف', 'أرسلت الطلب بالخطأ', 'سبب آخر'];

/** R06 — request cancellation; the administration decides. */
export default function Cancel() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const r = useAsync(() => req(() => api.GET('/api/v1/web/employer/staffing-requests/{id}', { params: { path: { id } } })), [id]);
  const [reason, setReason] = useState('');
  const [notes, setNotes] = useState('');
  const [touched, setTouched] = useState(false);
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  if (r.loading) return <Loading />;
  if (r.error) return <Failure error={r.error} retry={r.reload} />;
  const s = r.data!;
  if (!['Submitted', 'UnderReview', 'NeedsInformation', 'Approved'].includes(s.status))
    return <Empty icon="!" title="لا يمكن طلب إلغاء هذا الطلب" text="الطلب في حالة نهائية أو أن طلب إلغاء قائم بالفعل." action={<a className="btn" href={`/employer/requests/${id}`}>العودة للطلب</a>} />;

  async function submit(e: FormEvent) {
    e.preventDefault(); setTouched(true);
    if (!reason) return;
    setPending(true); setError(undefined);
    const text = notes.trim() ? `${reason}\n${notes.trim()}` : reason;
    try {
      await req(() => api.POST('/api/v1/web/employer/staffing-requests/{id}/actions', { params: { path: { id } }, body: { revision: s.revision, command: 'RequestCancellation', reason: text } }));
      toast('أُرسل طلب الإلغاء للإدارة'); router.push(`/employer/requests/${id}`);
    } catch (err) { setError(errorText(err, { 409: 'تغيرت حالة الطلب منذ فتح الصفحة. حدّث الصفحة.' })); } finally { setPending(false); }
  }
  return (
    <div className="narrow">
      <Back href={`/employer/requests/${id}`}>الطلب</Back>
      <PageHead title="طلب إلغاء الاحتياج" subtitle={`${ref('REQ', id)} · ${s.title} · طلب إلغاء تراجعه الإدارة`} />
      <form className="form-card form" onSubmit={submit} noValidate>
        <Select id="reason" label="سبب طلب الإلغاء" required value={reason} placeholder="اختر السبب" options={reasons.map(x => [x, x])} onChange={e => setReason(e.target.value)} error={touched && !reason ? 'اختر سبب الإلغاء.' : undefined} />
        <TextArea id="notes" label="ملاحظات إضافية (اختياري)" value={notes} maxLength={3800} rows={4} onChange={e => setNotes(e.target.value)} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Submit pending={pending} className="btn danger">إرسال طلب الإلغاء</Submit></div>
      </form>
    </div>
  );
}
