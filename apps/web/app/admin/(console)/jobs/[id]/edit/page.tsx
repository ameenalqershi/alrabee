'use client';
import { useParams, useRouter } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { JobFields, validateJob, type JobDetails } from '@/components/job-form';
import { Alert, Back, Failure, Loading, PageHead, Submit, TextInput, useToast } from '@/components/ui';

/** A31 — edit an advertisement (Draft, Pending or Published) with a recorded reason. */
export default function EditJob() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const job = useAsync(() => req(() => api.GET('/api/v1/staff/web/jobs/{id}', { params: { path: { id } } })), [id]);
  const [d, setD] = useState<JobDetails>();
  const [reason, setReason] = useState('');
  const [errors, setErrors] = useState<ReturnType<typeof validateJob> & { reason?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  useEffect(() => { const j = job.data; if (j) setD({ title: j.title, description: j.description, city: j.city, employmentType: j.employmentType, expiresAt: j.expiresAt ?? null, category: j.category ?? null, minimumExperienceYears: j.minimumExperienceYears ?? null, workMode: j.workMode ?? null }); }, [job.data]);
  if (job.loading || (!d && !job.error)) return <Loading />;
  if (job.error) return <Failure error={job.error} retry={job.reload} signInHref="/admin/login" />;
  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { ...validateJob(d!), reason: reason.trim().length >= 3 ? undefined : 'اكتب سبب التعديل.' };
    setErrors(v); if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try { await req(() => api.PUT('/api/v1/staff/web/jobs/{id}', { params: { path: { id } }, body: { revision: job.data!.revision, details: d!, reason: reason.trim() } })); toast('تم حفظ التعديل'); router.push(`/admin/jobs/${id}`); }
    catch (err) { setError(errorText(err, { 409: 'عُدّل الإعلان أو تغيرت حالته من مكان آخر. حدّث الصفحة.' })); } finally { setPending(false); }
  }
  return (
    <div className="narrow" style={{ maxWidth: 880 }}>
      <Back href={`/admin/jobs/${id}`}>الإعلان</Back>
      <PageHead title="تعديل الإعلان" subtitle={job.data!.status === 'Published' ? 'الإعلان منشور؛ يظهر التعديل للزوار فوراً.' : undefined} />
      <form className="form-card form" onSubmit={submit} noValidate>
        <JobFields value={d!} onChange={setD} errors={errors} />
        <TextInput id="reason" label="سبب التعديل (للسجل)" required value={reason} maxLength={1000} onChange={e => setReason(e.target.value)} error={errors.reason} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Submit pending={pending}>حفظ التعديل</Submit></div>
      </form>
    </div>
  );
}
