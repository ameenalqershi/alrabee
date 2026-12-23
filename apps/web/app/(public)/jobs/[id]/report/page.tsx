'use client';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { useMemo, useState, type FormEvent } from 'react';
import { api, req, newId } from '@/lib/api/client';
import { useAsync, errorText } from '@/lib/hooks';
import { usePublicSession } from '@/lib/session';
import { reportCategories } from '@/lib/format';
import { Alert, Empty, Failure, Loading, PageHead, Submit, TextArea } from '@/components/ui';

type Category = keyof typeof reportCategories;

/** C25 — report an advertisement. The report id is generated once so a retried submit is idempotent. */
export default function Report() {
  const { id } = useParams<{ id: string }>();
  const { session, ready } = usePublicSession();
  const job = useAsync(() => req(() => api.GET('/api/v1/jobs/{id}', { params: { path: { id } } })), [id]);
  const reportId = useMemo(() => newId(), []);
  const [category, setCategory] = useState<Category | ''>('');
  const [text, setText] = useState('');
  const [touched, setTouched] = useState(false);
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const [done, setDone] = useState<string>();

  if (!ready || job.loading) return <Loading />;
  if (job.error) return <Failure error={job.error} retry={job.reload} />;
  if (!session) return <Empty icon="🔒" title="سجّل الدخول للإبلاغ" text="نطلب تسجيل الدخول لمنع البلاغات المزعجة ولمتابعة نتيجة بلاغك."
    action={<Link className="btn" href={`/login?next=/jobs/${id}/report`}>تسجيل الدخول</Link>} />;
  if (done) return (
    <div className="state" style={{ marginTop: 40 }}>
      <div className="icon ok">✓</div><h1>تم استلام بلاغك</h1>
      <p>رقم البلاغ <span className="ltr bold">{done.slice(0, 8).toUpperCase()}</span>. سيراجعه فريق الإدارة ويتخذ الإجراء المناسب.</p>
      <Link className="btn" href={`/jobs/${id}`}>العودة إلى الوظيفة</Link>
    </div>
  );

  const invalidText = text.trim().length < 10;
  async function submit(e: FormEvent) {
    e.preventDefault(); setTouched(true);
    if (!category || invalidText) return;
    setPending(true); setError(undefined);
    try {
      const r = await req(() => api.POST('/api/v1/web/reports/jobs/{job}', { params: { path: { job: id } }, body: { reportId, category: category as Category, description: text.trim() } }));
      setDone(r.id);
    } catch (err) { setError(errorText(err, { 409: 'لديك بلاغ سابق على هذه الوظيفة قيد المراجعة.', 404: 'الوظيفة لم تعد متاحة.' })); }
    finally { setPending(false); }
  }

  return (
    <div className="narrow">
      <Link href={`/jobs/${id}`} className="btn link small">→ العودة إلى الوظيفة</Link>
      <PageHead title="الإبلاغ عن إعلان" subtitle={job.data!.title} />
      <form className="form-card form" onSubmit={submit} noValidate>
        <fieldset style={{ border: 0, padding: 0, margin: 0 }} className="stack">
          <legend className="label bold" style={{ marginBottom: 8 }}>سبب البلاغ</legend>
          {(Object.keys(reportCategories) as Category[]).map(c => (
            <label key={c} className="check card tight"><input type="radio" name="category" value={c} checked={category === c} onChange={() => setCategory(c)} /><span>{reportCategories[c]}</span></label>
          ))}
          {touched && !category && <span className="small" style={{ color: 'var(--danger)' }}>اختر سبب البلاغ.</span>}
        </fieldset>
        <TextArea id="description" label="التفاصيل" value={text} onChange={e => setText(e.target.value)} maxLength={2000} rows={5} required
          placeholder="صف المشكلة بوضوح (10 أحرف على الأقل)" error={touched && invalidText ? 'اكتب وصفاً لا يقل عن 10 أحرف.' : undefined} />
        {error && <Alert>{error}</Alert>}
        <div className="form-actions"><Link className="btn ghost" href={`/jobs/${id}`}>إلغاء</Link><Submit pending={pending}>إرسال البلاغ</Submit></div>
      </form>
    </div>
  );
}
