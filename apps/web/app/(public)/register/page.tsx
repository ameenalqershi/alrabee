'use client';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { Suspense, useState, type FormEvent } from 'react';
import { api, req } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import { AuthCard, PasswordInput, emailOk, passwordProblem, strength } from '@/components/auth';
import { Alert, Submit, TextInput } from '@/components/ui';

type Kind = 'Candidate' | 'Employer';
type Errors = Partial<Record<'displayName' | 'email' | 'phone' | 'password' | 'confirm' | 'terms', string>>;

function Register() {
  const params = useSearchParams();
  const router = useRouter();
  const [kind, setKind] = useState<Kind>(params.get('kind') === 'Employer' ? 'Employer' : 'Candidate');
  const [f, setF] = useState({ displayName: '', email: '', phone: '', password: '', confirm: '' });
  const [terms, setTerms] = useState(false);
  const [errors, setErrors] = useState<Errors>({});
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const set = (k: keyof typeof f) => (v: string) => setF(x => ({ ...x, [k]: v }));

  function validate(): Errors {
    const phone = f.phone.replace(/[\s-]/g, '');
    return {
      displayName: f.displayName.trim().length < 2 ? (kind === 'Employer' ? 'أدخل اسم المسؤول (حرفان على الأقل).' : 'أدخل اسمك الكامل (حرفان على الأقل).') : undefined,
      email: emailOk(f.email) ? undefined : 'أدخل بريداً إلكترونياً صحيحاً.',
      phone: phone && !/^\+?[0-9]{7,15}$/.test(phone) ? 'أدخل رقماً صحيحاً بالصيغة الدولية مثل ‎+967771234567.' : undefined,
      password: passwordProblem(f.password),
      confirm: f.confirm !== f.password ? 'كلمتا المرور غير متطابقتين.' : undefined,
      terms: terms ? undefined : 'يجب الموافقة على الشروط وسياسة الخصوصية.',
    };
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    const v = validate(); setErrors(v);
    if (Object.values(v).some(Boolean)) return;
    setPending(true); setError(undefined);
    const phone = f.phone.replace(/[\s-]/g, '');
    try {
      await req(() => api.POST('/api/v1/accounts/register', { body: {
        email: f.email.trim(), displayName: f.displayName.trim(), accountKind: kind, password: f.password,
        phoneNumber: phone ? (phone.startsWith('+') ? phone : `+${phone}`) : undefined,
      } }), { retry: false });
      router.push(`/confirm-email?email=${encodeURIComponent(f.email.trim())}&new=1`);
    } catch (err) { setError(errorText(err, { 400: 'تحقق من البيانات: البريد أو الهاتف أو كلمة المرور غير مقبولة.' })); }
    finally { setPending(false); }
  }

  return (
    <AuthCard title="إنشاء حساب جديد" subtitle="اختر نوع الحساب ثم أكمل بياناتك."
      foot={<>لديك حساب بالفعل؟ <Link href="/login" className="bold">تسجيل الدخول</Link></>}>
      <form className="form" onSubmit={submit} noValidate>
        <div role="radiogroup" aria-label="نوع الحساب" className="grid-2">
          {(['Candidate', 'Employer'] as Kind[]).map(k => (
            <label key={k} className={`card tight check ${kind === k ? 'on' : ''}`} style={{ borderColor: kind === k ? 'var(--accent)' : undefined, cursor: 'pointer' }}>
              <input type="radio" name="kind" value={k} checked={kind === k} onChange={() => setKind(k)} />
              <span><span className="bold">{k === 'Candidate' ? 'باحث عن عمل' : 'صاحب عمل'}</span><br />
                <span className="muted small">{k === 'Candidate' ? 'تصفح الوظائف وقدّم عليها' : 'أرسل احتياجك الوظيفي للإدارة'}</span></span>
            </label>
          ))}
        </div>
        <TextInput id="displayName" label={kind === 'Employer' ? 'اسم المسؤول' : 'الاسم الكامل'} value={f.displayName} maxLength={160} autoComplete="name"
          onChange={e => set('displayName')(e.target.value)} error={errors.displayName} required />
        <TextInput id="email" label="البريد الإلكتروني" type="email" className="input ltr" value={f.email} maxLength={254} autoComplete="email"
          onChange={e => set('email')(e.target.value)} error={errors.email} required />
        <TextInput id="phone" label="رقم الهاتف (اختياري)" type="tel" className="input ltr" value={f.phone} maxLength={20} autoComplete="tel" placeholder="+967771234567"
          onChange={e => set('phone')(e.target.value)} error={errors.phone} />
        <PasswordInput id="password" label="كلمة المرور" value={f.password} onChange={set('password')} autoComplete="new-password" error={errors.password}
          hint={f.password ? `القوة: ${strength(f.password)} · ${f.password.length}/128` : '12 حرفاً على الأقل؛ يُفضّل مزيج من الحروف والأرقام والرموز.'} />
        <PasswordInput id="confirm" label="تأكيد كلمة المرور" value={f.confirm} onChange={set('confirm')} autoComplete="new-password" error={errors.confirm} />
        <label className="check">
          <input type="checkbox" checked={terms} onChange={e => setTerms(e.target.checked)} aria-invalid={!!errors.terms || undefined} />
          <span>أوافق على <Link href="/terms" target="_blank" className="bold">الشروط وسياسة الخصوصية</Link></span>
        </label>
        {errors.terms && <span className="small" style={{ color: 'var(--danger)' }}>{errors.terms}</span>}
        {error && <Alert>{error}</Alert>}
        <Submit pending={pending} className="btn block">إنشاء الحساب</Submit>
      </form>
    </AuthCard>
  );
}
export default function Page() { return <Suspense><Register /></Suspense>; }
