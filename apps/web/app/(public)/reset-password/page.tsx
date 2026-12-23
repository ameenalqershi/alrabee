'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { AuthCard, PasswordInput, passwordProblem, strength } from '@/components/auth';
import { Alert, Submit, TextInput } from '@/components/ui';

function Reset() {
  const params = useSearchParams();
  const router = useRouter();
  const email = params.get('email') ?? '';
  const [code, setCode] = useState(params.get('token') ?? '');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [errors, setErrors] = useState<{ code?: string; password?: string; confirm?: string }>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = { code: code.trim() ? undefined : 'أدخل رمز الاستعادة.', password: passwordProblem(password), confirm: confirm === password ? undefined : 'كلمتا المرور غير متطابقتين.' };
    setErrors(v); if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    try {
      await req(() => api.POST('/api/v1/sessions/recovery/complete', { body: { token: code.trim(), password } }), { retry: false });
      router.push(`/login?reset=1${email ? `&email=${encodeURIComponent(email)}` : ''}`);
    } catch (err) { setError(errorText(err, { 400: 'الرمز غير صحيح أو منتهي الصلاحية. اطلب رمزاً جديداً.' })); }
    finally { setPending(false); }
  }

  return (
    <AuthCard title="تعيين كلمة مرور جديدة" subtitle="سيتم تسجيل خروجك من جميع الأجهزة بعد التغيير."
      foot={<Link href="/forgot-password">طلب رمز جديد</Link>}>
      <form className="form" onSubmit={submit} noValidate>
        <TextInput id="code" label="رمز الاستعادة" className="input ltr" value={code} maxLength={64} autoComplete="one-time-code" onChange={e => setCode(e.target.value)} error={errors.code} required />
        <PasswordInput id="password" label="كلمة المرور الجديدة" value={password} onChange={setPassword} autoComplete="new-password" error={errors.password}
          hint={password ? `القوة: ${strength(password)}` : '12 حرفاً على الأقل.'} />
        <PasswordInput id="confirm" label="تأكيد كلمة المرور" value={confirm} onChange={setConfirm} autoComplete="new-password" error={errors.confirm} />
        {error && <Alert>{error}</Alert>}
        <Submit pending={pending} className="btn block">حفظ كلمة المرور</Submit>
      </form>
    </AuthCard>
  );
}
export default function Page() { return <Suspense><Reset /></Suspense>; }
