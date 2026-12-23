'use client';
import { useState, type ReactNode } from 'react';
import { Field } from './ui';

/** Centered auth card used by sign-in, registration, confirmation and recovery (designs 1:179, 1:203, S01–S03). */
export function AuthCard({ title, subtitle, children, foot }: { title: string; subtitle?: ReactNode; children: ReactNode; foot?: ReactNode }) {
  return (
    <div className="narrow" style={{ maxWidth: 460, margin: '40px auto' }}>
      <div className="form-card">
        <h1 style={{ margin: '0 0 6px', fontSize: 26 }}>{title}</h1>
        {subtitle && <p className="muted" style={{ marginTop: 0 }}>{subtitle}</p>}
        {children}
      </div>
      {foot && <p className="muted small" style={{ textAlign: 'center' }}>{foot}</p>}
    </div>
  );
}

/** Password input with show/hide toggle; the API requires 12–128 characters. */
export function PasswordInput({ label, value, onChange, error, autoComplete = 'current-password', hint, id }: {
  label: string; value: string; onChange: (v: string) => void; error?: string; autoComplete?: string; hint?: ReactNode; id: string;
}) {
  const [show, setShow] = useState(false);
  return (
    <Field label={label} error={error} hint={hint} id={id} required>
      <div style={{ position: 'relative' }}>
        <input id={id} className="input ltr" type={show ? 'text' : 'password'} value={value} maxLength={128} required autoComplete={autoComplete}
          aria-invalid={!!error || undefined} aria-describedby={error ? id + '-error' : hint ? id + '-hint' : undefined}
          onChange={e => onChange(e.target.value)} style={{ paddingInlineStart: 70 }} />
        <button type="button" className="btn link small" onClick={() => setShow(!show)} aria-pressed={show}
          style={{ position: 'absolute', insetInlineStart: 8, top: '50%', transform: 'translateY(-50%)' }}>{show ? 'إخفاء' : 'إظهار'}</button>
      </div>
    </Field>
  );
}

/** Mirrors the API rule (12–128) and adds advice the server does not enforce. */
export function passwordProblem(p: string): string | undefined {
  if (p.length < 12) return 'كلمة المرور يجب ألا تقل عن 12 حرفاً.';
  if (p.length > 128) return 'كلمة المرور يجب ألا تزيد على 128 حرفاً.';
  return undefined;
}
export function strength(p: string) {
  let s = 0;
  if (p.length >= 12) s++; if (p.length >= 16) s++;
  if (/[a-z]/.test(p) && /[A-Z]/.test(p)) s++; if (/\d/.test(p)) s++; if (/[^A-Za-z0-9]/.test(p)) s++;
  return [ 'ضعيفة جداً', 'ضعيفة', 'متوسطة', 'جيدة', 'قوية', 'قوية جداً' ][s];
}
export const emailOk = (e: string) => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(e.trim()) && e.trim().length <= 254;
/** Accepts only same-site relative paths to avoid open redirects after sign-in. */
export const safeNext = (n: string | null) => (n && n.startsWith('/') && !n.startsWith('//') && !n.startsWith('/\\') ? n : null);
