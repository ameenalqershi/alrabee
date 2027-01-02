'use client';
import Link from 'next/link';
import { useParams, useRouter } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { api, req, ApiError } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { usePublicSession } from '@/lib/session';
import { applicationFor } from '@/lib/applications';
import { jobMeta } from '@/lib/format';
import { CvPicker } from '@/components/cv-picker';
import { Alert, Empty, Failure, Loading, PageHead, Submit, TextArea, TextInput } from '@/components/ui';

export default function Apply() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const { session, ready } = usePublicSession();
  const candidate = session?.accountKind === 'Candidate';
  useEffect(() => { if (ready && !session) router.replace(`/login?next=/jobs/${id}/apply`); }, [ready, session, router, id]);
  const job = useAsync(() => req(() => api.GET('/api/v1/jobs/{id}', { params: { path: { id } } })), [id]);
  const profile = useAsync(() => req(() => api.GET('/api/v1/web/candidate/profile')), [candidate], candidate);
  const applied = useAsync(() => applicationFor(id), [id, candidate], candidate);
  const [cv, setCv] = useState('');
  const [letter, setLetter] = useState('');
  const [consent, setConsent] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();
  const [touched, setTouched] = useState(false);

  if (!ready || job.loading || (candidate && applied.loading)) return <Loading />;
  if (job.error) return <Failure error={job.error} retry={job.reload} />;
  if (!candidate) return <Empty icon="⛔" title="التقديم للباحثين عن عمل" text="سجّل الدخول بحساب باحث عن عمل للتقديم على الوظائف." action={<Link className="btn" href={`/login?next=/jobs/${id}/apply`}>تسجيل الدخول</Link>} />;

  if (applied.data) return <Empty icon="📄" title="سبق أن قدّمت على هذه الوظيفة" text={applied.data.status === 'Withdrawn' ? 'سحبت طلبك السابق، ولا يمكن التقديم على الوظيفة نفسها مرة أخرى.' : 'تابع حالة طلبك من صفحة طلباتي.'} action={<Link className="btn" href={`/candidate/applications/${applied.data.id}`}>متابعة طلبي</Link>} />;

  async function submit(e: FormEvent) {
    e.preventDefault(); setTouched(true);
    if (!cv || !consent) return;
    setPending(true); setError(undefined);
    try {
      const receipt = await req(() => api.POST('/api/v1/web/candidate/jobs/{id}/applications', {
        params: { path: { id } }, body: { documentId: cv, coverLetter: letter.trim() || null, consentVersion: 'cv-sharing-v1' },
      }));
      router.push(`/jobs/${id}/applied?application=${receipt.id}`);
    } catch (err) {
      setError(err instanceof ApiError && err.status === 409
        ? 'سبق أن قدّمت على هذه الوظيفة أو سحبت طلبك عليها. يمكنك متابعة طلبك من صفحة طلباتي.'
        : errorText(err, { 404: 'هذه الوظيفة لم تعد متاحة للتقديم، أو أن السيرة المختارة غير متاحة.' }));
    } finally { setPending(false); }
  }

  return (
    <div className="narrow">
      <Link href={`/jobs/${id}`} className="btn link small">→ العودة إلى تفاصيل الوظيفة</Link>
      <PageHead title="قدّم على الوظيفة" subtitle={`${job.data!.title} · ${jobMeta(job.data!)}`} />
      <form className="form-card form" onSubmit={submit} noValidate>
        <div className="grid-2">
          <TextInput label="الاسم الكامل" value={profile.data?.displayName ?? ''} readOnly hint={<Link href="/candidate/profile">تعديل من ملفي المهني</Link>} />
          <TextInput label="المدينة" value={profile.data?.city ?? ''} readOnly placeholder="غير محددة" />
        </div>
        <CvPicker value={cv} onChange={setCv} />
        {touched && !cv && <span className="error small" style={{ color: 'var(--danger)' }}>اختر سيرة ذاتية جاهزة أو ارفع سيرة جديدة.</span>}
        <TextArea label="رسالة تعريفية (اختياري)" value={letter} onChange={e => setLetter(e.target.value)} maxLength={8000} rows={6}
          placeholder="عرّف بنفسك باختصار ولماذا تناسبك هذه الوظيفة" hint="نص عادي فقط؛ لا تضمّن بيانات حساسة." />
        <label className="check">
          <input type="checkbox" checked={consent} onChange={e => setConsent(e.target.checked)} aria-invalid={touched && !consent || undefined} />
          <span>أوافق على الاحتفاظ بالسيرة الذاتية المختارة مع هذا الطلب ومشاركتها مع موظفي التوظيف المخولين في إدارة الربيع فقط لمعالجة طلبي، ولا تُرسل مباشرة إلى جهة العمل. <Link href="/terms" className="bold">سياسة الخصوصية</Link></span>
        </label>
        {touched && !consent && <span className="small" style={{ color: 'var(--danger)' }}>الموافقة مطلوبة لإرسال الطلب.</span>}
        {error && <Alert>{error}</Alert>}
        <Submit pending={pending} className="btn block">إرسال الطلب</Submit>
      </form>
    </div>
  );
}
