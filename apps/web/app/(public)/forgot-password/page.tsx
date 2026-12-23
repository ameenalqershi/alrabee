'use client';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { Suspense, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { AuthCard, emailOk } from '@/components/auth';
import { Alert, Submit, TextInput } from '@/components/ui';

function Forgot() {
  const params = useSearchParams();
  const [email, setEmail] = useState(params.get('email') ?? '');
  const [fieldError, setFieldError] = useState<string>();
  const [error, setError] = useState<string>();
  const [sent, setSent] = useState(false);
  const [pending, setPending] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!emailOk(email)) { setFieldError('أدخل بريداً إلكترونياً صحيحاً.'); return; }
    setFieldError(undefined); setPending(true); setError(undefined);
    try { await req(() => api.POST('/api/v1/sessions/recovery/request', { body: { email: email.trim() } }), { retry: false }); setSent(true); }
    catch (err) { setError(errorText(err)); } finally { setPending(false); }
  }

  return (
    <AuthCard title="استعادة كلمة المرور" subtitle="أدخل بريدك وسنرسل إليك رمزاً لتعيين كلمة مرور جديدة."
      foot={<Link href="/login">العودة إلى تسجيل الدخول</Link>}>
      {sent ? (
        <div className="stack">
          <Alert tone="ok">إن كان البريد مسجلاً لدينا فستصلك رسالة تحتوي رمز الاستعادة خلال دقائق.</Alert>
          <Link className="btn block" href={`/reset-password?email=${encodeURIComponent(email.trim())}`}>لدي الرمز، تعيين كلمة المرور</Link>
        </div>
      ) : (
        <form className="form" onSubmit={submit} noValidate>
          <TextInput id="email" label="البريد الإلكتروني" type="email" className="input ltr" value={email} maxLength={254} autoComplete="email" onChange={e => setEmail(e.target.value)} error={fieldError} required />
          {error && <Alert>{error}</Alert>}
          <Submit pending={pending} className="btn block">إرسال رمز الاستعادة</Submit>
        </form>
      )}
    </AuthCard>
  );
}
export default function Page() { return <Suspense><Forgot /></Suspense>; }
