'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState, type FormEvent } from 'react';
import { api, req, ApiError, resetCsrf } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { usePublicSession } from '@/lib/session';
import { AuthCard, PasswordInput, emailOk, safeNext } from '@/components/auth';
import { Alert, Submit, TextInput } from '@/components/ui';

function Login() {
  const params = useSearchParams();
  const router = useRouter();
  const { session, ready, refresh } = usePublicSession();
  const next = safeNext(params.get('next'));
  const [email, setEmail] = useState(params.get('email') ?? '');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState<{ email?: string; password?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const home = (kind?: string) => next ?? (kind === 'Employer' ? '/employer' : '/candidate');
  useEffect(() => { if (ready && session) router.replace(home(session.accountKind)); }, [ready, session]); // eslint-disable-line react-hooks/exhaustive-deps

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { email: emailOk(email) ? undefined : 'أدخل بريداً إلكترونياً صحيحاً.', password: password ? undefined : 'أدخل كلمة المرور.' };
    setErrors(v); if (v.email || v.password) return;
    setPending(true); setError(undefined);
    try {
      resetCsrf('public');
      const s = await req(() => api.POST('/api/v1/web/sessions/login', { body: { email: email.trim(), password } }), { retry: false });
      await refresh();
      router.replace(home(s.accountKind));
    } catch (err) {
      setError(err instanceof ApiError && err.status === 401
        ? 'البريد الإلكتروني أو كلمة المرور غير صحيحة، أو أن البريد لم يُؤكَّد بعد، أو أن الحساب موقوف.'
        : errorText(err));
    } finally { setPending(false); }
  }

  return (
    <AuthCard title="تسجيل الدخول" subtitle="ادخل إلى حسابك لمتابعة طلباتك ووظائفك المحفوظة."
      foot={<>ليس لديك حساب؟ <Link href="/register" className="bold">إنشاء حساب جديد</Link></>}>
      {params.get('confirmed') && <Alert tone="ok">تم تأكيد بريدك الإلكتروني. يمكنك الآن تسجيل الدخول.</Alert>}
      {params.get('reset') && <Alert tone="ok">تم تغيير كلمة المرور. سجّل الدخول بكلمة المرور الجديدة.</Alert>}
      {params.get('expired') && <Alert tone="warn">انتهت جلستك. سجّل الدخول من جديد للمتابعة.</Alert>}
      <form className="form" onSubmit={submit} noValidate>
        <TextInput id="email" label="البريد الإلكتروني" type="email" className="input ltr" autoComplete="email" value={email} maxLength={254}
          onChange={e => setEmail(e.target.value)} error={errors.email} required />
        <PasswordInput id="password" label="كلمة المرور" value={password} onChange={setPassword} error={errors.password} />
        <div className="row" style={{ justifyContent: 'space-between' }}>
          <Link href={`/forgot-password${email ? `?email=${encodeURIComponent(email)}` : ''}`} className="small">نسيت كلمة المرور؟</Link>
          <Link href={`/confirm-email${email ? `?email=${encodeURIComponent(email)}` : ''}`} className="small muted">تأكيد البريد</Link>
        </div>
        {error && <Alert>{error}</Alert>}
        <Submit pending={pending} className="btn block">تسجيل الدخول</Submit>
      </form>
    </AuthCard>
  );
}
export default function Page() { return <Suspense><Login /></Suspense>; }
