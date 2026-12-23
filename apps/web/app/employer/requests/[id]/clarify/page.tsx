'use client';
import { useParams, useRouter } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { detailsOf, validateDetails, type StaffingDetails } from '@/lib/staffing';
import { ref } from '@/lib/format';
import { StaffingFields } from '@/components/staffing-form';
import { Alert, Back, Empty, Failure, Loading, PageHead, Submit, TextArea, useToast } from '@/components/ui';

/** R04 — answer the administration's information request; details may be corrected at the same time. */
export default function Clarify() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const r = useAsync(() => req(() => api.GET('/api/v1/web/employer/staffing-requests/{id}', { params: { path: { id } } })), [id]);
  const [d, setD] = useState<StaffingDetails>();
  const [reason, setReason] = useState('');
  const [errors, setErrors] = useState<ReturnType<typeof validateDetails> & { reason?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  useEffect(() => { if (r.data) setD(detailsOf(r.data)); }, [r.data]);
  if (r.loading || (!d && !r.error)) return <Loading />;
  if (r.error) return <Failure error={r.error} retry={r.reload} />;
  const s = r.data!;
  if (s.status !== 'NeedsInformation') return <Empty icon="✓" title="لا يحتاج هذا الطلب استكمالاً" text="يمكن استكمال الطلب فقط عندما تطلب الإدارة معلومات إضافية." action={<a className="btn" href={`/employer/requests/${id}`}>العودة للطلب</a>} />;

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { ...validateDetails(d!), reason: reason.trim().length < 5 ? 'اكتب التوضيح المطلوب (5 أحرف على الأقل).' : undefined };
    setErrors(v); if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/web/employer/staffing-requests/{id}/actions', { params: { path: { id } }, body: { revision: s.revision, command: 'Clarify', reason: reason.trim(), details: d } }));
      toast('أُرسل الاستكمال إلى الإدارة'); router.push(`/employer/requests/${id}`);
    } catch (err) { setError(errorText(err, { 409: 'تغيرت حالة الطلب منذ فتح الصفحة. حدّث الصفحة.' })); } finally { setPending(false); }
  }

  return (
    <div className="narrow" style={{ maxWidth: 820 }}>
      <Back href={`/employer/requests/${id}`}>الطلب</Back>
      <PageHead title="استكمال طلب الاحتياج" subtitle={`${ref('REQ', id)} · طلبت الإدارة معلومات إضافية`} />
      {s.clarificationMessage && <Alert tone="warn"><span className="bold">ملاحظات الإدارة: </span><span className="pre">{s.clarificationMessage}</span></Alert>}
      <form className="form-card form" onSubmit={submit} noValidate>
        <TextArea id="reason" label="التوضيح المطلوب" required value={reason} maxLength={4000} rows={4} onChange={e => setReason(e.target.value)} error={errors.reason} />
        <div className="divider" /><h2 className="card-title">تحديث التفاصيل (عند الحاجة)</h2>
        <StaffingFields value={d!} onChange={setD} errors={errors} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Submit pending={pending}>إرسال الاستكمال</Submit></div>
      </form>
    </div>
  );
}
