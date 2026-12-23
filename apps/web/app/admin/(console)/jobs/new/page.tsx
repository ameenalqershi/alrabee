'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { allStaffing } from '@/lib/staffing';
import { ref } from '@/lib/format';
import { JobFields, validateJob, type JobDetails } from '@/components/job-form';
import { Alert, Back, Empty, Failure, Loading, PageHead, Select, Submit, TextInput } from '@/components/ui';

/** A10 — prepare a draft advertisement from an approved staffing request. */
function NewJob() {
  const params = useSearchParams();
  const router = useRouter();
  const approved = useAsync(() => allStaffing(true).then(x => x.filter(r => r.status === 'Approved')), []);
  const [staffing, setStaffing] = useState(params.get('staffing') ?? '');
  const [d, setD] = useState<JobDetails>({ title: '', description: '', city: '', employmentType: 'FullTime', expiresAt: null, category: null, minimumExperienceYears: null, workMode: null });
  const [reason, setReason] = useState('إعداد إعلان من طلب احتياج معتمد');
  const [errors, setErrors] = useState<ReturnType<typeof validateJob> & { staffing?: string; reason?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  useEffect(() => {
    const s = approved.data?.find(r => r.id === staffing);
    if (s && !d.title) setD({ ...d, title: s.title, city: s.city, employmentType: s.employmentType, workMode: s.workMode ?? null, description: s.requirements });
  }, [staffing, approved.data]); // eslint-disable-line react-hooks/exhaustive-deps

  if (approved.loading) return <Loading />;
  if (approved.error) return <Failure error={approved.error} retry={approved.reload} signInHref="/admin/login" />;
  if (!approved.data!.length) return <Empty icon="📝" title="لا توجد طلبات احتياج معتمدة" text="يُعد الإعلان فقط من طلب احتياج معتمد." action={<Link className="btn" href="/admin/staffing">طلبات الاحتياج</Link>} />;

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { ...validateJob(d), staffing: staffing ? undefined : 'اختر طلب الاحتياج.', reason: reason.trim().length >= 3 ? undefined : 'السبب مطلوب.' };
    setErrors(v); if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try {
      const j = await req(() => api.POST('/api/v1/staff/web/jobs', { body: { staffingRequestId: staffing, details: { ...d, title: d.title.trim(), description: d.description.trim() }, reason: reason.trim() } }));
      router.push(`/admin/jobs/${j.id}`);
    } catch (err) { setError(errorText(err, { 409: 'لا يمكن إنشاء إعلان لهذا الطلب (ليس معتمداً أو لديه إعلان قائم).' })); } finally { setPending(false); }
  }
  return (
    <div className="narrow" style={{ maxWidth: 880 }}>
      <Back href="/admin/jobs">الإعلانات</Back>
      <PageHead title="إنشاء إعلان" subtitle="يُحفظ كمسودة، ثم يُرسل للنشر ويُعتمد من صاحب صلاحية النشر." />
      <form className="form-card form" onSubmit={submit} noValidate>
        <Select id="staffing" label="طلب الاحتياج المعتمد" required value={staffing} placeholder="اختر الطلب" options={approved.data!.map(r => [r.id, `${ref('REQ', r.id)} · ${r.title} · ${r.city}`])} onChange={e => setStaffing(e.target.value)} error={errors.staffing} />
        <JobFields value={d} onChange={setD} errors={errors} />
        <TextInput id="reason" label="سبب الإجراء (للسجل)" required value={reason} maxLength={1000} onChange={e => setReason(e.target.value)} error={errors.reason} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Submit pending={pending}>حفظ كمسودة</Submit></div>
      </form>
    </div>
  );
}
export default function Page() { return <Suspense><NewJob /></Suspense>; }
