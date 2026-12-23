'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { AuthCard, PasswordInput, emailOk } from '@/components/auth';
import { Alert, Submit, TextInput } from '@/components/ui';

function Confirm() {
  const params = useSearchParams();
  const router = useRouter();
  const [email, setEmail] = useState(params.get('email') ?? '');
  const [code, setCode] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState<{ code?: string; password?: string; email?: string }>({});
  const [error, setError] = useState<string>();
  const [info, setInfo] = useState<string | undefined>(params.get('new') ? 'أرسلنا رمز التأكيد إلى بريدك الإلكتروني. أدخله مع كلمة المرور لتفعيل الحساب.' : undefined);
  const [pending, setPending] = useState(false);
  const [cooldown, setCooldown] = useState(0);
  useEffect(() => { if (cooldown <= 0) return; const t = setTimeout(() => setCooldown(cooldown - 1), 1000); return () => clearTimeout(t); }, [cooldown]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { code: code.trim() ? undefined : 'أدخل رمز التأكيد المرسل إلى بريدك.', password: password.length >= 12 ? undefined : 'أدخل كلمة مرور حسابك (12 حرفاً على الأقل).' };
    setErrors(v); if (v.code || v.password) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/accounts/confirm-email', { body: { token: code.trim(), password } }), { retry: false });
      router.push(`/login?confirmed=1${email ? `&email=${encodeURIComponent(email)}` : ''}`);
    } catch (err) { setError(errorText(err, { 400: 'الرمز غير صحيح أو منتهي الصلاحية، أو أن كلمة المرور لا تطابق الحساب.' })); }
    finally { setPending(false); }
  }

  async function resend() {
    if (!emailOk(email)) { setErrors({ email: 'أدخل بريدك الإلكتروني لإعادة الإرسال.' }); return; }
    setErrors({}); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/accounts/resend-verification', { body: { email: email.trim() } }), { retry: false });
      setInfo('إن كان البريد مسجلاً وغير مؤكد فستصلك رسالة جديدة خلال دقائق.'); setCooldown(60);
    } catch (err) { setError(errorText(err)); }
  }

  return (
    <AuthCard title="تأكيد البريد الإلكتروني" subtitle="أدخل الرمز الذي وصلك عبر البريد لتفعيل حسابك."
      foot={<Link href="/login">العودة إلى تسجيل الدخول</Link>}>
      {info && <Alert tone="info">{info}</Alert>}
      <form className="form" onSubmit={submit} noValidate>
        <TextInput id="email" label="البريد الإلكتروني" type="email" className="input ltr" value={email} maxLength={254} autoComplete="email" onChange={e => setEmail(e.target.value)} error={errors.email} />
        <TextInput id="code" label="رمز التأكيد" className="input ltr" value={code} maxLength={64} autoComplete="one-time-code" onChange={e => setCode(e.target.value)} error={errors.code} required />
        <PasswordInput id="password" label="كلمة المرور" value={password} onChange={setPassword} error={errors.password} hint="لحماية حسابك نطلب كلمة المرور التي أنشأت بها الحساب." />
        {error && <Alert>{error}</Alert>}
        <Submit pending={pending} className="btn block">تأكيد الحساب</Submit>
        <button type="button" className="btn ghost block" onClick={resend} disabled={cooldown > 0}>
          {cooldown > 0 ? `إعادة الإرسال بعد ${cooldown} ث` : 'إعادة إرسال الرمز'}</button>
      </form>
    </AuthCard>
  );
}
export default function Page() { return <Suspense><Confirm /></Suspense>; }
