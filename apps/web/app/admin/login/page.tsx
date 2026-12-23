'use client';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState, type FormEvent } from 'react';
import { api, req, ApiError, resetCsrf } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { useStaffSession } from '@/lib/session';
import { AuthCard, PasswordInput, emailOk, safeNext } from '@/components/auth';
import { Brand } from '@/components/chrome';
import { Alert, Submit, TextInput } from '@/components/ui';

/** A24 / A25 — staff sign-in: credentials, then the authenticator code. The API verifies all three in one call. */
function StaffLogin() {
  const params = useSearchParams();
  const router = useRouter();
  const { session, ready, refresh } = useStaffSession();
  const next = safeNext(params.get('next'))?.startsWith('/admin') ? safeNext(params.get('next'))! : '/admin';
  const [step, setStep] = useState<1 | 2>(1);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [errors, setErrors] = useState<{ email?: string; password?: string; code?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  useEffect(() => { if (ready && session) router.replace(next); }, [ready, session]); // eslint-disable-line react-hooks/exhaustive-deps

  function first(e: FormEvent) {
    e.preventDefault();
    const v = { email: emailOk(email) ? undefined : 'أدخل بريد العمل الصحيح.', password: password.length >= 12 ? undefined : 'كلمة المرور 12 حرفاً على الأقل.' };
    setErrors(v); if (v.email || v.password) return;
    setError(undefined); setStep(2);
  }
  async function second(e: FormEvent) {
    e.preventDefault();
    const c = code.replace(/\s/g, '');
    if (!/^\d{6}$/.test(c)) { setErrors({ code: 'أدخل الرمز المكوّن من 6 أرقام من تطبيق المصادقة.' }); return; }
    setErrors({}); setPending(true); setError(undefined);
    try {
      resetCsrf('staff');
      await req(() => api.POST('/api/v1/staff/web/sessions/login', { body: { email: email.trim(), password, code: c } }), { retry: false });
      await refresh(); router.replace(next);
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { setStep(1); setCode(''); setError('بيانات الدخول أو رمز التحقق غير صحيحة، أو أن الحساب معطّل.'); }
      else setError(errorText(err));
    } finally { setPending(false); }
  }

  return (
    <div className="container">
      <div style={{ display: 'flex', justifyContent: 'center', marginTop: 32 }}><Brand href="/admin/login" /></div>
      <AuthCard title={step === 1 ? 'دخول فريق الإدارة' : 'التحقق بخطوتين'}
        subtitle={step === 1 ? 'لوحة الإدارة مخصصة لموظفي الربيع المخولين فقط.' : 'أدخل الرمز الظاهر في تطبيق المصادقة.'}
        foot="لا توجد صفحة تسجيل للموظفين؛ تُنشأ الحسابات من فريق التشغيل.">
        {params.get('expired') && step === 1 && <Alert tone="warn">انتهت جلسة الإدارة (15 دقيقة). سجّل الدخول مجدداً.</Alert>}
        {error && <Alert>{error}</Alert>}
        {step === 1 ? (
          <form className="form" onSubmit={first} noValidate>
            <TextInput id="email" label="بريد العمل" type="email" className="input ltr" autoComplete="username" value={email} maxLength={254} onChange={e => setEmail(e.target.value)} error={errors.email} required />
            <PasswordInput id="password" label="كلمة المرور" value={password} onChange={setPassword} error={errors.password} />
            <button className="btn block">متابعة</button>
          </form>
        ) : (
          <form className="form" onSubmit={second} noValidate>
            <p className="muted small" style={{ margin: 0 }}>الحساب: <span className="ltr">{email}</span></p>
            <TextInput autoFocus id="code" label="رمز التحقق" className="input ltr otp" inputMode="numeric" autoComplete="one-time-code" maxLength={7} value={code}
              onChange={e => setCode(e.target.value.replace(/[^\d ]/g, ''))} error={errors.code} required />
            <Submit pending={pending} className="btn block">تحقق ودخول</Submit>
            <button type="button" className="btn ghost block" onClick={() => { setStep(1); setCode(''); }}>رجوع</button>
          </form>
        )}
      </AuthCard>
    </div>
  );
}
export default function Page() { return <Suspense><StaffLogin /></Suspense>; }
